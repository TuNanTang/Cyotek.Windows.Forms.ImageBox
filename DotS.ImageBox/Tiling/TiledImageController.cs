using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Cyotek.Windows.Forms;
using CyotekImageBox = Cyotek.Windows.Forms.ImageBox;

namespace DotS
{
  /// <summary>
  /// Manages direct vs. tiled mipmap pyramid loading, disjoint tile rendering, asynchronous tile decoding,
  /// LRU bitmap caching, and automatic DPI synchronization for a <see cref="DotS.ImageBox" /> control.
  /// </summary>
  public sealed class TiledImageController : IDisposable
  {
    private const float MinSrcExtent = 1e-4F;

    private readonly ImageBox _imageBox;

    private readonly CyotekImageBox _innerImageBox;

    private readonly TiledImageLoadOptions _options = new TiledImageLoadOptions();

    private TiledImageLoadOptions _activeOptions = new TiledImageLoadOptions();

    private readonly TileLruCache _cache;

    private readonly ImageAttributes _tileImageAttributes;

    private readonly object _queueLock = new object();

    private readonly List<TileKey> _pendingTiles = new List<TileKey>();

    private readonly Dictionary<TileKey, int> _inFlightTiles = new Dictionary<TileKey, int>();

    private readonly Dictionary<TileKey, int> _failedTiles = new Dictionary<TileKey, int>();

    private Thread _readerThread;

    private bool _workerStop;

    private int _generation;

    private TiledImageLoadMode _mode = TiledImageLoadMode.None;

    private TilePyramidLayout _layout;

    private TilePyramidStore _store;

    private Bitmap _previewBitmap;

    private Image _directImage;

    private Stream _directStream;

    private TiledImageMetadata _metadata;

    private double _buildProgress;

    private bool _isBuildCompleted;

    private Exception _buildError;

    private int _lastRenderedLevel = -1;

    private bool _rulerDpiWasAutoSet;

    private bool _isUpdatingHost;

    private bool _disposed;

    // Merged BandReady state guarded by _queueLock.
    private bool _progressDispatchPending;

    private int _progressDispatchGeneration;

    private bool _hasPendingDirtyRows;

    private float _pendingDirtyTop;

    private float _pendingDirtyBottom;

    private double _pendingProgress;

    private bool _pendingIsCompleted;

    private Exception _pendingError;

    // 控件句柄尚未创建期间挂起的 UI 通知标记（由 _queueLock 保护）。
    private bool _pendingHandleCreatedNotification;

    // UI-thread cached anti-thrashing eligible set S.
    private bool _hasEligibleSet;

    private int _eligibleGen;

    private int _eligibleLevel;

    private int _eligibleVtxMin;

    private int _eligibleVtxMax;

    private int _eligibleVtyMin;

    private int _eligibleVtyMax;

    private long _eligibleCenterX;

    private long _eligibleCenterY;

    private int _eligibleCapacity;

    private bool _eligibleAllInViewport;

    private Dictionary<TileKey, byte> _eligibleSet;

    /// <summary>
    /// Initializes a new instance of the <see cref="TiledImageController" /> class attached to the specified control.
    /// </summary>
    /// <param name="imageBox">The host <see cref="DotS.ImageBox" /> control.</param>
    /// <exception cref="ArgumentNullException"><paramref name="imageBox" /> is <see langword="null" />.</exception>
    public TiledImageController(ImageBox imageBox)
    {
      if (imageBox == null)
      {
        throw new ArgumentNullException("imageBox");
      }

      _imageBox = imageBox;
      _innerImageBox = imageBox.InnerImageBox;
      _cache = new TileLruCache(_options.MaxCacheBytes);
      _tileImageAttributes = new ImageAttributes();
      _tileImageAttributes.SetWrapMode(WrapMode.TileFlipXY);

      _innerImageBox.VirtualDraw += this.InnerImageBox_VirtualDraw;
      _innerImageBox.VirtualModeChanged += this.InnerImageBox_VirtualModeChanged;
      _imageBox.HandleCreated += this.ImageBox_HandleCreated;

      _readerThread = new Thread(this.TileReaderWorkerLoop);
      _readerThread.Name = "DotS.TileReader";
      _readerThread.IsBackground = true;
      _readerThread.Start();
    }

    /// <summary>
    /// Raised on the UI thread when background pyramid build progress changes or completes.
    /// </summary>
    public event EventHandler<TiledImageProgressEventArgs> BuildProgressChanged;

    /// <summary>
    /// Raised on the UI thread when the controller mode or loaded image state changes.
    /// </summary>
    public event EventHandler StateChanged;

    /// <summary>
    /// Gets the mutable options object used as a template for subsequent load calls.
    /// </summary>
    public TiledImageLoadOptions Options
    {
      get { return _options; }
    }

    /// <summary>
    /// Gets the active image loading mode.
    /// </summary>
    public TiledImageLoadMode Mode
    {
      get { return _mode; }
    }

    /// <summary>
    /// Gets a value indicating whether the controller is currently displaying an image in tiled pyramid mode.
    /// </summary>
    public bool IsTiledMode
    {
      get { return _mode == TiledImageLoadMode.Tiled && _layout != null; }
    }

    /// <summary>
    /// Gets the active pyramid layout in tiled mode, or <see langword="null" /> otherwise.
    /// </summary>
    public TilePyramidLayout Layout
    {
      get { return _layout; }
    }

    /// <summary>
    /// Gets metadata for the currently loaded image, or <see langword="null" /> when no image is loaded.
    /// </summary>
    public TiledImageMetadata Metadata
    {
      get { return _metadata; }
    }

    /// <summary>
    /// Gets the current background pyramid build progress in the range [0.0, 1.0].
    /// </summary>
    public double BuildProgress
    {
      get
      {
        lock (_queueLock)
        {
          return _buildProgress;
        }
      }
    }

    /// <summary>
    /// Gets a value indicating whether background pyramid building has completed.
    /// </summary>
    public bool IsBuildCompleted
    {
      get
      {
        lock (_queueLock)
        {
          return _isBuildCompleted;
        }
      }
    }

    /// <summary>
    /// Gets the error encountered during background pyramid building, or <see langword="null" />.
    /// </summary>
    public Exception BuildError
    {
      get
      {
        lock (_queueLock)
        {
          return _buildError;
        }
      }
    }

    /// <summary>
    /// Gets the pyramid level rendered in the most recent paint pass, or <c>-1</c> if only the preview bitmap was drawn.
    /// </summary>
    public int LastRenderedLevel
    {
      get { return _lastRenderedLevel; }
    }

    /// <summary>
    /// Gets the number of decoded tile bitmaps currently held in the LRU cache.
    /// </summary>
    public int CachedTileCount
    {
      get { return _cache.Count; }
    }

    /// <summary>
    /// Gets the total byte size of decoded tile bitmaps currently held in the LRU cache.
    /// </summary>
    public long CachedBytes
    {
      get { return _cache.CurrentBytes; }
    }

    /// <summary>
    /// Creates an extended <see cref="ZoomLevelCollection" /> containing low-percentage steps (1%, 2%, 3%, 5%)
    /// suitable for large tiled images without reverse zoom jumps when scrolling down from <c>ZoomToFit()</c>.
    /// </summary>
    /// <returns>A new <see cref="ZoomLevelCollection" /> spanning 1% to 3500%.</returns>
    public static ZoomLevelCollection CreateExtendedZoomLevels()
    {
      return new ZoomLevelCollection(new int[]
      {
        1, 2, 3, 5, 7, 10, 15, 20, 25, 30, 50, 70, 100, 150, 200, 300, 400, 500, 600, 700, 800, 1200, 1600, 2400, 3500
      });
    }

    /// <summary>
    /// Loads an image file using the default <see cref="WicTiledImageDecoderFactory" />.
    /// </summary>
    /// <param name="fileName">The path to the image file to load.</param>
    /// <returns>A <see cref="TiledImageLoadResult" /> describing how the image was loaded.</returns>
    public TiledImageLoadResult LoadFile(string fileName)
    {
      this.ThrowIfDisposed();
      TiledImageLoadOptions options = _options.Clone();
      ITiledImageDecoderFactory factory = options.ColorManagement.IsDefault()
        ? (ITiledImageDecoderFactory)WicTiledImageDecoderFactory.Instance
        : new WicTiledImageDecoderFactory(options.ColorManagement);
      return this.LoadFileCore(fileName, factory, options);
    }

    /// <summary>
    /// Loads an image file using the specified <see cref="ITiledImageDecoderFactory" />.
    /// </summary>
    /// <param name="fileName">The path to the image file to load.</param>
    /// <param name="decoderFactory">The decoder factory used to probe and build tiled images.</param>
    /// <returns>A <see cref="TiledImageLoadResult" /> describing how the image was loaded.</returns>
    /// <exception cref="ObjectDisposedException">The controller has been disposed.</exception>
    /// <exception cref="ArgumentException"><paramref name="fileName" /> is null or empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="decoderFactory" /> is <see langword="null" />.</exception>
    public TiledImageLoadResult LoadFile(string fileName, ITiledImageDecoderFactory decoderFactory)
    {
      this.ThrowIfDisposed();
      return this.LoadFileCore(fileName, decoderFactory, _options.Clone());
    }

    private TiledImageLoadResult LoadFileCore(string fileName, ITiledImageDecoderFactory decoderFactory, TiledImageLoadOptions options)
    {
      if (string.IsNullOrEmpty(fileName))
      {
        throw new ArgumentException("fileName cannot be null or empty.", "fileName");
      }

      if (decoderFactory == null)
      {
        throw new ArgumentNullException("decoderFactory");
      }

      FileInfo fileInfo = new FileInfo(fileName);
      if (!fileInfo.Exists)
      {
        throw new FileNotFoundException("The specified image file was not found.", fileName);
      }

      ITiledImageDecoder probeDecoder = null;
      bool openedWithDecoder = decoderFactory.TryOpen(fileName, out probeDecoder) && probeDecoder != null;

      if (openedWithDecoder)
      {
        try
        {
          TiledImageMetadata meta = probeDecoder.Metadata;
          long pixels = (long)meta.ImageSize.Width * meta.ImageSize.Height;
          int maxDim = Math.Max(meta.ImageSize.Width, meta.ImageSize.Height);
          bool shouldTile = pixels > options.TiledPixelThreshold
            || maxDim > options.TiledDimensionThreshold
            || fileInfo.Length > options.InMemoryFileThresholdBytes;

          if (shouldTile)
          {
            // 所有权移交至 LoadTiledCore，置空以避免外层 finally 重复释放。
            ITiledImageDecoder tiledDecoder = probeDecoder;
            probeDecoder = null;
            return this.LoadTiledCore(tiledDecoder, decoderFactory, fileName, options, true);
          }

          // Branch B: below all thresholds; prefer color-managed WIC decode when an active non-identity ICC transform applies (except GIF).
          bool preferColorManagedDirect = options.PreferColorManagedDirectLoad
            && meta.UsedColorManagement
            && !IsGif(probeDecoder, fileName);

          if (!preferColorManagedDirect)
          {
            Stream newStream = null;
            Image newImage = null;
            Exception gdiException = null;

            try
            {
              newStream = new MemoryStream(File.ReadAllBytes(fileName));
              newImage = Image.FromStream(newStream, false, false);
            }
            catch (ArgumentException ex)
            {
              gdiException = ex;
            }
            catch (OutOfMemoryException ex)
            {
              gdiException = ex;
            }
            catch (ExternalException ex)
            {
              gdiException = ex;
            }

            if (gdiException == null && newImage != null)
            {
              probeDecoder.Dispose();
              probeDecoder = null;
              TiledImageMetadata directMeta = new TiledImageMetadata(newImage.Size, meta.DpiX, meta.DpiY, false);
              try
              {
                this.CommitDirectSession(newImage, newStream, directMeta, options);
              }
              catch
              {
                newImage.Dispose();
                newStream.Dispose();
                throw;
              }

              return new TiledImageLoadResult(
                TiledImageLoadMode.Direct,
                newImage.Size,
                directMeta.DpiX,
                directMeta.DpiY,
                Size.Empty,
                0,
                false,
                false,
                false,
                fileName);
            }

            if (newImage != null)
            {
              newImage.Dispose();
            }

            if (newStream != null)
            {
              newStream.Dispose();
            }
          }

          // Color-managed direct route or GDI+ rejected this format: decode full-size via the open decoder (no downsampling, no pyramid).
          Bitmap fullBitmap = WicTiledImageDecoder.RenderPreview(probeDecoder, maxDim);
          probeDecoder.Dispose();
          probeDecoder = null;

          try
          {
            this.CommitDirectSession(fullBitmap, null, meta, options);
          }
          catch
          {
            fullBitmap.Dispose();
            throw;
          }

          return new TiledImageLoadResult(
            TiledImageLoadMode.Direct,
            meta.ImageSize,
            meta.DpiX,
            meta.DpiY,
            Size.Empty,
            0,
            true,
            meta.UsedColorManagement,
            false,
            fileName);
        }
        finally
        {
          // 确保在 Metadata 读取、File.ReadAllBytes 或 RenderPreview 等任意路径抛出未捕获异常时释放探测解码器。
          if (probeDecoder != null)
          {
            probeDecoder.Dispose();
          }
        }
      }

      // Branch C: decoder factory cannot open this file; fallback directly to GDI+.
      Stream fallbackStream = null;
      Image fallbackImage = null;
      try
      {
        fallbackStream = fileInfo.Length <= options.InMemoryFileThresholdBytes
          ? (Stream)new MemoryStream(File.ReadAllBytes(fileName))
          : new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        fallbackImage = Image.FromStream(fallbackStream, false, false);
      }
      catch
      {
        if (fallbackImage != null)
        {
          fallbackImage.Dispose();
        }

        if (fallbackStream != null)
        {
          fallbackStream.Dispose();
        }

        throw;
      }

      TiledImageMetadata fallbackMeta = new TiledImageMetadata(
        fallbackImage.Size,
        fallbackImage.HorizontalResolution,
        fallbackImage.VerticalResolution,
        false);

      try
      {
        this.CommitDirectSession(fallbackImage, fallbackStream, fallbackMeta, options);
      }
      catch
      {
        fallbackImage.Dispose();
        fallbackStream.Dispose();
        throw;
      }

      return new TiledImageLoadResult(
        TiledImageLoadMode.Direct,
        fallbackImage.Size,
        fallbackMeta.DpiX,
        fallbackMeta.DpiY,
        Size.Empty,
        0,
        false,
        false,
        false,
        fileName);
    }

    private static bool IsGif(ITiledImageDecoder probeDecoder, string fileName)
    {
      WicTiledImageDecoder wicDecoder = probeDecoder as WicTiledImageDecoder;
      if (wicDecoder != null)
      {
        return wicDecoder.IsGifContainer;
      }

      try
      {
        using (FileStream fs = new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
          byte[] header = new byte[6];
          int read = fs.Read(header, 0, 6);
          if (read < 6)
          {
            return false;
          }

          return header[0] == (byte)'G'
            && header[1] == (byte)'I'
            && header[2] == (byte)'F'
            && header[3] == (byte)'8'
            && (header[4] == (byte)'7' || header[4] == (byte)'9')
            && header[5] == (byte)'a';
        }
      }
      catch (IOException)
      {
        return false;
      }
      catch (UnauthorizedAccessException)
      {
        return false;
      }
    }

    /// <summary>
    /// Forces tiled pyramid loading from caller-supplied decoders (useful for tests or non-file sources).
    /// </summary>
    /// <param name="initialDecoder">The decoder used to render the initial preview bitmap. Disposed by this method.</param>
    /// <param name="backgroundDecoderFactory">The factory used by the background thread to build the full pyramid.</param>
    /// <param name="sourceIdentifier">The file path or logical identifier passed to <paramref name="backgroundDecoderFactory" />.</param>
    /// <returns>A <see cref="TiledImageLoadResult" /> describing the tiled session.</returns>
    /// <exception cref="ObjectDisposedException">The controller has been disposed.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="initialDecoder" /> or <paramref name="backgroundDecoderFactory" /> is <see langword="null" />.</exception>
    public TiledImageLoadResult LoadTiled(
      ITiledImageDecoder initialDecoder,
      ITiledImageDecoderFactory backgroundDecoderFactory,
      string sourceIdentifier)
    {
      this.ThrowIfDisposed();

      if (initialDecoder == null)
      {
        throw new ArgumentNullException("initialDecoder");
      }

      if (backgroundDecoderFactory == null)
      {
        throw new ArgumentNullException("backgroundDecoderFactory");
      }

      return this.LoadTiledCore(initialDecoder, backgroundDecoderFactory, sourceIdentifier, _options.Clone(), false);
    }

    /// <summary>
    /// Cancels any active background pyramid build and tile reads, releases all resources, and resets the host control.
    /// </summary>
    public void Clear()
    {
      if (_disposed)
      {
        return;
      }

      this.CommitClearSession();
    }

    /// <summary>
    /// Computes the clipped destination rectangle (using shared integer boundaries) and valid source rectangle
    /// for a tile in the active pyramid layout so external overlays (such as masks) align pixel-for-pixel.
    /// </summary>
    /// <param name="level">The zero-based pyramid level.</param>
    /// <param name="tx">The zero-based tile column index.</param>
    /// <param name="ty">The zero-based tile row index.</param>
    /// <param name="clipBounds">The client-space clipping rectangle.</param>
    /// <param name="destRect">Receives the integer destination rectangle in <c>InnerImageBox</c> client coordinates.</param>
    /// <param name="sourceRect">Receives the floating-point source rectangle within the tile.</param>
    /// <returns><see langword="true" /> if the tile intersects <paramref name="clipBounds" />; otherwise, <see langword="false" />.</returns>
    public bool TryGetTileDrawRect(
      int level,
      int tx,
      int ty,
      Rectangle clipBounds,
      out Rectangle destRect,
      out RectangleF sourceRect)
    {
      destRect = Rectangle.Empty;
      sourceRect = RectangleF.Empty;

      if (_disposed || _layout == null || _imageBox.IsDisposed || _innerImageBox.IsDisposed)
      {
        return false;
      }

      RulerAxisMapping axisX;
      RulerAxisMapping axisY;
      _imageBox.GetCurrentAxisMappings(out axisX, out axisY);
      if (!axisX.IsValid || !axisY.IsValid)
      {
        return false;
      }

      return _layout.TryGetTileDrawRect(
        level,
        tx,
        ty,
        axisX.OriginInClient,
        axisX.ScreenPixelsPerImagePixel,
        axisY.OriginInClient,
        axisY.ScreenPixelsPerImagePixel,
        clipBounds,
        out destRect,
        out sourceRect);
    }

    /// <summary>
    /// Marks that the user manually changed ruler DPI so switching back to a normal image preserves the user setting.
    /// </summary>
    public void NotifyUserChangedRulerDpi()
    {
      _rulerDpiWasAutoSet = false;
    }

    /// <summary>
    /// Releases all resources used by the controller and signals the background tile reader thread to exit without blocking.
    /// </summary>
    public void Dispose()
    {
      if (_disposed)
      {
        return;
      }

      _disposed = true;

      if (!_innerImageBox.IsDisposed)
      {
        _innerImageBox.VirtualDraw -= this.InnerImageBox_VirtualDraw;
        _innerImageBox.VirtualModeChanged -= this.InnerImageBox_VirtualModeChanged;
      }

      if (!_imageBox.IsDisposed)
      {
        _imageBox.HandleCreated -= this.ImageBox_HandleCreated;
      }

      this.ReleaseSessionCore(true);

      lock (_queueLock)
      {
        _workerStop = true;
        _pendingTiles.Clear();
        _inFlightTiles.Clear();
        _failedTiles.Clear();
        _progressDispatchPending = false;
        _pendingHandleCreatedNotification = false;
        _hasPendingDirtyRows = false;
        Monitor.PulseAll(_queueLock);
      }

      _cache.Dispose();
      _tileImageAttributes.Dispose();
    }

    private TiledImageLoadResult LoadTiledCore(
      ITiledImageDecoder initialDecoder,
      ITiledImageDecoderFactory backgroundDecoderFactory,
      string sourceIdentifier,
      TiledImageLoadOptions options,
      bool usedWicFallback)
    {
      TiledImageMetadata meta = initialDecoder.Metadata;
      Bitmap preview = null;
      TilePyramidLayout layout = null;
      TilePyramidStore store = null;

      try
      {
        preview = WicTiledImageDecoder.RenderPreview(initialDecoder, options.MaxPreviewDimension);
      }
      finally
      {
        initialDecoder.Dispose();
      }

      try
      {
        layout = new TilePyramidLayout(
          meta.ImageSize.Width,
          meta.ImageSize.Height,
          options.TileSize,
          options.MaxPreviewDimension);

        store = new TilePyramidStore(
          layout,
          options.InMemoryPyramidThresholdBytes,
          options.DecodeChunkRows,
          options.CacheDirectory);
      }
      catch
      {
        if (store != null)
        {
          store.Dispose();
        }

        if (preview != null)
        {
          preview.Dispose();
        }

        throw;
      }

      int newGen;
      TilePyramidStore oldStore;
      Bitmap oldPreview;
      Image oldDirectImage;
      Stream oldDirectStream;

      // Step 1: advance generation and clear queues/dispatch state.
      lock (_queueLock)
      {
        _generation++;
        newGen = _generation;
        _pendingTiles.Clear();
        _inFlightTiles.Clear();
        _failedTiles.Clear();
        _progressDispatchPending = false;
        _pendingHandleCreatedNotification = false;
        _hasPendingDirtyRows = false;
        _pendingError = null;
        _pendingIsCompleted = false;
        _pendingProgress = 0.0;
        _buildProgress = 0.0;
        _isBuildCompleted = false;
        _buildError = null;
      }

      _hasEligibleSet = false;
      _eligibleSet = null;

      // Step 2: stash old session resources.
      oldStore = _store;
      oldPreview = _previewBitmap;
      oldDirectImage = _directImage;
      oldDirectStream = _directStream;

      // Step 3: clear LRU cache.
      _cache.Clear();
      _cache.MaxBytes = options.MaxCacheBytes;

      // Step 4: assign all new session fields before updating the host control.
      _mode = TiledImageLoadMode.Tiled;
      _layout = layout;
      _store = store;
      _previewBitmap = preview;
      _directImage = null;
      _directStream = null;
      _metadata = meta;
      _lastRenderedLevel = -1;
      _activeOptions = options;

      store.BandReady += delegate(object sender, BandReadyEventArgs e)
      {
        this.OnStoreBandReady(newGen, e);
      };

      // Step 5: update host control atomically.
      _isUpdatingHost = true;
      _innerImageBox.BeginUpdate();
      try
      {
        _innerImageBox.Image = null;
        _innerImageBox.VirtualSize = meta.ImageSize;
        _innerImageBox.VirtualMode = true;

        _imageBox.RulerDpiX = meta.DpiX;
        _imageBox.RulerDpiY = meta.DpiY;
        _rulerDpiWasAutoSet = true;

        if (options.AutoZoomToFitOnTiledLoad && _innerImageBox.SizeMode == ImageBoxSizeMode.Normal)
        {
          _innerImageBox.ZoomToFit();
        }
      }
      finally
      {
        _innerImageBox.EndUpdate();
        _isUpdatingHost = false;
      }

      // Step 6: dispose old resources (Image before its backing Stream).
      if (oldStore != null)
      {
        oldStore.Dispose();
      }

      if (oldPreview != null)
      {
        oldPreview.Dispose();
      }

      if (oldDirectImage != null)
      {
        oldDirectImage.Dispose();
      }

      if (oldDirectStream != null)
      {
        oldDirectStream.Dispose();
      }

      // Step 7: start background pyramid build.
      store.StartBuildAsync(backgroundDecoderFactory, sourceIdentifier);

      this.RaiseStateChanged();

      return new TiledImageLoadResult(
        TiledImageLoadMode.Tiled,
        meta.ImageSize,
        meta.DpiX,
        meta.DpiY,
        preview.Size,
        layout.LevelCount,
        usedWicFallback,
        meta.UsedColorManagement,
        store.IsInMemory,
        sourceIdentifier);
    }

    private void CommitDirectSession(Image newImage, Stream newStream, TiledImageMetadata meta, TiledImageLoadOptions options)
    {
      TilePyramidStore oldStore;
      Bitmap oldPreview;
      Image oldDirectImage;
      Stream oldDirectStream;

      lock (_queueLock)
      {
        _generation++;
        _pendingTiles.Clear();
        _inFlightTiles.Clear();
        _failedTiles.Clear();
        _progressDispatchPending = false;
        _pendingHandleCreatedNotification = false;
        _hasPendingDirtyRows = false;
        _pendingError = null;
        _pendingIsCompleted = false;
        _pendingProgress = 0.0;
        _buildProgress = 1.0;
        _isBuildCompleted = true;
        _buildError = null;
      }

      _hasEligibleSet = false;
      _eligibleSet = null;

      oldStore = _store;
      oldPreview = _previewBitmap;
      oldDirectImage = _directImage;
      oldDirectStream = _directStream;

      _cache.Clear();

      _mode = TiledImageLoadMode.Direct;
      _layout = null;
      _store = null;
      _previewBitmap = null;
      _directImage = newImage;
      _directStream = newStream;
      _metadata = meta;
      _lastRenderedLevel = -1;
      _activeOptions = options;

      _isUpdatingHost = true;
      _innerImageBox.BeginUpdate();
      try
      {
        if (_rulerDpiWasAutoSet)
        {
          _imageBox.RulerDpiX = 0F;
          _imageBox.RulerDpiY = 0F;
          _rulerDpiWasAutoSet = false;
        }

        if (_innerImageBox.VirtualMode)
        {
          _innerImageBox.VirtualMode = false;
        }

        _innerImageBox.Image = newImage;
      }
      finally
      {
        _innerImageBox.EndUpdate();
        _isUpdatingHost = false;
      }

      if (oldStore != null)
      {
        oldStore.Dispose();
      }

      if (oldPreview != null)
      {
        oldPreview.Dispose();
      }

      if (oldDirectImage != null)
      {
        oldDirectImage.Dispose();
      }

      if (oldDirectStream != null)
      {
        oldDirectStream.Dispose();
      }

      this.RaiseStateChanged();
    }

    private void CommitClearSession()
    {
      this.ReleaseSessionCore(false);
      this.RaiseStateChanged();
    }

    private void ReleaseSessionCore(bool disposing)
    {
      TilePyramidStore oldStore;
      Bitmap oldPreview;
      Image oldDirectImage;
      Stream oldDirectStream;

      lock (_queueLock)
      {
        _generation++;
        _pendingTiles.Clear();
        _inFlightTiles.Clear();
        _failedTiles.Clear();
        _progressDispatchPending = false;
        _pendingHandleCreatedNotification = false;
        _hasPendingDirtyRows = false;
        _pendingError = null;
        _pendingIsCompleted = false;
        _pendingProgress = 0.0;
        _buildProgress = 0.0;
        _isBuildCompleted = false;
        _buildError = null;
      }

      _hasEligibleSet = false;
      _eligibleSet = null;

      oldStore = _store;
      oldPreview = _previewBitmap;
      oldDirectImage = _directImage;
      oldDirectStream = _directStream;

      _cache.Clear();

      _mode = TiledImageLoadMode.None;
      _layout = null;
      _store = null;
      _previewBitmap = null;
      _directImage = null;
      _directStream = null;
      _metadata = null;
      _lastRenderedLevel = -1;

      if (!disposing && !_imageBox.IsDisposed && !_innerImageBox.IsDisposed)
      {
        _isUpdatingHost = true;
        _innerImageBox.BeginUpdate();
        try
        {
          if (_rulerDpiWasAutoSet)
          {
            _imageBox.RulerDpiX = 0F;
            _imageBox.RulerDpiY = 0F;
            _rulerDpiWasAutoSet = false;
          }

          if (_innerImageBox.VirtualMode)
          {
            _innerImageBox.VirtualMode = false;
          }

          _innerImageBox.Image = null;
        }
        finally
        {
          _innerImageBox.EndUpdate();
          _isUpdatingHost = false;
        }
      }
      else if (disposing && !_innerImageBox.IsDisposed && oldDirectImage != null && object.ReferenceEquals(_innerImageBox.Image, oldDirectImage))
      {
        _innerImageBox.Image = null;
      }

      if (oldStore != null)
      {
        oldStore.Dispose();
      }

      if (oldPreview != null)
      {
        oldPreview.Dispose();
      }

      if (oldDirectImage != null)
      {
        oldDirectImage.Dispose();
      }

      if (oldDirectStream != null)
      {
        oldDirectStream.Dispose();
      }
    }

    private void InnerImageBox_VirtualModeChanged(object sender, EventArgs e)
    {
      if (!_isUpdatingHost && !_disposed && this.IsTiledMode && !_innerImageBox.VirtualMode)
      {
        this.Clear();
      }
    }

    private void InnerImageBox_VirtualDraw(object sender, PaintEventArgs e)
    {
      if (_disposed || _mode != TiledImageLoadMode.Tiled || _layout == null || _store == null)
      {
        return;
      }

      Rectangle viewport = _innerImageBox.GetImageViewPort();
      Rectangle paintRect = Rectangle.Intersect(viewport, e.ClipRectangle);
      if (paintRect.Width <= 0 || paintRect.Height <= 0)
      {
        return;
      }

      RulerAxisMapping axisX;
      RulerAxisMapping axisY;
      _imageBox.GetCurrentAxisMappings(out axisX, out axisY);

      if (!axisX.IsValid || !axisY.IsValid
        || !RulerCalculator.IsFinite(axisX.ScreenPixelsPerImagePixel)
        || !RulerCalculator.IsFinite(axisY.ScreenPixelsPerImagePixel)
        || axisX.ScreenPixelsPerImagePixel <= 0.0
        || axisY.ScreenPixelsPerImagePixel <= 0.0)
      {
        return;
      }

      int imageWidth = _layout.ImageWidth;
      int imageHeight = _layout.ImageHeight;

      RectangleF paintLogicalRegion = ComputeLogicalRegion(axisX, axisY, paintRect, imageWidth, imageHeight);
      if (paintLogicalRegion.Width <= 0F || paintLogicalRegion.Height <= 0F)
      {
        return;
      }

      RectangleF viewportLogicalRegion = ComputeLogicalRegion(axisX, axisY, viewport, imageWidth, imageHeight);
      double scaleX = axisX.ScreenPixelsPerImagePixel;
      double scaleY = axisY.ScreenPixelsPerImagePixel;
      double screenScaleMax = Math.Max(scaleX, scaleY);
      double screenScaleMin = Math.Min(scaleX, scaleY);
      int targetLevel = _layout.SelectLevel(screenScaleMax);
      TileLevelInfo targetInfo = _layout.GetLevel(targetLevel);
      double centerX = viewportLogicalRegion.Left + (viewportLogicalRegion.Width * 0.5);
      double centerY = viewportLogicalRegion.Top + (viewportLogicalRegion.Height * 0.5);

      this.UpdateEligibleSet(targetLevel, viewportLogicalRegion, centerX, centerY);

      int txMin;
      int txMax;
      int tyMin;
      int tyMax;
      _layout.GetVisibleTileRange(targetLevel, paintLogicalRegion, out txMin, out txMax, out tyMin, out tyMax);

      double tileSpan = (double)_layout.TileSize * targetInfo.Scale;
      double previewScaleX = _previewBitmap != null ? (double)_previewBitmap.Width / imageWidth : 0.0;
      double previewScaleY = _previewBitmap != null ? (double)_previewBitmap.Height / imageHeight : 0.0;
      bool anyTargetTileHit = false;
      List<TileDistanceEntry> missingTiles = null;

      Graphics g = e.Graphics;
      InterpolationMode oldInterpolation = g.InterpolationMode;
      PixelOffsetMode oldPixelOffset = g.PixelOffsetMode;

      try
      {
        g.PixelOffsetMode = PixelOffsetMode.Half;

        for (int ty = tyMin; ty <= tyMax; ty++)
        {
          double ly0 = (double)ty * tileSpan;
          double ly1 = Math.Min(imageHeight, ly0 + tileSpan);

          for (int tx = txMin; tx <= txMax; tx++)
          {
            double lx0 = (double)tx * tileSpan;
            double lx1 = Math.Min(imageWidth, lx0 + tileSpan);

            Rectangle dstRect;
            RectangleF targetSrcRect;
            if (!_layout.TryGetTileDrawRect(
              targetLevel,
              tx,
              ty,
              axisX.OriginInClient,
              scaleX,
              axisY.OriginInClient,
              scaleY,
              paintRect,
              out dstRect,
              out targetSrcRect))
            {
              continue;
            }

            TileKey key = new TileKey(targetLevel, tx, ty);
            bool isEligible = this.IsInCurrentEligibleSet(key);

            Bitmap tileBitmap;
            if (_cache.TryGet(key, isEligible, out tileBitmap))
            {
              anyTargetTileHit = true;
              int actualW = Math.Min(tileBitmap.Width, Math.Min(_layout.TileSize, targetInfo.Width - (tx * _layout.TileSize)));
              int actualH = Math.Min(tileBitmap.Height, Math.Min(_layout.TileSize, targetInfo.Height - (ty * _layout.TileSize)));
              RectangleF clampedSrc;
              if (TryClampSourceRect(targetSrcRect, actualW, actualH, out clampedSrc))
              {
                g.InterpolationMode = screenScaleMin >= 1.0 ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
                g.DrawImage(tileBitmap, dstRect, clampedSrc.X, clampedSrc.Y, clampedSrc.Width, clampedSrc.Height, GraphicsUnit.Pixel, _tileImageAttributes);
              }

              continue;
            }

            if (isEligible && _store.IsTileReady(targetLevel, tx, ty))
            {
              if (missingTiles == null)
              {
                missingTiles = new List<TileDistanceEntry>();
              }

              double tileCenterX = (lx0 + lx1) * 0.5;
              double tileCenterY = (ly0 + ly1) * 0.5;
              double dx = tileCenterX - centerX;
              double dy = tileCenterY - centerY;
              missingTiles.Add(new TileDistanceEntry(key, (dx * dx) + (dy * dy)));
            }

            // Fallback 1: nearest cached ancestor tile (do not promote to MRU).
            bool drewAncestor = false;
            double clx0 = ClampDouble((dstRect.Left - axisX.OriginInClient) / scaleX, lx0, lx1);
            double clx1 = ClampDouble((dstRect.Right - axisX.OriginInClient) / scaleX, lx0, lx1);
            double cly0 = ClampDouble((dstRect.Top - axisY.OriginInClient) / scaleY, ly0, ly1);
            double cly1 = ClampDouble((dstRect.Bottom - axisY.OriginInClient) / scaleY, ly0, ly1);

            for (int parentLevel = targetLevel + 1; parentLevel < _layout.LevelCount; parentLevel++)
            {
              int shift = parentLevel - targetLevel;
              int ptx = tx >> shift;
              int pty = ty >> shift;
              TileKey parentKey = new TileKey(parentLevel, ptx, pty);
              Bitmap parentBitmap;
              if (_cache.TryGet(parentKey, false, out parentBitmap))
              {
                TileLevelInfo parentInfo = _layout.GetLevel(parentLevel);
                double parentSpan = (double)_layout.TileSize * parentInfo.Scale;
                double plx0 = (double)ptx * parentSpan;
                double ply0 = (double)pty * parentSpan;
                int pActualW = Math.Min(parentBitmap.Width, Math.Min(_layout.TileSize, parentInfo.Width - (ptx * _layout.TileSize)));
                int pActualH = Math.Min(parentBitmap.Height, Math.Min(_layout.TileSize, parentInfo.Height - (pty * _layout.TileSize)));

                RectangleF rawParentSrc = new RectangleF(
                  (float)((clx0 - plx0) / parentInfo.Scale),
                  (float)((cly0 - ply0) / parentInfo.Scale),
                  (float)((clx1 - clx0) / parentInfo.Scale),
                  (float)((cly1 - cly0) / parentInfo.Scale));

                RectangleF clampedParentSrc;
                if (TryClampSourceRect(rawParentSrc, pActualW, pActualH, out clampedParentSrc))
                {
                  g.InterpolationMode = InterpolationMode.Bilinear;
                  g.DrawImage(parentBitmap, dstRect, clampedParentSrc.X, clampedParentSrc.Y, clampedParentSrc.Width, clampedParentSrc.Height, GraphicsUnit.Pixel, _tileImageAttributes);
                  drewAncestor = true;
                }

                break;
              }
            }

            if (drewAncestor)
            {
              continue;
            }

            // Fallback 2: preview bitmap slice.
            if (_previewBitmap != null)
            {
              RectangleF rawPreviewSrc = new RectangleF(
                (float)(clx0 * previewScaleX),
                (float)(cly0 * previewScaleY),
                (float)((clx1 - clx0) * previewScaleX),
                (float)((cly1 - cly0) * previewScaleY));

              RectangleF clampedPreviewSrc;
              if (TryClampSourceRect(rawPreviewSrc, _previewBitmap.Width, _previewBitmap.Height, out clampedPreviewSrc))
              {
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.DrawImage(_previewBitmap, dstRect, clampedPreviewSrc.X, clampedPreviewSrc.Y, clampedPreviewSrc.Width, clampedPreviewSrc.Height, GraphicsUnit.Pixel, _tileImageAttributes);
              }
            }
          }
        }
      }
      finally
      {
        g.PixelOffsetMode = oldPixelOffset;
        g.InterpolationMode = oldInterpolation;
      }

      _lastRenderedLevel = anyTargetTileHit ? targetLevel : -1;

      this.EnqueueMissingTiles(paintRect == viewport, missingTiles, targetLevel, targetInfo, centerX, centerY);
    }

    private void UpdateEligibleSet(int targetLevel, RectangleF viewportLogicalRegion, double centerX, double centerY)
    {
      int capacity = Math.Max(1, (int)(_activeOptions.MaxCacheBytes / _layout.TileByteSize));
      int vtxMin;
      int vtxMax;
      int vtyMin;
      int vtyMax;
      _layout.GetVisibleTileRange(targetLevel, viewportLogicalRegion, out vtxMin, out vtxMax, out vtyMin, out vtyMax);

      long roundCenterX = (long)Math.Round(centerX);
      long roundCenterY = (long)Math.Round(centerY);

      if (_hasEligibleSet
        && _eligibleGen == _generation
        && _eligibleLevel == targetLevel
        && _eligibleVtxMin == vtxMin
        && _eligibleVtxMax == vtxMax
        && _eligibleVtyMin == vtyMin
        && _eligibleVtyMax == vtyMax
        && _eligibleCenterX == roundCenterX
        && _eligibleCenterY == roundCenterY
        && _eligibleCapacity == capacity)
      {
        return;
      }

      _hasEligibleSet = true;
      _eligibleGen = _generation;
      _eligibleLevel = targetLevel;
      _eligibleVtxMin = vtxMin;
      _eligibleVtxMax = vtxMax;
      _eligibleVtyMin = vtyMin;
      _eligibleVtyMax = vtyMax;
      _eligibleCenterX = roundCenterX;
      _eligibleCenterY = roundCenterY;
      _eligibleCapacity = capacity;

      long visibleCount = ((long)(vtxMax - vtxMin + 1)) * ((long)(vtyMax - vtyMin + 1));
      if (visibleCount <= capacity)
      {
        _eligibleAllInViewport = true;
        _eligibleSet = null;
        for (int ty = vtyMin; ty <= vtyMax; ty++)
        {
          for (int tx = vtxMin; tx <= vtxMax; tx++)
          {
            _cache.TouchIfPresent(new TileKey(targetLevel, tx, ty));
          }
        }
      }
      else
      {
        _eligibleAllInViewport = false;
        TileLevelInfo info = _layout.GetLevel(targetLevel);
        double tileSpan = (double)_layout.TileSize * info.Scale;
        List<TileDistanceEntry> candidates = new List<TileDistanceEntry>();
        for (int ty = vtyMin; ty <= vtyMax; ty++)
        {
          double ly0 = (double)ty * tileSpan;
          double ly1 = Math.Min(_layout.ImageHeight, ly0 + tileSpan);
          double cy = (ly0 + ly1) * 0.5;
          double dy = cy - centerY;
          for (int tx = vtxMin; tx <= vtxMax; tx++)
          {
            double lx0 = (double)tx * tileSpan;
            double lx1 = Math.Min(_layout.ImageWidth, lx0 + tileSpan);
            double cx = (lx0 + lx1) * 0.5;
            double dx = cx - centerX;
            candidates.Add(new TileDistanceEntry(new TileKey(targetLevel, tx, ty), (dx * dx) + (dy * dy)));
          }
        }

        candidates.Sort(CompareTileDistance);
        Dictionary<TileKey, byte> set = new Dictionary<TileKey, byte>(capacity);
        int limit = Math.Min(capacity, candidates.Count);
        for (int i = 0; i < limit; i++)
        {
          TileKey k = candidates[i].Key;
          set[k] = 1;
          _cache.TouchIfPresent(k);
        }

        _eligibleSet = set;
      }
    }

    private bool IsInCurrentEligibleSet(TileKey key)
    {
      if (!_hasEligibleSet || _eligibleGen != _generation || key.Level != _eligibleLevel)
      {
        return false;
      }

      if (_eligibleAllInViewport)
      {
        return key.TileX >= _eligibleVtxMin && key.TileX <= _eligibleVtxMax
          && key.TileY >= _eligibleVtyMin && key.TileY <= _eligibleVtyMax;
      }

      return _eligibleSet != null && _eligibleSet.ContainsKey(key);
    }

    private void EnqueueMissingTiles(
      bool isFullViewportPaint,
      List<TileDistanceEntry> missingTiles,
      int targetLevel,
      TileLevelInfo targetInfo,
      double centerX,
      double centerY)
    {
      lock (_queueLock)
      {
        if (isFullViewportPaint)
        {
          _pendingTiles.Clear();
          if (missingTiles == null || missingTiles.Count == 0)
          {
            return;
          }

          missingTiles.Sort(CompareTileDistance);
          for (int i = 0; i < missingTiles.Count; i++)
          {
            TileKey key = missingTiles[i].Key;
            if (_inFlightTiles.ContainsKey(key) || this.IsFailedInCurrentGen(key))
            {
              continue;
            }

            _pendingTiles.Add(key);
          }

          if (_pendingTiles.Count > 0)
          {
            Monitor.Pulse(_queueLock);
          }
        }
        else
        {
          // Partial repaint: prune out-of-eligible items, then merge new missing tiles.
          for (int i = _pendingTiles.Count - 1; i >= 0; i--)
          {
            if (!this.IsInCurrentEligibleSet(_pendingTiles[i]))
            {
              _pendingTiles.RemoveAt(i);
            }
          }

          bool added = false;
          if (missingTiles != null && missingTiles.Count > 0)
          {
            for (int i = 0; i < missingTiles.Count; i++)
            {
              TileKey key = missingTiles[i].Key;
              if (_inFlightTiles.ContainsKey(key) || this.IsFailedInCurrentGen(key) || _pendingTiles.Contains(key))
              {
                continue;
              }

              _pendingTiles.Add(key);
              added = true;
            }
          }

          if (added)
          {
            double tileSpan = (double)_layout.TileSize * targetInfo.Scale;
            int imageWidth = _layout.ImageWidth;
            int imageHeight = _layout.ImageHeight;
            _pendingTiles.Sort(delegate(TileKey a, TileKey b)
            {
              double adx = (Math.Min(imageWidth, ((double)a.TileX + 1.0) * tileSpan) + ((double)a.TileX * tileSpan)) * 0.5 - centerX;
              double ady = (Math.Min(imageHeight, ((double)a.TileY + 1.0) * tileSpan) + ((double)a.TileY * tileSpan)) * 0.5 - centerY;
              double bdx = (Math.Min(imageWidth, ((double)b.TileX + 1.0) * tileSpan) + ((double)b.TileX * tileSpan)) * 0.5 - centerX;
              double bdy = (Math.Min(imageHeight, ((double)b.TileY + 1.0) * tileSpan) + ((double)b.TileY * tileSpan)) * 0.5 - centerY;
              int cmp = ((adx * adx) + (ady * ady)).CompareTo((bdx * bdx) + (bdy * bdy));
              if (cmp != 0)
              {
                return cmp;
              }

              cmp = a.TileY.CompareTo(b.TileY);
              return cmp != 0 ? cmp : a.TileX.CompareTo(b.TileX);
            });

            Monitor.Pulse(_queueLock);
          }
        }
      }
    }

    private bool IsFailedInCurrentGen(TileKey key)
    {
      int failedGen;
      return _failedTiles.TryGetValue(key, out failedGen) && failedGen == _generation;
    }

    private void TileReaderWorkerLoop()
    {
      byte[] scratchBuffer = new byte[1024 * 1024];

      while (true)
      {
        TileKey key;
        int gen;
        TilePyramidStore store;
        TilePyramidLayout layout;

        lock (_queueLock)
        {
          while (_pendingTiles.Count == 0 && !_workerStop)
          {
            Monitor.Wait(_queueLock);
          }

          if (_workerStop)
          {
            return;
          }

          key = _pendingTiles[0];
          _pendingTiles.RemoveAt(0);
          gen = _generation;
          store = _store;
          layout = _layout;
          _inFlightTiles[key] = gen;
        }

        Bitmap bitmap = null;
        bool readFailed = false;
        long byteSize = layout != null ? layout.TileByteSize : 0L;
        RectangleF logicalBounds = RectangleF.Empty;

        try
        {
          if (store == null || layout == null)
          {
            readFailed = false;
          }
          else
          {
            if (scratchBuffer.Length < layout.TileByteSize)
            {
              scratchBuffer = new byte[(int)layout.TileByteSize];
            }

            logicalBounds = layout.GetTileLogicalBounds(key.Level, key.TileX, key.TileY);
            bitmap = store.ReadTile(key, scratchBuffer);
          }
        }
        catch
        {
          readFailed = true;
          if (bitmap != null)
          {
            bitmap.Dispose();
            bitmap = null;
          }
        }

        bool posted = false;
        if (bitmap != null && !_imageBox.IsDisposed && _imageBox.IsHandleCreated)
        {
          Bitmap localBitmap = bitmap;
          int localGen = gen;
          TileKey localKey = key;
          long localByteSize = byteSize;
          RectangleF localBounds = logicalBounds;

          try
          {
            _imageBox.BeginInvoke(new MethodInvoker(delegate
            {
              lock (_queueLock)
              {
                int inFlightGen;
                if (_inFlightTiles.TryGetValue(localKey, out inFlightGen) && inFlightGen == localGen)
                {
                  _inFlightTiles.Remove(localKey);
                }
              }

              if (_disposed || localGen != _generation || !this.IsInCurrentEligibleSet(localKey))
              {
                localBitmap.Dispose();
                return;
              }

              _cache.Put(localKey, localBitmap, localByteSize);
              _imageBox.InvalidateImageRect(localBounds);
            }));
            posted = true;
          }
          catch (ObjectDisposedException)
          {
          }
          catch (InvalidOperationException)
          {
          }
        }

        if (!posted)
        {
          if (bitmap != null)
          {
            bitmap.Dispose();
          }

          lock (_queueLock)
          {
            int inFlightGen;
            if (_inFlightTiles.TryGetValue(key, out inFlightGen) && inFlightGen == gen)
            {
              _inFlightTiles.Remove(key);
            }

            if (readFailed && gen == _generation)
            {
              _failedTiles[key] = gen;
            }
          }
        }
      }
    }

    private void OnStoreBandReady(int gen, BandReadyEventArgs e)
    {
      bool shouldDispatch = false;
      lock (_queueLock)
      {
        if (_disposed || gen != _generation)
        {
          return;
        }

        if (e.BandLogicalHeight > 0F)
        {
          float top = e.BandLogicalY;
          float bottom = e.BandLogicalY + e.BandLogicalHeight;
          if (!_hasPendingDirtyRows)
          {
            _pendingDirtyTop = top;
            _pendingDirtyBottom = bottom;
            _hasPendingDirtyRows = true;
          }
          else
          {
            if (top < _pendingDirtyTop)
            {
              _pendingDirtyTop = top;
            }

            if (bottom > _pendingDirtyBottom)
            {
              _pendingDirtyBottom = bottom;
            }
          }
        }

        _pendingProgress = e.Progress;
        if (e.IsCompleted)
        {
          _pendingIsCompleted = true;
        }

        if (e.Error != null)
        {
          _pendingError = e.Error;
        }

        if (!_progressDispatchPending)
        {
          if (_imageBox.IsDisposed)
          {
            return;
          }

          if (!_imageBox.IsHandleCreated)
          {
            // 控件句柄尚未创建时，先同步更新状态字段并标记待补发，待句柄创建后再于 UI 线程补发事件与重绘。
            this.ApplyPendingBuildStateLocked(_pendingProgress, _pendingIsCompleted, _pendingError);
            _pendingHandleCreatedNotification = true;
            return;
          }

          _progressDispatchPending = true;
          _progressDispatchGeneration = gen;
          _pendingHandleCreatedNotification = false;
          shouldDispatch = true;
        }
      }

      if (!shouldDispatch)
      {
        return;
      }

      try
      {
        _imageBox.BeginInvoke(new MethodInvoker(delegate
        {
          this.CommitAndRaisePendingProgressOnUiThread(gen, false);
        }));
      }
      catch (ObjectDisposedException)
      {
        lock (_queueLock)
        {
          if (_progressDispatchGeneration == gen)
          {
            _progressDispatchPending = false;
          }
        }
      }
      catch (InvalidOperationException)
      {
        lock (_queueLock)
        {
          if (_progressDispatchGeneration == gen)
          {
            _progressDispatchPending = false;
          }

          // 若句柄在检查后、BeginInvoke 调用前被销毁或尚未就绪，则回退为同步状态并等待下次句柄创建补发。
          if (!_disposed && gen == _generation && !_imageBox.IsDisposed && !_imageBox.IsHandleCreated)
          {
            this.ApplyPendingBuildStateLocked(_pendingProgress, _pendingIsCompleted, _pendingError);
            _pendingHandleCreatedNotification = true;
          }
        }
      }
    }

    /// <summary>
    /// 控件句柄创建完成后，补发在无句柄期间挂起的金字塔构建状态事件与脏区重绘。
    /// </summary>
    /// <param name="sender">事件源。</param>
    /// <param name="e">事件参数。</param>
    private void ImageBox_HandleCreated(object sender, EventArgs e)
    {
      if (_disposed || _imageBox.IsDisposed)
      {
        return;
      }

      int currentGen;
      lock (_queueLock)
      {
        if (!_pendingHandleCreatedNotification)
        {
          return;
        }

        currentGen = _generation;
      }

      this.CommitAndRaisePendingProgressOnUiThread(currentGen, true);
    }

    /// <summary>
    /// 在 UI 线程提交挂起的构建进度与状态，并触发进度/状态事件及脏区重绘。
    /// </summary>
    /// <param name="expectedGen">期望的会话代次编号。</param>
    /// <param name="fromHandleCreated">是否由句柄创建补发流程触发。</param>
    private void CommitAndRaisePendingProgressOnUiThread(int expectedGen, bool fromHandleCreated)
    {
      bool hasDirty = false;
      float dirtyTop = 0F;
      float dirtyBottom = 0F;
      double progress = 0.0;
      bool isCompleted = false;
      Exception error = null;
      int imageWidth = 0;

      lock (_queueLock)
      {
        if (_disposed || expectedGen != _generation)
        {
          return;
        }

        if (fromHandleCreated && !_pendingHandleCreatedNotification)
        {
          return;
        }

        hasDirty = _hasPendingDirtyRows;
        dirtyTop = _pendingDirtyTop;
        dirtyBottom = _pendingDirtyBottom;
        _hasPendingDirtyRows = false;
        progress = _pendingProgress;
        isCompleted = _pendingIsCompleted;
        error = _pendingError;
        _pendingHandleCreatedNotification = false;

        if (!fromHandleCreated)
        {
          _progressDispatchPending = false;
        }

        this.ApplyPendingBuildStateLocked(progress, isCompleted, error);
      }

      if (_disposed || expectedGen != _generation)
      {
        return;
      }

      if (_layout != null)
      {
        imageWidth = _layout.ImageWidth;
      }

      this.RaiseBuildProgressChanged(progress, isCompleted, error);
      if (isCompleted || error != null)
      {
        this.RaiseStateChanged();
      }

      if (!_disposed && expectedGen == _generation && hasDirty && imageWidth > 0 && dirtyBottom > dirtyTop && !_imageBox.IsDisposed && _imageBox.IsHandleCreated)
      {
        _imageBox.InvalidateImageRect(new RectangleF(0F, dirtyTop, imageWidth, dirtyBottom - dirtyTop));
      }
    }

    /// <summary>
    /// 在持有 <see cref="_queueLock" /> 的前提下，将最新构建进度、完成标记与异常同步至公开状态字段。
    /// </summary>
    /// <param name="progress">当前构建进度。</param>
    /// <param name="isCompleted">是否已完成构建。</param>
    /// <param name="error">构建过程中的异常对象。</param>
    private void ApplyPendingBuildStateLocked(double progress, bool isCompleted, Exception error)
    {
      _buildProgress = progress;
      if (isCompleted)
      {
        _isBuildCompleted = true;
      }

      if (error != null)
      {
        _buildError = error;
      }
    }

    private void RaiseBuildProgressChanged(double progress, bool isCompleted, Exception error)
    {
      EventHandler<TiledImageProgressEventArgs> handler = this.BuildProgressChanged;
      if (handler != null)
      {
        handler(this, new TiledImageProgressEventArgs(progress, isCompleted, error));
      }
    }

    private void RaiseStateChanged()
    {
      EventHandler handler = this.StateChanged;
      if (handler != null)
      {
        handler(this, EventArgs.Empty);
      }
    }

    private void ThrowIfDisposed()
    {
      if (_disposed)
      {
        throw new ObjectDisposedException("TiledImageController");
      }
    }

    private static RectangleF ComputeLogicalRegion(
      RulerAxisMapping axisX,
      RulerAxisMapping axisY,
      Rectangle clientRect,
      int imageWidth,
      int imageHeight)
    {
      double x0 = ClampDouble(RulerCalculator.InnerClientToImage(axisX, clientRect.Left), 0.0, imageWidth);
      double x1 = ClampDouble(RulerCalculator.InnerClientToImage(axisX, clientRect.Right), 0.0, imageWidth);
      double y0 = ClampDouble(RulerCalculator.InnerClientToImage(axisY, clientRect.Top), 0.0, imageHeight);
      double y1 = ClampDouble(RulerCalculator.InnerClientToImage(axisY, clientRect.Bottom), 0.0, imageHeight);

      if (!RulerCalculator.IsFinite(x0) || !RulerCalculator.IsFinite(x1)
        || !RulerCalculator.IsFinite(y0) || !RulerCalculator.IsFinite(y1)
        || x1 <= x0 || y1 <= y0)
      {
        return RectangleF.Empty;
      }

      return RectangleF.FromLTRB((float)x0, (float)y0, (float)x1, (float)y1);
    }

    private static bool TryClampSourceRect(RectangleF raw, int maxW, int maxH, out RectangleF clamped)
    {
      clamped = RectangleF.Empty;
      if (maxW <= 0 || maxH <= 0)
      {
        return false;
      }

      float srcX = (float)ClampDouble(raw.X, 0.0, maxW);
      float srcY = (float)ClampDouble(raw.Y, 0.0, maxH);
      float srcW = Math.Min(raw.Width, maxW - srcX);
      float srcH = Math.Min(raw.Height, maxH - srcY);

      if (float.IsNaN(srcX) || float.IsInfinity(srcX)
        || float.IsNaN(srcY) || float.IsInfinity(srcY)
        || float.IsNaN(srcW) || float.IsInfinity(srcW)
        || float.IsNaN(srcH) || float.IsInfinity(srcH)
        || srcW <= MinSrcExtent || srcH <= MinSrcExtent)
      {
        return false;
      }

      clamped = new RectangleF(srcX, srcY, srcW, srcH);
      return true;
    }

    private static int CompareTileDistance(TileDistanceEntry a, TileDistanceEntry b)
    {
      int cmp = a.DistanceSquared.CompareTo(b.DistanceSquared);
      if (cmp != 0)
      {
        return cmp;
      }

      cmp = a.Key.TileY.CompareTo(b.Key.TileY);
      return cmp != 0 ? cmp : a.Key.TileX.CompareTo(b.Key.TileX);
    }

    private static double ClampDouble(double value, double min, double max)
    {
      if (value < min)
      {
        return min;
      }

      if (value > max)
      {
        return max;
      }

      return value;
    }

    private struct TileDistanceEntry
    {
      public readonly TileKey Key;

      public readonly double DistanceSquared;

      public TileDistanceEntry(TileKey key, double distanceSquared)
      {
        this.Key = key;
        this.DistanceSquared = distanceSquared;
      }
    }
  }
}
