using System;
using System.Drawing;

namespace DotS
{
  /// <summary>
  /// Describes the loading mode currently active on a <see cref="TiledImageController" />.
  /// </summary>
  public enum TiledImageLoadMode
  {
    /// <summary>
    /// No image is currently loaded by the controller.
    /// </summary>
    None = 0,

    /// <summary>
    /// The image is displayed directly via <c>InnerImageBox.Image</c> without a tile pyramid.
    /// </summary>
    Direct = 1,

    /// <summary>
    /// The image is displayed in <c>VirtualMode</c> backed by a tiled mipmap pyramid.
    /// </summary>
    Tiled = 2
  }

  /// <summary>
  /// Describes immutable metadata reported by an <see cref="ITiledImageDecoder" />.
  /// </summary>
  public sealed class TiledImageMetadata
  {
    private readonly Size _imageSize;

    private readonly float _dpiX;

    private readonly float _dpiY;

    private readonly bool _usedColorManagement;

    /// <summary>
    /// Initializes a new instance of the <see cref="TiledImageMetadata" /> class.
    /// </summary>
    /// <param name="imageSize">The full logical pixel dimensions of the source image.</param>
    /// <param name="dpiX">The horizontal DPI of the source image.</param>
    /// <param name="dpiY">The vertical DPI of the source image.</param>
    /// <param name="usedColorManagement">Whether a non-identity ICC color profile transform is active.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="imageSize" /> has a non-positive width or height.
    /// </exception>
    public TiledImageMetadata(Size imageSize, float dpiX, float dpiY, bool usedColorManagement)
    {
      if (imageSize.Width <= 0 || imageSize.Height <= 0)
      {
        throw new ArgumentOutOfRangeException("imageSize", imageSize, "Image dimensions must be positive.");
      }

      _imageSize = imageSize;
      _dpiX = NormalizeDpi(dpiX);
      _dpiY = NormalizeDpi(dpiY);
      _usedColorManagement = usedColorManagement;
    }

    /// <summary>
    /// Gets the full logical pixel dimensions of the source image.
    /// </summary>
    public Size ImageSize
    {
      get { return _imageSize; }
    }

    /// <summary>
    /// Gets the horizontal DPI of the source image.
    /// </summary>
    public float DpiX
    {
      get { return _dpiX; }
    }

    /// <summary>
    /// Gets the vertical DPI of the source image.
    /// </summary>
    public float DpiY
    {
      get { return _dpiY; }
    }

    /// <summary>
    /// Gets a value indicating whether a non-identity ICC color profile transform is active.
    /// </summary>
    public bool UsedColorManagement
    {
      get { return _usedColorManagement; }
    }

    private static float NormalizeDpi(float dpi)
    {
      if (float.IsNaN(dpi) || float.IsInfinity(dpi) || dpi <= 0F || dpi > 100000F)
      {
        return 96F;
      }

      return dpi;
    }
  }

  /// <summary>
  /// Decodes image rows as 32bpp premultiplied BGRA (PBGRA32) pixels.
  /// Implementations are not required to be thread-safe; callers own and dispose each instance on a single thread.
  /// </summary>
  public interface ITiledImageDecoder : IDisposable
  {
    /// <summary>
    /// Gets the metadata of the opened image.
    /// </summary>
    TiledImageMetadata Metadata { get; }

    /// <summary>
    /// Copies <paramref name="rowCount" /> contiguous full-width rows starting at <paramref name="startY" /> into <paramref name="buffer" /> in PBGRA32 format.
    /// </summary>
    /// <param name="startY">The zero-based starting row index.</param>
    /// <param name="rowCount">The number of rows to copy.</param>
    /// <param name="buffer">The destination byte buffer.</param>
    /// <param name="bufferStride">The byte stride between consecutive rows in <paramref name="buffer" />.</param>
    void CopyRowsPbgra32(int startY, int rowCount, byte[] buffer, int bufferStride);
  }

  /// <summary>
  /// Creates <see cref="ITiledImageDecoder" /> instances for image files.
  /// </summary>
  public interface ITiledImageDecoderFactory
  {
    /// <summary>
    /// Attempts to open the specified image file with a new decoder instance.
    /// </summary>
    /// <param name="fileName">The path of the image file to open.</param>
    /// <param name="decoder">Receives the opened decoder on success, or <see langword="null" /> on failure.</param>
    /// <returns><see langword="true" /> if the file was opened successfully; otherwise, <see langword="false" />.</returns>
    bool TryOpen(string fileName, out ITiledImageDecoder decoder);
  }

  /// <summary>
  /// Configures routing thresholds, pyramid layout, caching, and display options for <see cref="TiledImageController" />.
  /// </summary>
  public sealed class TiledImageLoadOptions
  {
    private int _tileSize = 512;

    private int _maxPreviewDimension = 2048;

    private long _maxCacheBytes = 192L * 1024L * 1024L;

    private long _tiledPixelThreshold = 16L * 1024L * 1024L;

    private int _tiledDimensionThreshold = 8192;

    private long _inMemoryFileThresholdBytes = 64L * 1024L * 1024L;

    private long _inMemoryPyramidThresholdBytes = 64L * 1024L * 1024L;

    private int _decodeChunkRows = 64;

    private string _cacheDirectory;

    private bool _autoZoomToFitOnTiledLoad = true;

    private bool _preferColorManagedDirectLoad = true;

    private ColorManagementOptions _colorManagement = new ColorManagementOptions();

    /// <summary>
    /// Gets or sets the square tile edge length in pixels. Must be an even value between 64 and 2048.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside [64, 2048] or is odd.</exception>
    public int TileSize
    {
      get { return _tileSize; }
      set
      {
        if (value < 64 || value > 2048 || (value & 1) != 0)
        {
          throw new ArgumentOutOfRangeException("value", value, "TileSize must be an even integer between 64 and 2048.");
        }

        _tileSize = value;
      }
    }

    /// <summary>
    /// Gets or sets the maximum edge length in pixels for the fast initial preview bitmap and top pyramid stop condition.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside [256, 8192].</exception>
    public int MaxPreviewDimension
    {
      get { return _maxPreviewDimension; }
      set
      {
        if (value < 256 || value > 8192)
        {
          throw new ArgumentOutOfRangeException("value", value, "MaxPreviewDimension must be between 256 and 8192.");
        }

        _maxPreviewDimension = value;
      }
    }

    /// <summary>
    /// Gets or sets the maximum byte budget for decoded tile bitmaps retained in the UI-thread LRU cache.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 16 MiB.</exception>
    public long MaxCacheBytes
    {
      get { return _maxCacheBytes; }
      set
      {
        long minBytes = 16L * 1024L * 1024L;
        if (value < minBytes)
        {
          throw new ArgumentOutOfRangeException("value", value, "MaxCacheBytes must be at least 16 MiB.");
        }

        _maxCacheBytes = value;
      }
    }

    /// <summary>
    /// Gets or sets the total pixel count threshold above which images enter tiled pyramid mode.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public long TiledPixelThreshold
    {
      get { return _tiledPixelThreshold; }
      set
      {
        if (value < 1L)
        {
          throw new ArgumentOutOfRangeException("value", value, "TiledPixelThreshold must be at least 1.");
        }

        _tiledPixelThreshold = value;
      }
    }

    /// <summary>
    /// Gets or sets the single-edge pixel threshold above which images enter tiled pyramid mode.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 256.</exception>
    public int TiledDimensionThreshold
    {
      get { return _tiledDimensionThreshold; }
      set
      {
        if (value < 256)
        {
          throw new ArgumentOutOfRangeException("value", value, "TiledDimensionThreshold must be at least 256.");
        }

        _tiledDimensionThreshold = value;
      }
    }

    /// <summary>
    /// Gets or sets the file size threshold in bytes above which images enter tiled mode or stream from disk.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public long InMemoryFileThresholdBytes
    {
      get { return _inMemoryFileThresholdBytes; }
      set
      {
        if (value < 1L)
        {
          throw new ArgumentOutOfRangeException("value", value, "InMemoryFileThresholdBytes must be at least 1.");
        }

        _inMemoryFileThresholdBytes = value;
      }
    }

    /// <summary>
    /// Gets or sets the maximum total pyramid size in bytes allowed to stay in memory instead of a temporary cache file.
    /// Set to <c>0</c> to always use a temporary disk file.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public long InMemoryPyramidThresholdBytes
    {
      get { return _inMemoryPyramidThresholdBytes; }
      set
      {
        if (value < 0L)
        {
          throw new ArgumentOutOfRangeException("value", value, "InMemoryPyramidThresholdBytes cannot be negative.");
        }

        _inMemoryPyramidThresholdBytes = value;
      }
    }

    /// <summary>
    /// Gets or sets the number of source rows decoded per chunk during background pyramid construction.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside [1, 512].</exception>
    public int DecodeChunkRows
    {
      get { return _decodeChunkRows; }
      set
      {
        if (value < 1 || value > 512)
        {
          throw new ArgumentOutOfRangeException("value", value, "DecodeChunkRows must be between 1 and 512.");
        }

        _decodeChunkRows = value;
      }
    }

    /// <summary>
    /// Gets or sets the directory used for temporary pyramid cache files.
    /// When <see langword="null" /> or empty, the system temporary directory is used.
    /// </summary>
    /// <exception cref="ArgumentException">The specified path contains invalid characters.</exception>
    public string CacheDirectory
    {
      get { return _cacheDirectory; }
      set
      {
        if (!string.IsNullOrEmpty(value))
        {
          char[] invalid = System.IO.Path.GetInvalidPathChars();
          if (value.IndexOfAny(invalid) >= 0)
          {
            throw new ArgumentException("CacheDirectory contains invalid path characters.", "value");
          }
        }

        _cacheDirectory = string.IsNullOrEmpty(value) ? null : value;
      }
    }

    /// <summary>
    /// Gets or sets a value indicating whether <c>ZoomToFit()</c> is called automatically in <c>SizeMode.Normal</c> when entering tiled mode.
    /// </summary>
    public bool AutoZoomToFitOnTiledLoad
    {
      get { return _autoZoomToFitOnTiledLoad; }
      set { _autoZoomToFitOnTiledLoad = value; }
    }

    /// <summary>
    /// Gets or sets a value indicating whether small images with an active non-identity color profile transform
    /// bypass GDI+ and decode through the color-managed WIC pipeline directly.
    /// </summary>
    public bool PreferColorManagedDirectLoad
    {
      get { return _preferColorManagedDirectLoad; }
      set { _preferColorManagedDirectLoad = value; }
    }

    /// <summary>
    /// Gets the ICC color management options used when opening images with the default WIC decoder.
    /// </summary>
    public ColorManagementOptions ColorManagement
    {
      get { return _colorManagement; }
    }

    /// <summary>
    /// Creates a deep snapshot copy of this options instance.
    /// </summary>
    /// <returns>A new <see cref="TiledImageLoadOptions" /> containing the same values.</returns>
    public TiledImageLoadOptions Clone()
    {
      TiledImageLoadOptions copy = new TiledImageLoadOptions();
      copy._tileSize = _tileSize;
      copy._maxPreviewDimension = _maxPreviewDimension;
      copy._maxCacheBytes = _maxCacheBytes;
      copy._tiledPixelThreshold = _tiledPixelThreshold;
      copy._tiledDimensionThreshold = _tiledDimensionThreshold;
      copy._inMemoryFileThresholdBytes = _inMemoryFileThresholdBytes;
      copy._inMemoryPyramidThresholdBytes = _inMemoryPyramidThresholdBytes;
      copy._decodeChunkRows = _decodeChunkRows;
      copy._cacheDirectory = _cacheDirectory;
      copy._autoZoomToFitOnTiledLoad = _autoZoomToFitOnTiledLoad;
      copy._preferColorManagedDirectLoad = _preferColorManagedDirectLoad;
      copy._colorManagement = _colorManagement.Clone();
      return copy;
    }
  }

  /// <summary>
  /// Describes the outcome of loading an image through <see cref="TiledImageController" />.
  /// </summary>
  public sealed class TiledImageLoadResult
  {
    private readonly TiledImageLoadMode _mode;

    private readonly Size _imageSize;

    private readonly float _dpiX;

    private readonly float _dpiY;

    private readonly Size _previewSize;

    private readonly int _levelCount;

    private readonly bool _usedWicFallback;

    private readonly bool _usedColorManagement;

    private readonly bool _isInMemoryPyramid;

    private readonly string _fileName;

    /// <summary>
    /// Initializes a new instance of the <see cref="TiledImageLoadResult" /> class.
    /// </summary>
    /// <param name="mode">The resulting load mode.</param>
    /// <param name="imageSize">The full source image size in pixels.</param>
    /// <param name="dpiX">The horizontal DPI.</param>
    /// <param name="dpiY">The vertical DPI.</param>
    /// <param name="previewSize">The initial preview bitmap size in pixels, or <see cref="Size.Empty" /> in direct mode.</param>
    /// <param name="levelCount">The pyramid level count in tiled mode, or 0 in direct mode.</param>
    /// <param name="usedWicFallback">Whether WIC was used as a fallback decoder.</param>
    /// <param name="usedColorManagement">Whether color management was applied by the decoder.</param>
    /// <param name="isInMemoryPyramid">Whether the pyramid is stored completely in memory.</param>
    /// <param name="fileName">The source file path or identifier.</param>
    public TiledImageLoadResult(
      TiledImageLoadMode mode,
      Size imageSize,
      float dpiX,
      float dpiY,
      Size previewSize,
      int levelCount,
      bool usedWicFallback,
      bool usedColorManagement,
      bool isInMemoryPyramid,
      string fileName)
    {
      _mode = mode;
      _imageSize = imageSize;
      _dpiX = dpiX;
      _dpiY = dpiY;
      _previewSize = previewSize;
      _levelCount = levelCount;
      _usedWicFallback = usedWicFallback;
      _usedColorManagement = usedColorManagement;
      _isInMemoryPyramid = isInMemoryPyramid;
      _fileName = fileName;
    }

    /// <summary>
    /// Gets the resulting load mode.
    /// </summary>
    public TiledImageLoadMode Mode
    {
      get { return _mode; }
    }

    /// <summary>
    /// Gets the full source image size in pixels.
    /// </summary>
    public Size ImageSize
    {
      get { return _imageSize; }
    }

    /// <summary>
    /// Gets the horizontal DPI.
    /// </summary>
    public float DpiX
    {
      get { return _dpiX; }
    }

    /// <summary>
    /// Gets the vertical DPI.
    /// </summary>
    public float DpiY
    {
      get { return _dpiY; }
    }

    /// <summary>
    /// Gets the initial preview bitmap size in pixels, or <see cref="Size.Empty" /> in direct mode.
    /// </summary>
    public Size PreviewSize
    {
      get { return _previewSize; }
    }

    /// <summary>
    /// Gets the pyramid level count in tiled mode, or 0 in direct mode.
    /// </summary>
    public int LevelCount
    {
      get { return _levelCount; }
    }

    /// <summary>
    /// Gets a value indicating whether WIC was used as a fallback decoder.
    /// </summary>
    public bool UsedWicFallback
    {
      get { return _usedWicFallback; }
    }

    /// <summary>
    /// Gets a value indicating whether an embedded color profile transform was applied.
    /// </summary>
    public bool UsedColorManagement
    {
      get { return _usedColorManagement; }
    }

    /// <summary>
    /// Gets a value indicating whether the pyramid is stored completely in memory.
    /// </summary>
    public bool IsInMemoryPyramid
    {
      get { return _isInMemoryPyramid; }
    }

    /// <summary>
    /// Gets the source file path or identifier.
    /// </summary>
    public string FileName
    {
      get { return _fileName; }
    }
  }

  /// <summary>
  /// Provides progress and completion details for background tile pyramid construction.
  /// </summary>
  public sealed class TiledImageProgressEventArgs : EventArgs
  {
    private readonly double _progress;

    private readonly bool _isCompleted;

    private readonly Exception _error;

    /// <summary>
    /// Initializes a new instance of the <see cref="TiledImageProgressEventArgs" /> class.
    /// </summary>
    /// <param name="progress">Build progress in the range [0.0, 1.0].</param>
    /// <param name="isCompleted">Whether background building has finished (successfully or with an error).</param>
    /// <param name="error">The error encountered during building, or <see langword="null" />.</param>
    public TiledImageProgressEventArgs(double progress, bool isCompleted, Exception error)
    {
      _progress = progress;
      _isCompleted = isCompleted;
      _error = error;
    }

    /// <summary>
    /// Gets the build progress in the range [0.0, 1.0].
    /// </summary>
    public double Progress
    {
      get { return _progress; }
    }

    /// <summary>
    /// Gets a value indicating whether background building has finished.
    /// </summary>
    public bool IsCompleted
    {
      get { return _isCompleted; }
    }

    /// <summary>
    /// Gets the error encountered during building, or <see langword="null" /> if none occurred.
    /// </summary>
    public Exception Error
    {
      get { return _error; }
    }
  }
}
