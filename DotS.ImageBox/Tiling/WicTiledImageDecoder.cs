using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace DotS
{
  /// <summary>
  /// Default <see cref="ITiledImageDecoderFactory" /> backed by Windows Imaging Component (WIC).
  /// </summary>
  public sealed class WicTiledImageDecoderFactory : ITiledImageDecoderFactory
  {
    private static readonly WicTiledImageDecoderFactory SharedInstance = new WicTiledImageDecoderFactory();

    private readonly ColorManagementOptions _colorManagementOptions;

    /// <summary>
    /// Initializes a new instance of the <see cref="WicTiledImageDecoderFactory" /> class using default color management options.
    /// </summary>
    public WicTiledImageDecoderFactory()
      : this(null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="WicTiledImageDecoderFactory" /> class with the specified color management options.
    /// </summary>
    /// <param name="options">The color management options to snapshot, or <see langword="null" /> for defaults.</param>
    public WicTiledImageDecoderFactory(ColorManagementOptions options)
    {
      _colorManagementOptions = options != null ? options.Clone() : new ColorManagementOptions();
    }

    /// <summary>
    /// Gets a shared singleton instance of <see cref="WicTiledImageDecoderFactory" />.
    /// </summary>
    public static WicTiledImageDecoderFactory Instance
    {
      get { return SharedInstance; }
    }

    /// <inheritdoc />
    public bool TryOpen(string fileName, out ITiledImageDecoder decoder)
    {
      WicTiledImageDecoder wicDecoder;
      if (WicTiledImageDecoder.TryOpen(fileName, _colorManagementOptions, out wicDecoder))
      {
        decoder = wicDecoder;
        return true;
      }

      decoder = null;
      return false;
    }
  }

  /// <summary>
  /// Image decoder backed by Windows Imaging Component (WIC) COM interfaces.
  /// Supports formats rejected by GDI+ (such as 5-channel CMYKA TIFF) and outputs 32bpp premultiplied BGRA rows.
  /// Not thread-safe; use and dispose each instance on a single thread.
  /// </summary>
  public sealed class WicTiledImageDecoder : ITiledImageDecoder
  {
    private const uint GenericRead = 0x80000000U;

    private const uint WicDecodeMetadataCacheOnDemand = 0U;

    private const uint WicColorContextProfile = 1U;

    private const uint ExifColorSpaceSrgb = 1U;

    private const int DefaultPreviewChunkRows = 64;

    private const int DefaultLcmsChunkRows = 64;

    private const long MaxScratchBytes = 16L * 1024L * 1024L;

    private static readonly Guid ClsidWicImagingFactory = new Guid("cacaf262-9370-4615-a13b-9f5539da4c0a");

    private static readonly Guid PixelFormat32bppPbgra = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc910");

    private static readonly Guid GuidContainerFormatGif = new Guid("1f8a5601-7d4d-4cbd-9c82-1bc8d4eeb9a5");

    private IWICImagingFactory _factory;

    private IWICBitmapDecoder _decoder;

    private IWICBitmapFrameDecode _frame;

    private IWICColorContext[] _sourceContexts;

    private IWICColorContext _destContext;

    private IWICColorTransform _colorTransform;

    private IWICFormatConverter _converter;

    private IWICBitmapSource _source;

    private Lcms2ColorTransform _lcmsTransform;

    private byte[] _rawBuffer;

    private byte[] _bgraBuffer;

    private int _scratchRowCapacity;

    private bool _usedLcms2;

    private bool _isGifContainer;

    private FileStream _fileStream;

    private bool _fileHandleRefAdded;

    private TiledImageMetadata _metadata;

    private bool _disposed;

    private WicTiledImageDecoder()
    {
    }

    /// <inheritdoc />
    public TiledImageMetadata Metadata
    {
      get { return _metadata; }
    }

    internal bool UsedLcms2
    {
      get { return _usedLcms2; }
    }

    internal bool IsGifContainer
    {
      get { return _isGifContainer; }
    }

    /// <summary>
    /// Attempts to open the specified image file using WIC with default color management options.
    /// </summary>
    /// <param name="fileName">The path of the image file to open.</param>
    /// <param name="decoder">Receives the opened decoder on success, or <see langword="null" /> on failure.</param>
    /// <returns><see langword="true" /> if the image was opened successfully; otherwise, <see langword="false" />.</returns>
    public static bool TryOpen(string fileName, out WicTiledImageDecoder decoder)
    {
      return TryOpen(fileName, null, out decoder);
    }

    /// <summary>
    /// Attempts to open the specified image file using WIC with the specified color management options.
    /// </summary>
    /// <param name="fileName">The path of the image file to open.</param>
    /// <param name="options">The color management options to apply, or <see langword="null" /> for defaults.</param>
    /// <param name="decoder">Receives the opened decoder on success, or <see langword="null" /> on failure.</param>
    /// <returns><see langword="true" /> if the image was opened successfully; otherwise, <see langword="false" />.</returns>
    public static bool TryOpen(string fileName, ColorManagementOptions options, out WicTiledImageDecoder decoder)
    {
      decoder = null;
      if (string.IsNullOrEmpty(fileName))
      {
        return false;
      }

      WicTiledImageDecoder instance = new WicTiledImageDecoder();
      try
      {
        if (!instance.OpenCore(fileName, options))
        {
          instance.Dispose();
          return false;
        }

        decoder = instance;
        return true;
      }
      catch (COMException)
      {
        instance.Dispose();
        return false;
      }
      catch (ArgumentException)
      {
        instance.Dispose();
        return false;
      }
      catch (OutOfMemoryException)
      {
        instance.Dispose();
        return false;
      }
      catch (ExternalException)
      {
        instance.Dispose();
        return false;
      }
      catch (IOException)
      {
        instance.Dispose();
        return false;
      }
      catch (UnauthorizedAccessException)
      {
        instance.Dispose();
        return false;
      }
    }

    /// <summary>
    /// Renders a bounded-size (or full-size when the image fits within <paramref name="maxDimension" />)
    /// <see cref="PixelFormat.Format32bppPArgb" /> bitmap from any <see cref="ITiledImageDecoder" />.
    /// </summary>
    /// <param name="decoder">The decoder to read from.</param>
    /// <param name="maxDimension">The maximum allowed width or height of the returned bitmap.</param>
    /// <returns>A newly allocated <see cref="Bitmap" /> with source DPI applied.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="decoder" /> is <see langword="null" />.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxDimension" /> is less than 1.</exception>
    public static Bitmap RenderPreview(ITiledImageDecoder decoder, int maxDimension)
    {
      if (decoder == null)
      {
        throw new ArgumentNullException("decoder");
      }

      if (maxDimension < 1)
      {
        throw new ArgumentOutOfRangeException("maxDimension", maxDimension, "maxDimension must be at least 1.");
      }

      TiledImageMetadata meta = decoder.Metadata;
      int sourceWidth = meta.ImageSize.Width;
      int sourceHeight = meta.ImageSize.Height;

      long sourceStrideLong = (long)sourceWidth * 4L;
      if (sourceStrideLong <= 0L || sourceStrideLong > (long)int.MaxValue)
      {
        throw new ArgumentOutOfRangeException("decoder", "Source image row stride exceeds supported range.");
      }

      int sourceStride = (int)sourceStrideLong;
      int longest = Math.Max(sourceWidth, sourceHeight);
      bool isDownsampled = longest > maxDimension;
      int previewWidth = isDownsampled ? Math.Max(1, (int)Math.Round(sourceWidth * ((double)maxDimension / longest))) : sourceWidth;
      int previewHeight = isDownsampled ? Math.Max(1, (int)Math.Round(sourceHeight * ((double)maxDimension / longest))) : sourceHeight;

      Bitmap bitmap = new Bitmap(previewWidth, previewHeight, PixelFormat.Format32bppPArgb);
      bool unlocked = true;
      BitmapData data = null;

      try
      {
        data = bitmap.LockBits(new Rectangle(0, 0, previewWidth, previewHeight), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        unlocked = false;
        long scan0 = data.Scan0.ToInt64();
        int destStride = data.Stride;
        int rowBytes = previewWidth * 4;

        if (!isDownsampled)
        {
          // Direct full-size fast path: decode sequentially in chunks with zero horizontal resampling.
          int chunkRows = Math.Min(DefaultPreviewChunkRows, sourceHeight);
          byte[] chunkBuffer = new byte[sourceStride * chunkRows];

          for (int y = 0; y < sourceHeight; y += chunkRows)
          {
            int count = Math.Min(chunkRows, sourceHeight - y);
            decoder.CopyRowsPbgra32(y, count, chunkBuffer, sourceStride);

            for (int row = 0; row < count; row++)
            {
              IntPtr destPtr = new IntPtr(scan0 + ((long)(y + row) * destStride));
              Marshal.Copy(chunkBuffer, row * sourceStride, destPtr, rowBytes);
            }
          }
        }
        else
        {
          int[] xStarts = new int[previewWidth];
          int[] xEnds = new int[previewWidth];

          for (int px = 0; px < previewWidth; px++)
          {
            int x0 = (int)((long)px * sourceWidth / previewWidth);
            int x1 = (int)((long)(px + 1) * sourceWidth / previewWidth);
            if (x1 <= x0)
            {
              x1 = Math.Min(sourceWidth, x0 + 1);
            }

            xStarts[px] = x0;
            xEnds[px] = x1;
          }

          byte[] sourceRow = new byte[sourceStride];
          byte[] previewRow = new byte[rowBytes];
          bool isOneToOneX = previewWidth == sourceWidth;

          for (int py = 0; py < previewHeight; py++)
          {
            int sy = (int)((long)py * sourceHeight / previewHeight);
            if (sy >= sourceHeight)
            {
              sy = sourceHeight - 1;
            }

            decoder.CopyRowsPbgra32(sy, 1, sourceRow, sourceStride);

            IntPtr destPtr = new IntPtr(scan0 + ((long)py * destStride));
            if (isOneToOneX)
            {
              Marshal.Copy(sourceRow, 0, destPtr, rowBytes);
            }
            else
            {
              for (int px = 0; px < previewWidth; px++)
              {
                int x0 = xStarts[px];
                int x1 = xEnds[px];
                int count = x1 - x0;
                int sumB = 0;
                int sumG = 0;
                int sumR = 0;
                int sumA = 0;
                int srcOffset = x0 * 4;

                for (int sx = 0; sx < count; sx++)
                {
                  sumB += sourceRow[srcOffset];
                  sumG += sourceRow[srcOffset + 1];
                  sumR += sourceRow[srcOffset + 2];
                  sumA += sourceRow[srcOffset + 3];
                  srcOffset += 4;
                }

                int half = count >> 1;
                int dstOffset = px * 4;
                previewRow[dstOffset] = (byte)((sumB + half) / count);
                previewRow[dstOffset + 1] = (byte)((sumG + half) / count);
                previewRow[dstOffset + 2] = (byte)((sumR + half) / count);
                previewRow[dstOffset + 3] = (byte)((sumA + half) / count);
              }

              Marshal.Copy(previewRow, 0, destPtr, rowBytes);
            }
          }
        }

        bitmap.UnlockBits(data);
        unlocked = true;
        bitmap.SetResolution(meta.DpiX, meta.DpiY);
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

    /// <inheritdoc />
    public void CopyRowsPbgra32(int startY, int rowCount, byte[] buffer, int bufferStride)
    {
      if (_disposed || _source == null || _metadata == null)
      {
        throw new ObjectDisposedException("WicTiledImageDecoder");
      }

      if (buffer == null)
      {
        throw new ArgumentNullException("buffer");
      }

      if (startY < 0 || startY >= _metadata.ImageSize.Height)
      {
        throw new ArgumentOutOfRangeException("startY", startY, "startY is out of range.");
      }

      if (rowCount < 1 || rowCount > _metadata.ImageSize.Height - startY)
      {
        throw new ArgumentOutOfRangeException("rowCount", rowCount, "rowCount is out of range.");
      }

      int minStride = _metadata.ImageSize.Width * 4;
      if (bufferStride < minStride)
      {
        throw new ArgumentOutOfRangeException("bufferStride", bufferStride, "bufferStride is smaller than image row width.");
      }

      long requiredBytes = (long)bufferStride * rowCount;
      if (requiredBytes > buffer.Length)
      {
        throw new ArgumentException("buffer is too small for the requested rows.", "buffer");
      }

      if (_lcmsTransform != null)
      {
        this.CopyRowsLcms2(startY, rowCount, buffer, bufferStride);
        return;
      }

      WICRect rect = new WICRect();
      rect.X = 0;
      rect.Y = startY;
      rect.Width = _metadata.ImageSize.Width;
      rect.Height = rowCount;

      _source.CopyPixels(ref rect, (uint)bufferStride, (uint)requiredBytes, buffer);
    }

    /// <inheritdoc />
    public void Dispose()
    {
      if (_disposed)
      {
        return;
      }

      _disposed = true;
      _source = null;

      if (_lcmsTransform != null)
      {
        _lcmsTransform.Dispose();
        _lcmsTransform = null;
      }

      _rawBuffer = null;
      _bgraBuffer = null;
      _scratchRowCapacity = 0;

      ReleaseCom(ref _converter);
      ReleaseCom(ref _colorTransform);
      ReleaseCom(ref _destContext);
      if (_sourceContexts != null)
      {
        for (int i = 0; i < _sourceContexts.Length; i++)
        {
          ReleaseCom(ref _sourceContexts[i]);
        }

        _sourceContexts = null;
      }

      ReleaseCom(ref _frame);
      ReleaseCom(ref _decoder);
      ReleaseCom(ref _factory);

      if (_fileStream != null)
      {
        if (_fileHandleRefAdded)
        {
          try
          {
            _fileStream.SafeFileHandle.DangerousRelease();
          }
          catch (ObjectDisposedException)
          {
          }

          _fileHandleRefAdded = false;
        }

        _fileStream.Dispose();
        _fileStream = null;
      }
    }

    private bool OpenCore(string fileName, ColorManagementOptions options)
    {
      Type factoryType = Type.GetTypeFromCLSID(ClsidWicImagingFactory);
      if (factoryType == null)
      {
        return false;
      }

      _factory = (IWICImagingFactory)Activator.CreateInstance(factoryType);
      if (_factory == null)
      {
        return false;
      }

      if (!this.TryCreateDecoderShared(fileName))
      {
        _factory.CreateDecoderFromFilename(fileName, IntPtr.Zero, GenericRead, WicDecodeMetadataCacheOnDemand, out _decoder);
      }

      if (_decoder == null)
      {
        return false;
      }

      Guid containerFormat;
      _decoder.GetContainerFormat(out containerFormat);
      _isGifContainer = containerFormat == GuidContainerFormatGif;

      uint frameCount;
      _decoder.GetFrameCount(out frameCount);
      if (frameCount == 0U)
      {
        return false;
      }

      _decoder.GetFrame(0U, out _frame);
      if (_frame == null)
      {
        return false;
      }

      uint rawWidth;
      uint rawHeight;
      _frame.GetSize(out rawWidth, out rawHeight);
      if (rawWidth == 0U || rawHeight == 0U || rawWidth > (uint)int.MaxValue || rawHeight > (uint)int.MaxValue)
      {
        return false;
      }

      int width = (int)rawWidth;
      int height = (int)rawHeight;
      long strideLong = (long)width * 4L;
      if (strideLong <= 0L || strideLong > (long)int.MaxValue)
      {
        return false;
      }

      double rawDpiX;
      double rawDpiY;
      _frame.GetResolution(out rawDpiX, out rawDpiY);
      float dpiX = NormalizeDpi(rawDpiX);
      float dpiY = NormalizeDpi(rawDpiY);

      ColorManagementOptions effectiveOptions = options ?? new ColorManagementOptions();
      bool usedColorManagement = false;
      bool skippedIdentity = false;

      if (effectiveOptions.Enabled)
      {
        Guid sourceFormat;
        _frame.GetPixelFormat(out sourceFormat);

        Lcms2PixelFormatInfo fmtInfo;
        // Verified on Windows WIC: APP14 CMYK/YCCK JPEG already decodes to normal ink polarity (0 = 0% ink), so invertCmyk = false.
        if (Lcms2ColorTransform.TryMapPixelFormat(sourceFormat, false, out fmtInfo)
          && (long)width * fmtInfo.BytesPerPixel <= (long)int.MaxValue)
        {
          byte[] iccBytes = TryReadEmbeddedIccProfile(_factory, _frame);
          if (iccBytes == null && Lcms2ColorTransform.IsCmykPixelFormat(sourceFormat))
          {
            iccBytes = effectiveOptions.GetDefaultCmykProfileBytesInternal();
          }

          if (iccBytes != null && iccBytes.Length > 0)
          {
            Lcms2ColorTransform candidateTransform;
            Lcms2CreateStatus status = Lcms2ColorTransform.TryCreate(sourceFormat, false, iccBytes, effectiveOptions, out candidateTransform);
            if (status == Lcms2CreateStatus.Created && candidateTransform != null)
            {
              _lcmsTransform = candidateTransform;
              if (this.TryProbeFirstRowLcms2(width))
              {
                _source = _frame;
                usedColorManagement = true;
                _usedLcms2 = true;
              }
              else
              {
                _lcmsTransform.Dispose();
                _lcmsTransform = null;
                _source = null;
                _rawBuffer = null;
                _bgraBuffer = null;
                _scratchRowCapacity = 0;
              }
            }
            else if (status == Lcms2CreateStatus.SkippedIdentity)
            {
              skippedIdentity = true;
            }
          }
        }

        if (_source == null && _lcmsTransform == null && !skippedIdentity)
        {
          _colorTransform = TryCreateColorTransform(_factory, _frame, out _sourceContexts, out _destContext);
          if (_colorTransform != null)
          {
            if (TryProbeFirstRow(_colorTransform, width, (int)strideLong))
            {
              _source = _colorTransform;
              usedColorManagement = true;
            }
            else
            {
              ReleaseCom(ref _colorTransform);
            }
          }
        }
      }

      if (_source == null && _lcmsTransform == null)
      {
        _converter = TryCreateFormatConverter(_factory, _frame);
        _source = _converter;
      }

      if (_source == null)
      {
        return false;
      }

      _metadata = new TiledImageMetadata(new Size(width, height), dpiX, dpiY, usedColorManagement);
      return true;
    }

    private bool TryProbeFirstRowLcms2(int width)
    {
      try
      {
        Lcms2PixelFormatInfo fmt = _lcmsTransform.Format;
        int rowRawBytes = width * fmt.BytesPerPixel;
        byte[] probeRaw = new byte[rowRawBytes];
        byte[] probeBgra = new byte[width * 4];
        WICRect rect = new WICRect();
        rect.X = 0;
        rect.Y = 0;
        rect.Width = width;
        rect.Height = 1;
        _frame.CopyPixels(ref rect, (uint)rowRawBytes, (uint)rowRawBytes, probeRaw);
        _lcmsTransform.Transform(probeRaw, probeBgra, width);
        return true;
      }
      catch (COMException)
      {
        return false;
      }
      catch (ExternalException)
      {
        return false;
      }
      catch (ArgumentException)
      {
        return false;
      }
    }

    private void CopyRowsLcms2(int startY, int rowCount, byte[] buffer, int bufferStride)
    {
      int width = _metadata.ImageSize.Width;
      int height = _metadata.ImageSize.Height;
      Lcms2PixelFormatInfo fmt = _lcmsTransform.Format;
      int bpp = fmt.BytesPerPixel;
      long rowRawBytes = (long)width * bpp;
      long rowBgraBytes = (long)width * 4L;
      long rowCombinedBytes = rowRawBytes + rowBgraBytes;

      int maxRowsByMem = (int)Math.Max(1L, MaxScratchBytes / rowCombinedBytes);
      int maxRowsByInt = (int)Math.Min((long)int.MaxValue / rowRawBytes, (long)int.MaxValue / rowBgraBytes);
      int sliceCap = Math.Min(Math.Min(DefaultLcmsChunkRows, Math.Min(maxRowsByMem, Math.Max(1, maxRowsByInt))), height);

      int neededRows = Math.Min(sliceCap, rowCount);
      if (_rawBuffer == null || _scratchRowCapacity < neededRows)
      {
        _rawBuffer = new byte[(int)(rowRawBytes * neededRows)];
        _bgraBuffer = new byte[(int)(rowBgraBytes * neededRows)];
        _scratchRowCapacity = neededRows;
      }

      int processed = 0;
      while (processed < rowCount)
      {
        int count = Math.Min(sliceCap, rowCount - processed);
        int pixelCount = width * count;
        WICRect rect = new WICRect();
        rect.X = 0;
        rect.Y = startY + processed;
        rect.Width = width;
        rect.Height = count;

        _frame.CopyPixels(ref rect, (uint)rowRawBytes, (uint)(rowRawBytes * count), _rawBuffer);

        if (fmt.AlphaMode != Lcms2AlphaMode.None && IsAllTransparent(_rawBuffer, pixelCount, bpp, fmt.AlphaMode, fmt.AlphaOffset))
        {
          for (int row = 0; row < count; row++)
          {
            Array.Clear(buffer, (processed + row) * bufferStride, width * 4);
          }

          processed += count;
          continue;
        }

        _lcmsTransform.Transform(_rawBuffer, _bgraBuffer, pixelCount);

        if (fmt.AlphaMode == Lcms2AlphaMode.None)
        {
          int rowBytes = width * 4;
          for (int row = 0; row < count; row++)
          {
            int dstRowOff = (processed + row) * bufferStride;
            Buffer.BlockCopy(_bgraBuffer, row * rowBytes, buffer, dstRowOff, rowBytes);
            int dstEnd = dstRowOff + rowBytes;
            for (int i = dstRowOff + 3; i < dstEnd; i += 4)
            {
              buffer[i] = 255;
            }
          }
        }
        else if (fmt.AlphaMode == Lcms2AlphaMode.Straight8)
        {
          int alphaOffset = fmt.AlphaOffset;
          for (int row = 0; row < count; row++)
          {
            int srcOff = row * width * bpp;
            int bgraOff = row * width * 4;
            int dstOff = (processed + row) * bufferStride;
            for (int x = 0; x < width; x++)
            {
              byte a = _rawBuffer[srcOff + alphaOffset];
              if (a == 0)
              {
                buffer[dstOff] = 0;
                buffer[dstOff + 1] = 0;
                buffer[dstOff + 2] = 0;
                buffer[dstOff + 3] = 0;
              }
              else if (a == 255)
              {
                buffer[dstOff] = _bgraBuffer[bgraOff];
                buffer[dstOff + 1] = _bgraBuffer[bgraOff + 1];
                buffer[dstOff + 2] = _bgraBuffer[bgraOff + 2];
                buffer[dstOff + 3] = 255;
              }
              else
              {
                buffer[dstOff] = (byte)((_bgraBuffer[bgraOff] * a + 127) / 255);
                buffer[dstOff + 1] = (byte)((_bgraBuffer[bgraOff + 1] * a + 127) / 255);
                buffer[dstOff + 2] = (byte)((_bgraBuffer[bgraOff + 2] * a + 127) / 255);
                buffer[dstOff + 3] = a;
              }

              srcOff += bpp;
              bgraOff += 4;
              dstOff += 4;
            }
          }
        }
        else
        {
          int alphaOffset = fmt.AlphaOffset;
          for (int row = 0; row < count; row++)
          {
            int srcOff = row * width * bpp;
            int bgraOff = row * width * 4;
            int dstOff = (processed + row) * bufferStride;
            for (int x = 0; x < width; x++)
            {
              int a16 = _rawBuffer[srcOff + alphaOffset] | (_rawBuffer[srcOff + alphaOffset + 1] << 8);
              byte a = (byte)((a16 * 255 + 32767) / 65535);
              if (a == 0)
              {
                buffer[dstOff] = 0;
                buffer[dstOff + 1] = 0;
                buffer[dstOff + 2] = 0;
                buffer[dstOff + 3] = 0;
              }
              else if (a == 255)
              {
                buffer[dstOff] = _bgraBuffer[bgraOff];
                buffer[dstOff + 1] = _bgraBuffer[bgraOff + 1];
                buffer[dstOff + 2] = _bgraBuffer[bgraOff + 2];
                buffer[dstOff + 3] = 255;
              }
              else
              {
                buffer[dstOff] = (byte)((_bgraBuffer[bgraOff] * a + 127) / 255);
                buffer[dstOff + 1] = (byte)((_bgraBuffer[bgraOff + 1] * a + 127) / 255);
                buffer[dstOff + 2] = (byte)((_bgraBuffer[bgraOff + 2] * a + 127) / 255);
                buffer[dstOff + 3] = a;
              }

              srcOff += bpp;
              bgraOff += 4;
              dstOff += 4;
            }
          }
        }

        processed += count;
      }
    }

    private static bool IsAllTransparent(byte[] rawBuffer, int pixelCount, int bpp, Lcms2AlphaMode alphaMode, int alphaOffset)
    {
      int off = alphaOffset;
      if (alphaMode == Lcms2AlphaMode.Straight8)
      {
        for (int i = 0; i < pixelCount; i++)
        {
          if (rawBuffer[off] != 0)
          {
            return false;
          }

          off += bpp;
        }
      }
      else
      {
        for (int i = 0; i < pixelCount; i++)
        {
          if ((rawBuffer[off] | rawBuffer[off + 1]) != 0)
          {
            return false;
          }

          off += bpp;
        }
      }

      return true;
    }

    private static byte[] TryReadEmbeddedIccProfile(IWICImagingFactory factory, IWICBitmapFrameDecode frame)
    {
      uint contextCount;
      if (frame.GetColorContexts(0U, null, out contextCount) < 0 || contextCount == 0U || contextCount > 16U)
      {
        return null;
      }

      IWICColorContext[] contexts = new IWICColorContext[contextCount];
      try
      {
        for (int i = 0; i < contexts.Length; i++)
        {
          factory.CreateColorContext(out contexts[i]);
        }

        uint actualCount;
        if (frame.GetColorContexts(contextCount, contexts, out actualCount) < 0 || actualCount == 0U)
        {
          return null;
        }

        int limit = (int)Math.Min(actualCount, (uint)contexts.Length);
        for (int i = 0; i < limit; i++)
        {
          IWICColorContext ctx = contexts[i];
          if (ctx == null)
          {
            continue;
          }

          uint type;
          if (ctx.GetType(out type) < 0 || type != WicColorContextProfile)
          {
            continue;
          }

          uint profileSize;
          if (ctx.GetProfileBytes(0U, null, out profileSize) < 0
            || profileSize == 0U
            || profileSize > (uint)ColorManagementOptions.MaxIccProfileBytes)
          {
            continue;
          }

          byte[] profileBytes = new byte[profileSize];
          uint bytesRead;
          if (ctx.GetProfileBytes(profileSize, profileBytes, out bytesRead) >= 0
            && bytesRead > 0U
            && bytesRead <= profileSize)
          {
            if (bytesRead < profileSize)
            {
              byte[] trimmed = new byte[bytesRead];
              Buffer.BlockCopy(profileBytes, 0, trimmed, 0, (int)bytesRead);
              return trimmed;
            }

            return profileBytes;
          }
        }

        return null;
      }
      finally
      {
        for (int i = 0; i < contexts.Length; i++)
        {
          ReleaseCom(ref contexts[i]);
        }
      }
    }

    /// <summary>
    /// 尝试以共享读取模式打开文件句柄并创建 WIC 解码器。
    /// </summary>
    /// <param name="fileName">要打开的图像文件路径。</param>
    /// <returns>成功创建解码器并接管流与句柄所有权时返回 <see langword="true" />；否则返回 <see langword="false" />。</returns>
    private bool TryCreateDecoderShared(string fileName)
    {
      FileStream fs = null;
      bool refAdded = false;
      bool ownershipTransferred = false;
      try
      {
        fs = new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        fs.SafeFileHandle.DangerousAddRef(ref refAdded);
        IntPtr handle = fs.SafeFileHandle.DangerousGetHandle();
        _factory.CreateDecoderFromFileHandle(handle, IntPtr.Zero, WicDecodeMetadataCacheOnDemand, out _decoder);
        if (_decoder == null)
        {
          return false;
        }

        _fileStream = fs;
        _fileHandleRefAdded = refAdded;
        ownershipTransferred = true;
        return true;
      }
      catch (COMException)
      {
        return false;
      }
      catch (ArgumentException)
      {
        // CreateDecoderFromFileHandle 未使用 [PreserveSig]，E_INVALIDARG 等 HRESULT 会被 CLR 映射为 ArgumentException
        return false;
      }
      catch (IOException)
      {
        return false;
      }
      catch (UnauthorizedAccessException)
      {
        return false;
      }
      finally
      {
        // 未成功将流与句柄引用所有权移交给实例字段时，统一释放资源，防止非预期异常（如 OutOfMemoryException）导致泄漏
        if (!ownershipTransferred)
        {
          ReleaseCom(ref _decoder);
          if (fs != null)
          {
            if (refAdded)
            {
              try
              {
                fs.SafeFileHandle.DangerousRelease();
              }
              catch (ObjectDisposedException)
              {
              }
            }

            fs.Dispose();
          }
        }
      }
    }

    private static bool TryProbeFirstRow(IWICBitmapSource source, int width, int stride)
    {
      try
      {
        byte[] probe = new byte[stride];
        WICRect rect = new WICRect();
        rect.X = 0;
        rect.Y = 0;
        rect.Width = width;
        rect.Height = 1;
        source.CopyPixels(ref rect, (uint)stride, (uint)stride, probe);
        return true;
      }
      catch (COMException)
      {
        return false;
      }
    }

    private static float NormalizeDpi(double dpi)
    {
      if (double.IsNaN(dpi) || double.IsInfinity(dpi) || dpi <= 0.0 || dpi > 100000.0)
      {
        return 96F;
      }

      return (float)dpi;
    }

    private static IWICColorTransform TryCreateColorTransform(
      IWICImagingFactory factory,
      IWICBitmapFrameDecode frame,
      out IWICColorContext[] sourceContexts,
      out IWICColorContext destContext)
    {
      sourceContexts = null;
      destContext = null;

      uint contextCount;
      if (frame.GetColorContexts(0U, null, out contextCount) < 0 || contextCount == 0U || contextCount > 16U)
      {
        return null;
      }

      sourceContexts = new IWICColorContext[contextCount];
      for (int i = 0; i < sourceContexts.Length; i++)
      {
        factory.CreateColorContext(out sourceContexts[i]);
      }

      uint actualCount;
      if (frame.GetColorContexts(contextCount, sourceContexts, out actualCount) < 0 || actualCount == 0U)
      {
        return null;
      }

      IWICColorContext iccContext = null;
      int limit = (int)Math.Min(actualCount, (uint)sourceContexts.Length);
      for (int i = 0; i < limit; i++)
      {
        if (sourceContexts[i] == null)
        {
          continue;
        }

        uint type;
        if (sourceContexts[i].GetType(out type) >= 0 && type == WicColorContextProfile)
        {
          iccContext = sourceContexts[i];
          break;
        }
      }

      if (iccContext == null)
      {
        return null;
      }

      factory.CreateColorContext(out destContext);
      if (destContext == null || destContext.InitializeFromExifColorSpace(ExifColorSpaceSrgb) < 0)
      {
        return null;
      }

      IWICColorTransform transform;
      factory.CreateColorTransform(out transform);
      if (transform == null)
      {
        return null;
      }

      Guid targetFormat = PixelFormat32bppPbgra;
      if (transform.Initialize(frame, iccContext, destContext, ref targetFormat) < 0)
      {
        ReleaseCom(ref transform);
        return null;
      }

      return transform;
    }

    private static IWICFormatConverter TryCreateFormatConverter(IWICImagingFactory factory, IWICBitmapFrameDecode frame)
    {
      Guid sourceFormat;
      frame.GetPixelFormat(out sourceFormat);

      IWICFormatConverter converter;
      factory.CreateFormatConverter(out converter);
      if (converter == null)
      {
        return null;
      }

      Guid targetFormat = PixelFormat32bppPbgra;
      bool canConvert;
      converter.CanConvert(ref sourceFormat, ref targetFormat, out canConvert);
      if (!canConvert)
      {
        ReleaseCom(ref converter);
        return null;
      }

      converter.Initialize(frame, ref targetFormat, 0, IntPtr.Zero, 0.0, 0);
      return converter;
    }

    private static void ReleaseCom<T>(ref T comObject) where T : class
    {
      if (comObject != null)
      {
        try
        {
          Marshal.ReleaseComObject(comObject);
        }
        catch (ArgumentException)
        {
        }

        comObject = null;
      }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WICRect
    {
      public int X;

      public int Y;

      public int Width;

      public int Height;
    }

    [ComImport]
    [Guid("00000120-a8f2-4877-ba0a-fd2b6645fb94")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICBitmapSource
    {
      void GetSize(out uint width, out uint height);

      void GetPixelFormat(out Guid pixelFormat);

      void GetResolution(out double dpiX, out double dpiY);

      void CopyPalette(IntPtr palette);

      void CopyPixels(ref WICRect rect, uint stride, uint bufferSize, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] byte[] buffer);
    }

    [ComImport]
    [Guid("3C613A02-34B2-44ea-9A7C-45AEA9C6FD6D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICColorContext
    {
      [PreserveSig]
      int InitializeFromFilename([MarshalAs(UnmanagedType.LPWStr)] string fileName);

      [PreserveSig]
      int InitializeFromMemory([In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 1)] byte[] buffer, uint bufferSize);

      [PreserveSig]
      int InitializeFromExifColorSpace(uint value);

      [PreserveSig]
      int GetType(out uint type);

      [PreserveSig]
      int GetProfileBytes(uint bufferSize, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] byte[] buffer, out uint actualSize);

      [PreserveSig]
      int GetExifColorSpace(out uint value);
    }

    [ComImport]
    [Guid("3B16811B-6A43-4ec9-A813-3D930C13B940")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICBitmapFrameDecode : IWICBitmapSource
    {
      new void GetSize(out uint width, out uint height);

      new void GetPixelFormat(out Guid pixelFormat);

      new void GetResolution(out double dpiX, out double dpiY);

      new void CopyPalette(IntPtr palette);

      new void CopyPixels(ref WICRect rect, uint stride, uint bufferSize, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] byte[] buffer);

      void GetMetadataQueryReader(out IntPtr metadataQueryReader);

      [PreserveSig]
      int GetColorContexts(uint count, [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] IWICColorContext[] colorContexts, out uint actualCount);

      void GetThumbnail(out IWICBitmapSource thumbnail);
    }

    [ComImport]
    [Guid("9EDDE9E7-8DEE-47ea-99DF-E6FAF2ED44BF")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICBitmapDecoder
    {
      void QueryCapability(IntPtr stream, out uint capability);

      void Initialize(IntPtr stream, uint cacheOptions);

      void GetContainerFormat(out Guid containerFormat);

      void GetDecoderInfo(out IntPtr decoderInfo);

      void CopyPalette(IntPtr palette);

      void GetMetadataQueryReader(out IntPtr metadataQueryReader);

      void GetPreview(out IWICBitmapSource preview);

      void GetColorContexts(uint count, IntPtr[] colorContexts, out uint actualCount);

      void GetThumbnail(out IWICBitmapSource thumbnail);

      void GetFrameCount(out uint count);

      void GetFrame(uint index, out IWICBitmapFrameDecode bitmapFrame);
    }

    [ComImport]
    [Guid("00000301-a8f2-4877-ba0a-fd2b6645fb94")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICFormatConverter : IWICBitmapSource
    {
      new void GetSize(out uint width, out uint height);

      new void GetPixelFormat(out Guid pixelFormat);

      new void GetResolution(out double dpiX, out double dpiY);

      new void CopyPalette(IntPtr palette);

      new void CopyPixels(ref WICRect rect, uint stride, uint bufferSize, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] byte[] buffer);

      void Initialize(IWICBitmapSource source, ref Guid dstFormat, int dither, IntPtr palette, double alphaThresholdPercent, int paletteTranslate);

      void CanConvert(ref Guid srcPixelFormat, ref Guid dstPixelFormat, [MarshalAs(UnmanagedType.Bool)] out bool canConvert);
    }

    [ComImport]
    [Guid("B66F034F-D0E2-40ab-B436-6DE39E321A94")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICColorTransform : IWICBitmapSource
    {
      new void GetSize(out uint width, out uint height);

      new void GetPixelFormat(out Guid pixelFormat);

      new void GetResolution(out double dpiX, out double dpiY);

      new void CopyPalette(IntPtr palette);

      new void CopyPixels(ref WICRect rect, uint stride, uint bufferSize, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] byte[] buffer);

      [PreserveSig]
      int Initialize(IWICBitmapSource bitmapSource, IWICColorContext contextSource, IWICColorContext contextDest, ref Guid pixelFmtDest);
    }

    [ComImport]
    [Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICImagingFactory
    {
      void CreateDecoderFromFilename([MarshalAs(UnmanagedType.LPWStr)] string fileName, IntPtr vendor, uint desiredAccess, uint metadataOptions, out IWICBitmapDecoder decoder);

      void CreateDecoderFromStream(IntPtr stream, IntPtr vendor, uint metadataOptions, out IWICBitmapDecoder decoder);

      void CreateDecoderFromFileHandle(IntPtr fileHandle, IntPtr vendor, uint metadataOptions, out IWICBitmapDecoder decoder);

      void CreateComponentInfo(ref Guid clsidComponent, out IntPtr info);

      void CreateDecoder(ref Guid containerFormat, IntPtr vendor, out IWICBitmapDecoder decoder);

      void CreateEncoder(ref Guid containerFormat, IntPtr vendor, out IntPtr encoder);

      void CreatePalette(out IntPtr palette);

      void CreateFormatConverter(out IWICFormatConverter formatConverter);

      void CreateBitmapScaler(out IntPtr bitmapScaler);

      void CreateBitmapClipper(out IntPtr bitmapClipper);

      void CreateBitmapFlipRotator(out IntPtr bitmapFlipRotator);

      void CreateStream(out IntPtr stream);

      void CreateColorContext(out IWICColorContext colorContext);

      void CreateColorTransform(out IWICColorTransform colorTransform);
    }
  }
}
