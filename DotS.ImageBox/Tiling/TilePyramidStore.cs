using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace DotS
{
  internal sealed class BandReadyEventArgs : EventArgs
  {
    private readonly int _level;

    private readonly int _tileRow;

    private readonly float _bandLogicalY;

    private readonly float _bandLogicalHeight;

    private readonly double _progress;

    private readonly bool _isCompleted;

    private readonly Exception _error;

    public BandReadyEventArgs(
      int level,
      int tileRow,
      float bandLogicalY,
      float bandLogicalHeight,
      double progress,
      bool isCompleted,
      Exception error)
    {
      _level = level;
      _tileRow = tileRow;
      _bandLogicalY = bandLogicalY;
      _bandLogicalHeight = bandLogicalHeight;
      _progress = progress;
      _isCompleted = isCompleted;
      _error = error;
    }

    public int Level
    {
      get { return _level; }
    }

    public int TileRow
    {
      get { return _tileRow; }
    }

    public float BandLogicalY
    {
      get { return _bandLogicalY; }
    }

    public float BandLogicalHeight
    {
      get { return _bandLogicalHeight; }
    }

    public double Progress
    {
      get { return _progress; }
    }

    public bool IsCompleted
    {
      get { return _isCompleted; }
    }

    public Exception Error
    {
      get { return _error; }
    }
  }

  /// <summary>
  /// Background single-pass tiled mipmap builder and fixed-offset storage (in-memory or temp file with DeleteOnClose).
  /// Supports non-blocking reference-counted disposal and lock-minimized concurrent reads.
  /// </summary>
  internal sealed class TilePyramidStore : IDisposable
  {
    private readonly TilePyramidLayout _layout;

    private readonly int _decodeChunkRows;

    private readonly bool _isInMemory;

    private readonly string _cacheFilePath;

    private readonly object _stateLock = new object();

    private readonly object _ioLock = new object();

    private readonly int[] _readyTileRows;

    private FileStream _fileStream;

    private byte[] _inMemoryBuffer;

    private int _activeUsers = 1;

    private bool _disposed;

    private volatile bool _cancelRequested;

    private int _pendingReaders;

    private int _buildStarted;

    private volatile bool _isBuildCompleted;

    private volatile bool _isBuildFailed;

    private Exception _buildError;

    private double _progress;

    public TilePyramidStore(TilePyramidLayout layout, long inMemoryPyramidThresholdBytes, int decodeChunkRows, string cacheDirectory)
    {
      if (layout == null)
      {
        throw new ArgumentNullException("layout");
      }

      _layout = layout;
      _decodeChunkRows = Math.Max(1, decodeChunkRows);
      _readyTileRows = new int[layout.LevelCount];

      if (layout.TotalBytes <= inMemoryPyramidThresholdBytes && layout.TotalBytes <= (long)int.MaxValue)
      {
        _isInMemory = true;
        _inMemoryBuffer = new byte[(int)layout.TotalBytes];
      }
      else
      {
        _isInMemory = false;
        string dir = string.IsNullOrEmpty(cacheDirectory) ? Path.GetTempPath() : cacheDirectory;
        if (!Directory.Exists(dir))
        {
          Directory.CreateDirectory(dir);
        }

        _cacheFilePath = Path.Combine(dir, "dots_pyramid_" + Guid.NewGuid().ToString("N") + ".tmp");
        _fileStream = new FileStream(
          _cacheFilePath,
          FileMode.CreateNew,
          FileAccess.ReadWrite,
          FileShare.None,
          65536,
          FileOptions.RandomAccess | FileOptions.DeleteOnClose);

        try
        {
          // Pre-size file so fixed-offset writes succeed or fail fast on insufficient disk space.
          _fileStream.SetLength(layout.TotalBytes);
        }
        catch
        {
          _fileStream.Dispose();
          _fileStream = null;
          throw;
        }
      }
    }

    public event EventHandler<BandReadyEventArgs> BandReady;

    public TilePyramidLayout Layout
    {
      get { return _layout; }
    }

    public bool IsInMemory
    {
      get { return _isInMemory; }
    }

    public string CacheFilePath
    {
      get { return _cacheFilePath; }
    }

    public bool IsBuildCompleted
    {
      get { return _isBuildCompleted; }
    }

    public bool IsBuildFailed
    {
      get { return _isBuildFailed; }
    }

    public Exception BuildError
    {
      get { lock (_stateLock) { return _buildError; } }
    }

    public double Progress
    {
      get { return Thread.VolatileRead(ref _progress); }
    }

    public bool IsTileReady(int level, int tx, int ty)
    {
      if (level < 0 || level >= _layout.LevelCount)
      {
        return false;
      }

      TileLevelInfo info = _layout.GetLevel(level);
      if (tx < 0 || tx >= info.TilesX || ty < 0 || ty >= info.TilesY)
      {
        return false;
      }

      int readyRows = Thread.VolatileRead(ref _readyTileRows[level]);
      return ty < readyRows;
    }

    public void StartBuildAsync(ITiledImageDecoderFactory decoderFactory, string fileName)
    {
      if (decoderFactory == null)
      {
        throw new ArgumentNullException("decoderFactory");
      }

      if (Interlocked.CompareExchange(ref _buildStarted, 1, 0) != 0)
      {
        return;
      }

      if (!this.TryAcquireUser())
      {
        return;
      }

      Thread worker = new Thread(new ThreadStart(delegate
      {
        this.BuildWorker(decoderFactory, fileName);
      }));
      worker.Name = "DotS.TilePyramidBuilder";
      worker.IsBackground = true;
      worker.Start();
    }

    public Bitmap ReadTile(TileKey key, byte[] scratchBuffer)
    {
      if (!this.IsTileReady(key.Level, key.TileX, key.TileY))
      {
        return null;
      }

      if (!this.TryAcquireUser())
      {
        return null;
      }

      try
      {
        if (_cancelRequested)
        {
          return null;
        }

        TileLevelInfo info = _layout.GetLevel(key.Level);
        int tileSize = _layout.TileSize;
        int actualW = Math.Min(tileSize, info.Width - (key.TileX * tileSize));
        int actualH = Math.Min(tileSize, info.Height - (key.TileY * tileSize));
        long tileOffset = _layout.GetTileOffset(key.Level, key.TileX, key.TileY);
        int tileByteSize = (int)_layout.TileByteSize;
        int paddedRowStride = tileSize * 4;
        int actualRowBytes = actualW * 4;

        byte[] readBuffer = scratchBuffer;
        if (readBuffer == null || readBuffer.Length < tileByteSize)
        {
          readBuffer = new byte[tileByteSize];
        }

        if (_isInMemory)
        {
          byte[] mem = _inMemoryBuffer;
          if (mem == null || _cancelRequested)
          {
            return null;
          }

          Buffer.BlockCopy(mem, (int)tileOffset, readBuffer, 0, actualH * paddedRowStride);
        }
        else
        {
          Interlocked.Increment(ref _pendingReaders);
          try
          {
            lock (_ioLock)
            {
              FileStream fs = _fileStream;
              if (fs == null || _cancelRequested)
              {
                return null;
              }

              fs.Seek(tileOffset, SeekOrigin.Begin);
              int bytesToRead = actualH * paddedRowStride;
              int totalRead = 0;
              while (totalRead < bytesToRead)
              {
                int read = fs.Read(readBuffer, totalRead, bytesToRead - totalRead);
                if (read <= 0)
                {
                  throw new EndOfStreamException("Unexpected end of tile pyramid cache file.");
                }

                totalRead += read;
              }
            }
          }
          finally
          {
            Interlocked.Decrement(ref _pendingReaders);
          }
        }

        if (_cancelRequested)
        {
          return null;
        }

        Bitmap bitmap = new Bitmap(actualW, actualH, PixelFormat.Format32bppPArgb);
        bool unlocked = true;
        BitmapData data = null;

        try
        {
          data = bitmap.LockBits(new Rectangle(0, 0, actualW, actualH), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
          unlocked = false;
          long scan0 = data.Scan0.ToInt64();
          int destStride = data.Stride;

          for (int row = 0; row < actualH; row++)
          {
            IntPtr destPtr = new IntPtr(scan0 + ((long)row * destStride));
            Marshal.Copy(readBuffer, row * paddedRowStride, destPtr, actualRowBytes);
          }

          bitmap.UnlockBits(data);
          unlocked = true;
          return bitmap;
        }
        catch
        {
          if (!unlocked && data != null)
          {
            bitmap.UnlockBits(data);
          }

          bitmap.Dispose();
          throw;
        }
      }
      finally
      {
        this.ReleaseUser();
      }
    }

    public void Dispose()
    {
      bool shouldRelease = false;
      lock (_stateLock)
      {
        if (!_disposed)
        {
          _disposed = true;
          _cancelRequested = true;
          shouldRelease = true;
        }
      }

      if (shouldRelease)
      {
        this.ReleaseUser();
      }
    }

    private bool TryAcquireUser()
    {
      lock (_stateLock)
      {
        if (_disposed || _cancelRequested)
        {
          return false;
        }

        _activeUsers++;
        return true;
      }
    }

    private void ReleaseUser()
    {
      FileStream streamToClose = null;
      lock (_stateLock)
      {
        _activeUsers--;
        if (_activeUsers == 0)
        {
          streamToClose = _fileStream;
          _fileStream = null;
          _inMemoryBuffer = null;
        }
      }

      if (streamToClose != null)
      {
        try
        {
          streamToClose.Dispose();
        }
        catch (IOException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
      }
    }

    private void BuildWorker(ITiledImageDecoderFactory decoderFactory, string fileName)
    {
      ITiledImageDecoder decoder = null;
      Exception buildError = null;
      bool cancelled = false;

      try
      {
        if (_cancelRequested)
        {
          cancelled = true;
          return;
        }

        if (!decoderFactory.TryOpen(fileName, out decoder) || decoder == null)
        {
          throw new InvalidOperationException("Failed to open image decoder for background pyramid build.");
        }

        int levelCount = _layout.LevelCount;
        int tileSize = _layout.TileSize;
        int tileByteSize = (int)_layout.TileByteSize;
        int imageHeight = _layout.ImageHeight;

        byte[][] bandBuffers = new byte[levelCount][];
        int[] bandStrides = new int[levelCount];
        int[] filledRows = new int[levelCount];
        int[] nextTileRow = new int[levelCount];

        for (int k = 0; k < levelCount; k++)
        {
          TileLevelInfo info = _layout.GetLevel(k);
          bandStrides[k] = info.Width * 4;
          bandBuffers[k] = new byte[bandStrides[k] * tileSize];
        }

        byte[] writeTileBuffer = new byte[tileByteSize];
        int chunkRows = Math.Min(_decodeChunkRows, tileSize);
        int level0Stride = bandStrides[0];
        byte[] chunkBuffer = new byte[level0Stride * chunkRows];

        int y = 0;
        while (y < imageHeight)
        {
          if (_cancelRequested)
          {
            cancelled = true;
            return;
          }

          int remainingInBand = tileSize - filledRows[0];
          int count = Math.Min(Math.Min(chunkRows, remainingInBand), imageHeight - y);
          decoder.CopyRowsPbgra32(y, count, chunkBuffer, level0Stride);

          Buffer.BlockCopy(chunkBuffer, 0, bandBuffers[0], filledRows[0] * level0Stride, count * level0Stride);
          filledRows[0] += count;
          y += count;

          double currentProgress = (double)y / imageHeight;
          Thread.VolatileWrite(ref _progress, currentProgress);

          if (filledRows[0] == tileSize)
          {
            this.FlushBand(0, bandBuffers, bandStrides, filledRows, nextTileRow, writeTileBuffer, currentProgress);
          }
        }

        // Flush any remaining partial bands from finest to coarsest level.
        for (int k = 0; k < levelCount; k++)
        {
          if (_cancelRequested)
          {
            cancelled = true;
            return;
          }

          if (filledRows[k] > 0)
          {
            this.FlushBand(k, bandBuffers, bandStrides, filledRows, nextTileRow, writeTileBuffer, 1.0);
          }
        }

        Thread.VolatileWrite(ref _progress, 1.0);
        _isBuildCompleted = true;
        this.RaiseBandReady(0, Math.Max(0, nextTileRow[0] - 1), 0F, 0F, 1.0, true, null);
      }
      catch (Exception ex)
      {
        if (_cancelRequested)
        {
          cancelled = true;
        }
        else
        {
          buildError = ex;
          lock (_stateLock)
          {
            _buildError = ex;
          }

          _isBuildFailed = true;
          _isBuildCompleted = true;
          this.RaiseBandReady(0, -1, 0F, 0F, Thread.VolatileRead(ref _progress), true, ex);
        }
      }
      finally
      {
        if (decoder != null)
        {
          try
          {
            decoder.Dispose();
          }
          catch
          {
          }
        }

        if (cancelled)
        {
          // Ensure callers never wait on a cancelled build.
          GC.KeepAlive(buildError);
        }

        this.ReleaseUser();
      }
    }

    private void FlushBand(
      int level,
      byte[][] bandBuffers,
      int[] bandStrides,
      int[] filledRows,
      int[] nextTileRow,
      byte[] writeTileBuffer,
      double progress)
    {
      int rows = filledRows[level];
      if (rows <= 0)
      {
        return;
      }

      TileLevelInfo info = _layout.GetLevel(level);
      int tileSize = _layout.TileSize;
      int paddedRowStride = tileSize * 4;
      int srcStride = bandStrides[level];
      byte[] srcBand = bandBuffers[level];
      int tileRow = nextTileRow[level];
      int tileByteSize = (int)_layout.TileByteSize;

      for (int tx = 0; tx < info.TilesX; tx++)
      {
        if (_cancelRequested)
        {
          return;
        }

        int actualW = Math.Min(tileSize, info.Width - (tx * tileSize));
        int actualRowBytes = actualW * 4;
        int srcXOffset = tx * paddedRowStride;

        if (actualW < tileSize || rows < tileSize)
        {
          Array.Clear(writeTileBuffer, 0, tileByteSize);
        }

        for (int row = 0; row < rows; row++)
        {
          Buffer.BlockCopy(srcBand, (row * srcStride) + srcXOffset, writeTileBuffer, row * paddedRowStride, actualRowBytes);
        }

        long tileOffset = _layout.GetTileOffset(level, tx, tileRow);
        if (_isInMemory)
        {
          byte[] mem = _inMemoryBuffer;
          if (mem == null || _cancelRequested)
          {
            return;
          }

          Buffer.BlockCopy(writeTileBuffer, 0, mem, (int)tileOffset, tileByteSize);
        }
        else
        {
          lock (_ioLock)
          {
            FileStream fs = _fileStream;
            if (fs == null || _cancelRequested)
            {
              return;
            }

            fs.Seek(tileOffset, SeekOrigin.Begin);
            fs.Write(writeTileBuffer, 0, tileByteSize);
          }

          if (Thread.VolatileRead(ref _pendingReaders) > 0)
          {
            Thread.Sleep(0);
          }
        }
      }

      nextTileRow[level] = tileRow + 1;
      Thread.VolatileWrite(ref _readyTileRows[level], tileRow + 1);

      double bandLogicalY = (double)tileRow * tileSize * info.Scale;
      double bandLogicalH = (double)rows * info.Scale;
      this.RaiseBandReady(level, tileRow, (float)bandLogicalY, (float)bandLogicalH, progress, false, null);

      int nextLevel = level + 1;
      if (nextLevel < _layout.LevelCount)
      {
        TileLevelInfo dstInfo = _layout.GetLevel(nextLevel);
        int dstRows = (rows + 1) / 2;
        int dstFilled = filledRows[nextLevel];

        DownsampleBand2x2(
          srcBand,
          info.Width,
          rows,
          srcStride,
          bandBuffers[nextLevel],
          dstInfo.Width,
          dstRows,
          dstFilled,
          bandStrides[nextLevel]);

        filledRows[nextLevel] = dstFilled + dstRows;
        if (filledRows[nextLevel] == tileSize)
        {
          this.FlushBand(nextLevel, bandBuffers, bandStrides, filledRows, nextTileRow, writeTileBuffer, progress);
        }
      }

      filledRows[level] = 0;
    }

    private static void DownsampleBand2x2(
      byte[] src,
      int srcW,
      int srcH,
      int srcStride,
      byte[] dst,
      int dstW,
      int dstH,
      int dstStartRow,
      int dstStride)
    {
      for (int dy = 0; dy < dstH; dy++)
      {
        int sy0 = dy * 2;
        int countY = (sy0 + 1 < srcH) ? 2 : 1;
        int srcRow0 = sy0 * srcStride;
        int srcRow1 = srcRow0 + srcStride;
        int dstRow = (dstStartRow + dy) * dstStride;

        for (int dx = 0; dx < dstW; dx++)
        {
          int sx0 = dx * 2;
          int countX = (sx0 + 1 < srcW) ? 2 : 1;
          int xByte0 = sx0 * 4;

          int sumB;
          int sumG;
          int sumR;
          int sumA;
          int count;

          int o00 = srcRow0 + xByte0;
          sumB = src[o00];
          sumG = src[o00 + 1];
          sumR = src[o00 + 2];
          sumA = src[o00 + 3];

          if (countX == 2 && countY == 2)
          {
            int o01 = o00 + 4;
            int o10 = srcRow1 + xByte0;
            int o11 = o10 + 4;
            sumB += src[o01] + src[o10] + src[o11];
            sumG += src[o01 + 1] + src[o10 + 1] + src[o11 + 1];
            sumR += src[o01 + 2] + src[o10 + 2] + src[o11 + 2];
            sumA += src[o01 + 3] + src[o10 + 3] + src[o11 + 3];
            count = 4;
          }
          else if (countX == 2)
          {
            int o01 = o00 + 4;
            sumB += src[o01];
            sumG += src[o01 + 1];
            sumR += src[o01 + 2];
            sumA += src[o01 + 3];
            count = 2;
          }
          else if (countY == 2)
          {
            int o10 = srcRow1 + xByte0;
            sumB += src[o10];
            sumG += src[o10 + 1];
            sumR += src[o10 + 2];
            sumA += src[o10 + 3];
            count = 2;
          }
          else
          {
            count = 1;
          }

          int half = count >> 1;
          int dstOffset = dstRow + (dx * 4);
          dst[dstOffset] = (byte)((sumB + half) / count);
          dst[dstOffset + 1] = (byte)((sumG + half) / count);
          dst[dstOffset + 2] = (byte)((sumR + half) / count);
          dst[dstOffset + 3] = (byte)((sumA + half) / count);
        }
      }
    }

    private void RaiseBandReady(int level, int tileRow, float bandLogicalY, float bandLogicalHeight, double progress, bool isCompleted, Exception error)
    {
      EventHandler<BandReadyEventArgs> handler = this.BandReady;
      if (handler != null)
      {
        handler(this, new BandReadyEventArgs(level, tileRow, bandLogicalY, bandLogicalHeight, progress, isCompleted, error));
      }
    }
  }
}
