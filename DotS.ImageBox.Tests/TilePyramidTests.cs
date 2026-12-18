using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Xunit;

namespace DotS.Tests
{
  public class TilePyramidTests
  {
    private sealed class PatternDecoder : ITiledImageDecoder
    {
      private readonly TiledImageMetadata _metadata;

      private readonly int _delayPerCallMs;

      private readonly int _throwAtRow;

      public PatternDecoder(int width, int height, float dpiX, float dpiY, int delayPerCallMs = 0, int throwAtRow = -1)
      {
        _metadata = new TiledImageMetadata(new Size(width, height), dpiX, dpiY, false);
        _delayPerCallMs = delayPerCallMs;
        _throwAtRow = throwAtRow;
      }

      public TiledImageMetadata Metadata
      {
        get { return _metadata; }
      }

      public static void ComputePixel(int x, int y, out byte b, out byte g, out byte r, out byte a)
      {
        a = (byte)(64 + ((x * 3 + y * 5) % 192));
        byte rawR = (byte)((x * 7 + y * 2) % 256);
        byte rawG = (byte)((x * 3 + y * 11) % 256);
        byte rawB = (byte)((x * 13 + y * 1) % 256);
        // Premultiply to maintain PBGRA32 invariant: R,G,B <= A.
        r = (byte)((rawR * a) / 255);
        g = (byte)((rawG * a) / 255);
        b = (byte)((rawB * a) / 255);
      }

      public void CopyRowsPbgra32(int startY, int rowCount, byte[] buffer, int bufferStride)
      {
        if (_delayPerCallMs > 0)
        {
          Thread.Sleep(_delayPerCallMs);
        }

        if (_throwAtRow >= 0 && startY + rowCount > _throwAtRow)
        {
          throw new IOException("Simulated decoder failure.");
        }

        int width = _metadata.ImageSize.Width;
        for (int row = 0; row < rowCount; row++)
        {
          int y = startY + row;
          int rowOffset = row * bufferStride;
          for (int x = 0; x < width; x++)
          {
            byte b;
            byte g;
            byte r;
            byte a;
            ComputePixel(x, y, out b, out g, out r, out a);
            int offset = rowOffset + (x * 4);
            buffer[offset] = b;
            buffer[offset + 1] = g;
            buffer[offset + 2] = r;
            buffer[offset + 3] = a;
          }
        }
      }

      public void Dispose()
      {
      }
    }

    private sealed class PatternDecoderFactory : ITiledImageDecoderFactory
    {
      private readonly int _width;

      private readonly int _height;

      private readonly int _delayPerCallMs;

      private readonly int _throwAtRow;

      public PatternDecoderFactory(int width, int height, int delayPerCallMs = 0, int throwAtRow = -1)
      {
        _width = width;
        _height = height;
        _delayPerCallMs = delayPerCallMs;
        _throwAtRow = throwAtRow;
      }

      public bool TryOpen(string fileName, out ITiledImageDecoder decoder)
      {
        decoder = new PatternDecoder(_width, _height, 300F, 300F, _delayPerCallMs, _throwAtRow);
        return true;
      }
    }

    private static byte[] ReadBitmapPixels(Bitmap bitmap)
    {
      BitmapData data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
      try
      {
        byte[] result = new byte[bitmap.Width * bitmap.Height * 4];
        long scan0 = data.Scan0.ToInt64();
        int rowBytes = bitmap.Width * 4;
        for (int y = 0; y < bitmap.Height; y++)
        {
          Marshal.Copy(new IntPtr(scan0 + ((long)y * data.Stride)), result, y * rowBytes, rowBytes);
        }

        return result;
      }
      finally
      {
        bitmap.UnlockBits(data);
      }
    }

    private static bool WaitForBuildComplete(TilePyramidStore store, int timeoutMs = 15000)
    {
      int waited = 0;
      while (!store.IsBuildCompleted && waited < timeoutMs)
      {
        Thread.Sleep(15);
        waited += 15;
      }

      return store.IsBuildCompleted;
    }

    [Fact]
    public void TileKey_EqualityAndHashCode_Contract()
    {
      TileKey a = new TileKey(1, 2, 3);
      TileKey b = new TileKey(1, 2, 3);
      TileKey c = new TileKey(2, 2, 3);
      TileKey d = new TileKey(1, 3, 3);
      TileKey e = new TileKey(1, 2, 4);

      Assert.True(a.Equals(b));
      Assert.True(a == b);
      Assert.False(a != b);
      Assert.True(a.Equals((object)b));
      Assert.Equal(a.GetHashCode(), b.GetHashCode());

      Assert.False(a.Equals(c));
      Assert.False(a.Equals(d));
      Assert.False(a.Equals(e));
      Assert.True(a != c);
      Assert.False(a.Equals(null));
      Assert.False(a.Equals("not a key"));

      Dictionary<TileKey, int> dict = new Dictionary<TileKey, int>();
      dict[a] = 42;
      Assert.True(dict.ContainsKey(b));
      Assert.Equal(42, dict[b]);
      Assert.False(dict.ContainsKey(c));
    }

    [Fact]
    public void Layout_SrcTifDimensions_MatchesExpectedPyramidSpec()
    {
      TilePyramidLayout layout = new TilePyramidLayout(14174, 28348, 512, 2048);

      Assert.Equal(5, layout.LevelCount);
      Assert.Equal(2094, layout.TotalTileCount);
      Assert.Equal(2094L * 512L * 512L * 4L, layout.TotalBytes);

      TileLevelInfo l0 = layout.GetLevel(0);
      Assert.Equal(1, l0.Scale);
      Assert.Equal(14174, l0.Width);
      Assert.Equal(28348, l0.Height);
      Assert.Equal(28, l0.TilesX);
      Assert.Equal(56, l0.TilesY);

      Size rightEdge = layout.GetTilePixelSize(0, 27, 0);
      Size bottomEdge = layout.GetTilePixelSize(0, 0, 55);
      Assert.Equal(350, rightEdge.Width);
      Assert.Equal(512, rightEdge.Height);
      Assert.Equal(512, bottomEdge.Width);
      Assert.Equal(188, bottomEdge.Height);

      TileLevelInfo l4 = layout.GetLevel(4);
      Assert.Equal(16, l4.Scale);
      Assert.Equal(886, l4.Width);
      Assert.Equal(1772, l4.Height);
      Assert.Equal(2, l4.TilesX);
      Assert.Equal(4, l4.TilesY);
    }

    [Fact]
    public void Layout_EdgeDimensionsAndInvalidTileSize()
    {
      TilePyramidLayout exact = new TilePyramidLayout(512, 512, 512, 2048);
      Assert.Equal(1, exact.LevelCount);
      Assert.Equal(1, exact.TotalTileCount);
      Assert.Equal(new Size(512, 512), exact.GetTilePixelSize(0, 0, 0));

      TilePyramidLayout odd = new TilePyramidLayout(1001, 503, 512, 512);
      Assert.Equal(2, odd.LevelCount);
      Assert.Equal(501, odd.GetLevel(1).Width);
      Assert.Equal(252, odd.GetLevel(1).Height);

      TilePyramidLayout tiny = new TilePyramidLayout(1, 1, 512, 2048);
      Assert.Equal(1, tiny.LevelCount);
      Assert.Equal(new Size(1, 1), tiny.GetTilePixelSize(0, 0, 0));

      Assert.Throws<ArgumentOutOfRangeException>(() => new TilePyramidLayout(512, 512, 0, 2048));
      Assert.Throws<ArgumentOutOfRangeException>(() => new TilePyramidLayout(512, 512, -512, 2048));
      Assert.Throws<ArgumentOutOfRangeException>(() => new TilePyramidLayout(512, 512, 513, 2048));
    }

    [Fact]
    public void Layout_SelectLevel_MatchesExpectedZoomFactors()
    {
      TilePyramidLayout layout = new TilePyramidLayout(14174, 28348, 512, 2048);

      Assert.Equal(0, layout.SelectLevel(35.0));
      Assert.Equal(0, layout.SelectLevel(1.0));
      Assert.Equal(0, layout.SelectLevel(0.7));
      Assert.Equal(1, layout.SelectLevel(0.5));
      Assert.Equal(1, layout.SelectLevel(0.3));
      Assert.Equal(2, layout.SelectLevel(0.25));
      Assert.Equal(3, layout.SelectLevel(0.125));
      Assert.Equal(4, layout.SelectLevel(0.0625));
      Assert.Equal(4, layout.SelectLevel(0.01));
      Assert.Equal(0, layout.SelectLevel(double.NaN));
    }

    [Fact]
    public void Layout_Offsets_AreContiguousAndNonOverlapping()
    {
      TilePyramidLayout layout = new TilePyramidLayout(14174, 28348, 512, 2048);
      long expectedOffset = 0L;

      for (int level = 0; level < layout.LevelCount; level++)
      {
        TileLevelInfo info = layout.GetLevel(level);
        for (int ty = 0; ty < info.TilesY; ty++)
        {
          for (int tx = 0; tx < info.TilesX; tx++)
          {
            long offset = layout.GetTileOffset(level, tx, ty);
            Assert.Equal(expectedOffset, offset);
            expectedOffset += layout.TileByteSize;
          }
        }
      }

      Assert.Equal(layout.TotalBytes, expectedOffset);
    }

    [Fact]
    public void LruCache_EvictsDisposesAndRefreshesCorrectly()
    {
      using (TileLruCache cache = new TileLruCache(200))
      {
        Bitmap b1 = new Bitmap(4, 4, PixelFormat.Format32bppPArgb);
        Bitmap b2 = new Bitmap(4, 4, PixelFormat.Format32bppPArgb);
        Bitmap b3 = new Bitmap(4, 4, PixelFormat.Format32bppPArgb);

        cache.Put(new TileKey(0, 0, 0), b1, 100);
        cache.Put(new TileKey(0, 1, 0), b2, 100);
        Assert.Equal(2, cache.Count);
        Assert.Equal(200, cache.CurrentBytes);

        // Touch b1 so b2 becomes least recently used.
        Bitmap hit;
        Assert.True(cache.TryGet(new TileKey(0, 0, 0), true, out hit));
        Assert.Same(b1, hit);

        // Inserting b3 should evict and dispose b2.
        cache.Put(new TileKey(0, 2, 0), b3, 100);
        Assert.Equal(2, cache.Count);
        Assert.False(cache.TryGet(new TileKey(0, 1, 0), false, out hit));
        Assert.Throws<ArgumentException>(() => { int w = b2.Width; GC.KeepAlive(w); });

        // Replacing same key disposes previous bitmap.
        Bitmap b1Replacement = new Bitmap(4, 4, PixelFormat.Format32bppPArgb);
        cache.Put(new TileKey(0, 0, 0), b1Replacement, 100);
        Assert.Equal(2, cache.Count);
        Assert.Throws<ArgumentException>(() => { int w = b1.Width; GC.KeepAlive(w); });
      }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Store_BuildsAccurateLevel0AndLevel1Downsample_AndDeletesTempFile(bool inMemory)
    {
      const int width = 600;
      const int height = 700;
      TilePyramidLayout layout = new TilePyramidLayout(width, height, 512, 512);
      long threshold = inMemory ? long.MaxValue : 0L;
      string cacheFilePath;

      using (TilePyramidStore store = new TilePyramidStore(layout, threshold, 64, null))
      {
        cacheFilePath = store.CacheFilePath;
        Assert.Equal(inMemory, store.IsInMemory);
        if (!inMemory)
        {
          Assert.False(string.IsNullOrEmpty(cacheFilePath));
          Assert.True(File.Exists(cacheFilePath));
        }

        store.StartBuildAsync(new PatternDecoderFactory(width, height), "virtual");
        Assert.True(WaitForBuildComplete(store));
        Assert.False(store.IsBuildFailed);

        // Verify Level 0 right/bottom edge tile (1, 1) -> size 88 x 188.
        using (Bitmap l0Edge = store.ReadTile(new TileKey(0, 1, 1), null))
        {
          Assert.NotNull(l0Edge);
          Assert.Equal(88, l0Edge.Width);
          Assert.Equal(188, l0Edge.Height);
          byte[] pixels = ReadBitmapPixels(l0Edge);

          for (int y = 0; y < l0Edge.Height; y += 17)
          {
            for (int x = 0; x < l0Edge.Width; x += 13)
            {
              byte eb;
              byte eg;
              byte er;
              byte ea;
              PatternDecoder.ComputePixel(512 + x, 512 + y, out eb, out eg, out er, out ea);
              int idx = (y * l0Edge.Width + x) * 4;
              Assert.Equal(eb, pixels[idx]);
              Assert.Equal(eg, pixels[idx + 1]);
              Assert.Equal(er, pixels[idx + 2]);
              Assert.Equal(ea, pixels[idx + 3]);
              Assert.True(pixels[idx] <= pixels[idx + 3]);
              Assert.True(pixels[idx + 1] <= pixels[idx + 3]);
              Assert.True(pixels[idx + 2] <= pixels[idx + 3]);
            }
          }
        }

        // Verify Level 1 tile (0, 0) -> size 300 x 350 matches 2x2 premultiplied box average.
        using (Bitmap l1 = store.ReadTile(new TileKey(1, 0, 0), null))
        {
          Assert.NotNull(l1);
          Assert.Equal(300, l1.Width);
          Assert.Equal(350, l1.Height);
          byte[] pixels = ReadBitmapPixels(l1);

          for (int dy = 0; dy < 350; dy += 23)
          {
            for (int dx = 0; dx < 300; dx += 19)
            {
              int sx0 = dx * 2;
              int sy0 = dy * 2;
              int sumB = 0;
              int sumG = 0;
              int sumR = 0;
              int sumA = 0;
              int count = 0;
              for (int ky = 0; ky < 2 && sy0 + ky < height; ky++)
              {
                for (int kx = 0; kx < 2 && sx0 + kx < width; kx++)
                {
                  byte pb;
                  byte pg;
                  byte pr;
                  byte pa;
                  PatternDecoder.ComputePixel(sx0 + kx, sy0 + ky, out pb, out pg, out pr, out pa);
                  sumB += pb;
                  sumG += pg;
                  sumR += pr;
                  sumA += pa;
                  count++;
                }
              }

              int half = count >> 1;
              int idx = (dy * 300 + dx) * 4;
              Assert.Equal((byte)((sumB + half) / count), pixels[idx]);
              Assert.Equal((byte)((sumG + half) / count), pixels[idx + 1]);
              Assert.Equal((byte)((sumR + half) / count), pixels[idx + 2]);
              Assert.Equal((byte)((sumA + half) / count), pixels[idx + 3]);
              Assert.True(pixels[idx] <= pixels[idx + 3]);
              Assert.True(pixels[idx + 1] <= pixels[idx + 3]);
              Assert.True(pixels[idx + 2] <= pixels[idx + 3]);
            }
          }
        }
      }

      if (!inMemory)
      {
        Assert.False(File.Exists(cacheFilePath));
      }
    }

    [Fact]
    public void Store_CancelMidBuild_ExitsCleanlyAndDeletesTempFile()
    {
      TilePyramidLayout layout = new TilePyramidLayout(600, 1200, 512, 512);
      string cacheFilePath;
      using (TilePyramidStore store = new TilePyramidStore(layout, 0L, 64, null))
      {
        cacheFilePath = store.CacheFilePath;
        store.StartBuildAsync(new PatternDecoderFactory(600, 1200, delayPerCallMs: 50), "virtual");
        Thread.Sleep(80);
      }

      // Give background thread a moment to release its user ref and close DeleteOnClose handle.
      int waited = 0;
      while (File.Exists(cacheFilePath) && waited < 3000)
      {
        Thread.Sleep(25);
        waited += 25;
      }

      Assert.False(File.Exists(cacheFilePath));
    }

    [Fact]
    public void Store_DecoderFailure_SetsIsBuildFailedAndDeletesTempFile()
    {
      TilePyramidLayout layout = new TilePyramidLayout(600, 700, 512, 512);
      string cacheFilePath;
      using (TilePyramidStore store = new TilePyramidStore(layout, 0L, 64, null))
      {
        cacheFilePath = store.CacheFilePath;
        store.StartBuildAsync(new PatternDecoderFactory(600, 700, throwAtRow: 100), "virtual");
        Assert.True(WaitForBuildComplete(store));
        Assert.True(store.IsBuildFailed);
        Assert.NotNull(store.BuildError);
      }

      Assert.False(File.Exists(cacheFilePath));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Store_ConcurrentReadWriteStress_ProducesIntactPixels(bool inMemory)
    {
      const int width = 1024;
      const int height = 1024;
      TilePyramidLayout layout = new TilePyramidLayout(width, height, 512, 512);
      long threshold = inMemory ? long.MaxValue : 0L;
      string cacheFilePath;
      Exception readerError = null;
      int verifiedReads = 0;

      using (TilePyramidStore store = new TilePyramidStore(layout, threshold, 64, null))
      {
        cacheFilePath = store.CacheFilePath;
        store.StartBuildAsync(new PatternDecoderFactory(width, height, delayPerCallMs: 5), "virtual");

        Thread reader = new Thread(() =>
        {
          try
          {
            byte[] scratch = new byte[(int)layout.TileByteSize];
            while (!store.IsBuildFailed && (!store.IsBuildCompleted || verifiedReads < 4))
            {
              for (int ty = 0; ty < 2; ty++)
              {
                for (int tx = 0; tx < 2; tx++)
                {
                  if (store.IsTileReady(0, tx, ty))
                  {
                    using (Bitmap bmp = store.ReadTile(new TileKey(0, tx, ty), scratch))
                    {
                      if (bmp != null)
                      {
                        byte[] px = ReadBitmapPixels(bmp);
                        byte eb;
                        byte eg;
                        byte er;
                        byte ea;
                        PatternDecoder.ComputePixel(tx * 512 + 17, ty * 512 + 23, out eb, out eg, out er, out ea);
                        int idx = (23 * bmp.Width + 17) * 4;
                        Assert.Equal(eb, px[idx]);
                        Assert.Equal(eg, px[idx + 1]);
                        Assert.Equal(er, px[idx + 2]);
                        Assert.Equal(ea, px[idx + 3]);
                        Interlocked.Increment(ref verifiedReads);
                      }
                    }
                  }
                }
              }

              Thread.Sleep(5);
            }
          }
          catch (Exception ex)
          {
            readerError = ex;
          }
        });

        reader.IsBackground = true;
        reader.Start();

        Assert.True(WaitForBuildComplete(store));
        Assert.True(reader.Join(10000));
        Assert.Null(readerError);
        Assert.True(verifiedReads >= 4);
      }

      if (!inMemory)
      {
        Assert.False(File.Exists(cacheFilePath));
      }
    }
  }
}
