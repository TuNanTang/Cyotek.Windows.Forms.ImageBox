using System;
using System.Collections.Generic;
using System.Drawing;

namespace DotS
{
  /// <summary>
  /// Uniquely identifies a tile within a <see cref="TilePyramidLayout" />.
  /// </summary>
  public struct TileKey : IEquatable<TileKey>
  {
    private readonly int _level;

    private readonly int _tileX;

    private readonly int _tileY;

    /// <summary>
    /// Initializes a new instance of the <see cref="TileKey" /> struct.
    /// </summary>
    /// <param name="level">The zero-based pyramid level (0 is full resolution).</param>
    /// <param name="tileX">The zero-based tile column index.</param>
    /// <param name="tileY">The zero-based tile row index.</param>
    public TileKey(int level, int tileX, int tileY)
    {
      _level = level;
      _tileX = tileX;
      _tileY = tileY;
    }

    /// <summary>
    /// Gets the zero-based pyramid level (0 is full resolution).
    /// </summary>
    public int Level
    {
      get { return _level; }
    }

    /// <summary>
    /// Gets the zero-based tile column index.
    /// </summary>
    public int TileX
    {
      get { return _tileX; }
    }

    /// <summary>
    /// Gets the zero-based tile row index.
    /// </summary>
    public int TileY
    {
      get { return _tileY; }
    }

    /// <summary>
    /// Determines whether two <see cref="TileKey" /> instances are equal.
    /// </summary>
    public static bool operator ==(TileKey left, TileKey right)
    {
      return left.Equals(right);
    }

    /// <summary>
    /// Determines whether two <see cref="TileKey" /> instances are not equal.
    /// </summary>
    public static bool operator !=(TileKey left, TileKey right)
    {
      return !left.Equals(right);
    }

    /// <inheritdoc />
    public bool Equals(TileKey other)
    {
      return _level == other._level && _tileX == other._tileX && _tileY == other._tileY;
    }

    /// <inheritdoc />
    public override bool Equals(object obj)
    {
      if (!(obj is TileKey))
      {
        return false;
      }

      return this.Equals((TileKey)obj);
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
      unchecked
      {
        int hash = 17;
        hash = (hash * 31) + _level;
        hash = (hash * 31) + _tileX;
        hash = (hash * 31) + _tileY;
        return hash;
      }
    }

    /// <inheritdoc />
    public override string ToString()
    {
      return string.Format(System.Globalization.CultureInfo.InvariantCulture, "L{0}({1},{2})", _level, _tileX, _tileY);
    }
  }

  /// <summary>
  /// Describes the dimensions, tile grid, and storage offset of a single mipmap level in a <see cref="TilePyramidLayout" />.
  /// </summary>
  public sealed class TileLevelInfo
  {
    private readonly int _level;

    private readonly int _scale;

    private readonly int _width;

    private readonly int _height;

    private readonly int _tilesX;

    private readonly int _tilesY;

    private readonly long _dataOffsetBytes;

    private readonly long _levelBytes;

    internal TileLevelInfo(
      int level,
      int scale,
      int width,
      int height,
      int tilesX,
      int tilesY,
      long dataOffsetBytes,
      long levelBytes)
    {
      _level = level;
      _scale = scale;
      _width = width;
      _height = height;
      _tilesX = tilesX;
      _tilesY = tilesY;
      _dataOffsetBytes = dataOffsetBytes;
      _levelBytes = levelBytes;
    }

    /// <summary>
    /// Gets the zero-based pyramid level index.
    /// </summary>
    public int Level
    {
      get { return _level; }
    }

    /// <summary>
    /// Gets the power-of-two downsampling factor relative to level 0 (1, 2, 4, ...).
    /// </summary>
    public int Scale
    {
      get { return _scale; }
    }

    /// <summary>
    /// Gets the pixel width of this level.
    /// </summary>
    public int Width
    {
      get { return _width; }
    }

    /// <summary>
    /// Gets the pixel height of this level.
    /// </summary>
    public int Height
    {
      get { return _height; }
    }

    /// <summary>
    /// Gets the number of tile columns in this level.
    /// </summary>
    public int TilesX
    {
      get { return _tilesX; }
    }

    /// <summary>
    /// Gets the number of tile rows in this level.
    /// </summary>
    public int TilesY
    {
      get { return _tilesY; }
    }

    /// <summary>
    /// Gets the starting byte offset of this level in the fixed-offset pyramid store.
    /// </summary>
    public long DataOffsetBytes
    {
      get { return _dataOffsetBytes; }
    }

    /// <summary>
    /// Gets the total byte length reserved for this level in the fixed-offset pyramid store.
    /// </summary>
    public long LevelBytes
    {
      get { return _levelBytes; }
    }
  }

  /// <summary>
  /// Pure mathematical layout and coordinate contract for a read-only tiled mipmap image pyramid.
  /// Shared between the base image pyramid and future aligned overlay layers (such as masks).
  /// </summary>
  public sealed class TilePyramidLayout
  {
    private const float MinSrcExtent = 1e-4F;

    private static readonly double Log2 = Math.Log(2.0);

    private readonly int _imageWidth;

    private readonly int _imageHeight;

    private readonly int _tileSize;

    private readonly long _tileByteSize;

    private readonly int _maxTopLevelDimension;

    private readonly TileLevelInfo[] _levels;

    private readonly long _totalBytes;

    private readonly int _totalTileCount;

    /// <summary>
    /// Initializes a new instance of the <see cref="TilePyramidLayout" /> class.
    /// </summary>
    /// <param name="imageWidth">The full image width in pixels. Must be positive.</param>
    /// <param name="imageHeight">The full image height in pixels. Must be positive.</param>
    /// <param name="tileSize">The square tile size in pixels. Must be a positive even integer.</param>
    /// <param name="maxTopLevelDimension">The maximum edge length at which level generation stops.</param>
    /// <exception cref="ArgumentOutOfRangeException">Any parameter is outside its valid range.</exception>
    /// <exception cref="OverflowException">The computed pyramid byte size exceeds <see cref="long.MaxValue" />.</exception>
    public TilePyramidLayout(int imageWidth, int imageHeight, int tileSize, int maxTopLevelDimension)
    {
      if (imageWidth <= 0)
      {
        throw new ArgumentOutOfRangeException("imageWidth", imageWidth, "imageWidth must be positive.");
      }

      if (imageHeight <= 0)
      {
        throw new ArgumentOutOfRangeException("imageHeight", imageHeight, "imageHeight must be positive.");
      }

      if (tileSize <= 0 || (tileSize & 1) != 0)
      {
        throw new ArgumentOutOfRangeException("tileSize", tileSize, "tileSize must be a positive even integer.");
      }

      if (maxTopLevelDimension <= 0)
      {
        throw new ArgumentOutOfRangeException("maxTopLevelDimension", maxTopLevelDimension, "maxTopLevelDimension must be positive.");
      }

      _imageWidth = imageWidth;
      _imageHeight = imageHeight;
      _tileSize = tileSize;
      _maxTopLevelDimension = maxTopLevelDimension;
      _tileByteSize = checked((long)tileSize * (long)tileSize * 4L);

      List<TileLevelInfo> levels = new List<TileLevelInfo>();
      int level = 0;
      int w = imageWidth;
      int h = imageHeight;
      int scale = 1;
      long offset = 0L;
      int totalTiles = 0;

      while (true)
      {
        int tilesX = (int)(((long)w + tileSize - 1L) / tileSize);
        int tilesY = (int)(((long)h + tileSize - 1L) / tileSize);
        long levelTiles = checked((long)tilesX * (long)tilesY);
        long levelBytes = checked(levelTiles * _tileByteSize);
        totalTiles = checked(totalTiles + (int)levelTiles);

        levels.Add(new TileLevelInfo(level, scale, w, h, tilesX, tilesY, offset, levelBytes));
        offset = checked(offset + levelBytes);

        if (Math.Max(w, h) <= maxTopLevelDimension || Math.Max(w, h) <= tileSize || (w == 1 && h == 1))
        {
          break;
        }

        w = (w + 1) / 2;
        h = (h + 1) / 2;
        scale = checked(scale * 2);
        level++;
      }

      _levels = levels.ToArray();
      _totalBytes = offset;
      _totalTileCount = totalTiles;
    }

    /// <summary>
    /// Gets the full image size in pixels.
    /// </summary>
    public Size ImageSize
    {
      get { return new Size(_imageWidth, _imageHeight); }
    }

    /// <summary>
    /// Gets the full image width in pixels.
    /// </summary>
    public int ImageWidth
    {
      get { return _imageWidth; }
    }

    /// <summary>
    /// Gets the full image height in pixels.
    /// </summary>
    public int ImageHeight
    {
      get { return _imageHeight; }
    }

    /// <summary>
    /// Gets the square tile size in pixels.
    /// </summary>
    public int TileSize
    {
      get { return _tileSize; }
    }

    /// <summary>
    /// Gets the fixed storage byte size allocated for one full PBGRA32 tile.
    /// </summary>
    public long TileByteSize
    {
      get { return _tileByteSize; }
    }

    /// <summary>
    /// Gets the configured maximum top-level edge length.
    /// </summary>
    public int MaxTopLevelDimension
    {
      get { return _maxTopLevelDimension; }
    }

    /// <summary>
    /// Gets the number of pyramid levels.
    /// </summary>
    public int LevelCount
    {
      get { return _levels.Length; }
    }

    /// <summary>
    /// Gets the total byte size reserved for all levels in the fixed-offset pyramid store.
    /// </summary>
    public long TotalBytes
    {
      get { return _totalBytes; }
    }

    /// <summary>
    /// Gets the total number of tiles across all levels.
    /// </summary>
    public int TotalTileCount
    {
      get { return _totalTileCount; }
    }

    /// <summary>
    /// Gets metadata for the specified pyramid level.
    /// </summary>
    /// <param name="level">The zero-based level index.</param>
    /// <returns>The <see cref="TileLevelInfo" /> for the requested level.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level" /> is out of range.</exception>
    public TileLevelInfo GetLevel(int level)
    {
      if (level < 0 || level >= _levels.Length)
      {
        throw new ArgumentOutOfRangeException("level", level, "Level index is out of range.");
      }

      return _levels[level];
    }

    /// <summary>
    /// Computes the fixed byte offset of a tile in the pyramid store.
    /// </summary>
    /// <param name="level">The zero-based level index.</param>
    /// <param name="tx">The zero-based tile column index.</param>
    /// <param name="ty">The zero-based tile row index.</param>
    /// <returns>The byte offset from the start of the pyramid store.</returns>
    public long GetTileOffset(int level, int tx, int ty)
    {
      TileLevelInfo info = this.GetLevel(level);
      this.ValidateTileIndex(info, tx, ty);
      return info.DataOffsetBytes + ((((long)ty * info.TilesX) + tx) * _tileByteSize);
    }

    /// <summary>
    /// Gets the valid (unpadded) pixel dimensions of a tile.
    /// </summary>
    /// <param name="level">The zero-based level index.</param>
    /// <param name="tx">The zero-based tile column index.</param>
    /// <param name="ty">The zero-based tile row index.</param>
    /// <returns>The valid pixel width and height of the tile.</returns>
    public Size GetTilePixelSize(int level, int tx, int ty)
    {
      TileLevelInfo info = this.GetLevel(level);
      this.ValidateTileIndex(info, tx, ty);
      int actualW = Math.Min(_tileSize, info.Width - (tx * _tileSize));
      int actualH = Math.Min(_tileSize, info.Height - (ty * _tileSize));
      return new Size(actualW, actualH);
    }

    /// <summary>
    /// Gets the bounding rectangle of a tile in full-resolution logical image coordinates, clamped to image bounds.
    /// </summary>
    /// <param name="level">The zero-based level index.</param>
    /// <param name="tx">The zero-based tile column index.</param>
    /// <param name="ty">The zero-based tile row index.</param>
    /// <returns>The logical bounding rectangle in level-0 image pixels.</returns>
    public RectangleF GetTileLogicalBounds(int level, int tx, int ty)
    {
      TileLevelInfo info = this.GetLevel(level);
      this.ValidateTileIndex(info, tx, ty);

      double tileSpan = (double)_tileSize * info.Scale;
      double lx0 = (double)tx * tileSpan;
      double lx1 = Math.Min(_imageWidth, lx0 + tileSpan);
      double ly0 = (double)ty * tileSpan;
      double ly1 = Math.Min(_imageHeight, ly0 + tileSpan);

      return new RectangleF((float)lx0, (float)ly0, (float)(lx1 - lx0), (float)(ly1 - ly0));
    }

    /// <summary>
    /// Selects the highest-index pyramid level whose resolution is at least as detailed as <paramref name="zoomFactor" />.
    /// </summary>
    /// <param name="zoomFactor">The screen pixels per image pixel ratio.</param>
    /// <returns>A valid level index in <c>[0, LevelCount - 1]</c>.</returns>
    public int SelectLevel(double zoomFactor)
    {
      if (!RulerCalculator.IsFinite(zoomFactor) || zoomFactor >= 1.0)
      {
        return 0;
      }

      if (zoomFactor <= 0.0)
      {
        return _levels.Length - 1;
      }

      int level = (int)Math.Floor(Math.Log(1.0 / zoomFactor) / Log2);
      if (level < 0)
      {
        return 0;
      }

      if (level >= _levels.Length)
      {
        return _levels.Length - 1;
      }

      return level;
    }

    /// <summary>
    /// Computes the inclusive tile column and row index range intersecting the specified logical image region.
    /// </summary>
    /// <param name="level">The zero-based level index.</param>
    /// <param name="logicalSourceRegion">The logical region in level-0 image pixels.</param>
    /// <param name="txMin">Receives the minimum visible tile column index.</param>
    /// <param name="txMax">Receives the maximum visible tile column index.</param>
    /// <param name="tyMin">Receives the minimum visible tile row index.</param>
    /// <param name="tyMax">Receives the maximum visible tile row index.</param>
    public void GetVisibleTileRange(
      int level,
      RectangleF logicalSourceRegion,
      out int txMin,
      out int txMax,
      out int tyMin,
      out int tyMax)
    {
      TileLevelInfo info = this.GetLevel(level);
      double tileSpan = (double)_tileSize * info.Scale;

      txMin = ClampInt((int)Math.Floor(logicalSourceRegion.Left / tileSpan), 0, info.TilesX - 1);
      txMax = ClampInt((int)Math.Floor((logicalSourceRegion.Right - 1e-4) / tileSpan), 0, info.TilesX - 1);
      tyMin = ClampInt((int)Math.Floor(logicalSourceRegion.Top / tileSpan), 0, info.TilesY - 1);
      tyMax = ClampInt((int)Math.Floor((logicalSourceRegion.Bottom - 1e-4) / tileSpan), 0, info.TilesY - 1);
    }

    /// <summary>
    /// Computes the clipped destination rectangle (using shared integer boundaries to avoid seams and double-blending)
    /// and the corresponding valid source rectangle inside the tile bitmap.
    /// </summary>
    /// <param name="level">The zero-based level index.</param>
    /// <param name="tx">The zero-based tile column index.</param>
    /// <param name="ty">The zero-based tile row index.</param>
    /// <param name="originX">The client X coordinate of logical image X = 0.</param>
    /// <param name="scaleX">The horizontal screen pixels per image pixel.</param>
    /// <param name="originY">The client Y coordinate of logical image Y = 0.</param>
    /// <param name="scaleY">The vertical screen pixels per image pixel.</param>
    /// <param name="clipBounds">The client-space clipping rectangle.</param>
    /// <param name="destRect">Receives the integer destination rectangle in client coordinates.</param>
    /// <param name="sourceRect">Receives the floating-point source rectangle within the tile bitmap.</param>
    /// <returns><see langword="true" /> if the tile intersects <paramref name="clipBounds" /> with a non-degenerate source region; otherwise, <see langword="false" />.</returns>
    public bool TryGetTileDrawRect(
      int level,
      int tx,
      int ty,
      double originX,
      double scaleX,
      double originY,
      double scaleY,
      Rectangle clipBounds,
      out Rectangle destRect,
      out RectangleF sourceRect)
    {
      destRect = Rectangle.Empty;
      sourceRect = RectangleF.Empty;

      if (level < 0 || level >= _levels.Length)
      {
        return false;
      }

      TileLevelInfo info = _levels[level];
      if (tx < 0 || tx >= info.TilesX || ty < 0 || ty >= info.TilesY)
      {
        return false;
      }

      if (clipBounds.Width <= 0 || clipBounds.Height <= 0
        || !RulerCalculator.IsFinite(originX) || !RulerCalculator.IsFinite(originY)
        || !RulerCalculator.IsFinite(scaleX) || !RulerCalculator.IsFinite(scaleY)
        || scaleX <= 0.0 || scaleY <= 0.0)
      {
        return false;
      }

      double tileSpan = (double)_tileSize * info.Scale;
      double lx0 = (double)tx * tileSpan;
      double lx1 = Math.Min(_imageWidth, lx0 + tileSpan);
      double ly0 = (double)ty * tileSpan;
      double ly1 = Math.Min(_imageHeight, ly0 + tileSpan);

      double rawL = Math.Floor(originX + (lx0 * scaleX));
      double rawR = (tx == info.TilesX - 1)
        ? Math.Ceiling(originX + (lx1 * scaleX))
        : Math.Floor(originX + (lx1 * scaleX));
      double rawT = Math.Floor(originY + (ly0 * scaleY));
      double rawB = (ty == info.TilesY - 1)
        ? Math.Ceiling(originY + (ly1 * scaleY))
        : Math.Floor(originY + (ly1 * scaleY));

      if (rawR <= clipBounds.Left || rawL >= clipBounds.Right
        || rawB <= clipBounds.Top || rawT >= clipBounds.Bottom)
      {
        return false;
      }

      int dstL = (int)Math.Max((double)clipBounds.Left, rawL);
      int dstR = (int)Math.Min((double)clipBounds.Right, rawR);
      int dstT = (int)Math.Max((double)clipBounds.Top, rawT);
      int dstB = (int)Math.Min((double)clipBounds.Bottom, rawB);

      if (dstR <= dstL || dstB <= dstT)
      {
        return false;
      }

      double clx0 = ClampDouble((dstL - originX) / scaleX, lx0, lx1);
      double clx1 = ClampDouble((dstR - originX) / scaleX, lx0, lx1);
      double cly0 = ClampDouble((dstT - originY) / scaleY, ly0, ly1);
      double cly1 = ClampDouble((dstB - originY) / scaleY, ly0, ly1);

      if (clx1 <= clx0 || cly1 <= cly0)
      {
        return false;
      }

      int actualW = Math.Min(_tileSize, info.Width - (tx * _tileSize));
      int actualH = Math.Min(_tileSize, info.Height - (ty * _tileSize));

      float srcX = (float)ClampDouble((clx0 - lx0) / info.Scale, 0.0, actualW);
      float srcY = (float)ClampDouble((cly0 - ly0) / info.Scale, 0.0, actualH);
      float srcW = (float)Math.Min((clx1 - clx0) / info.Scale, actualW - srcX);
      float srcH = (float)Math.Min((cly1 - cly0) / info.Scale, actualH - srcY);

      if (!IsFiniteFloat(srcX) || !IsFiniteFloat(srcY) || !IsFiniteFloat(srcW) || !IsFiniteFloat(srcH)
        || srcW <= MinSrcExtent || srcH <= MinSrcExtent)
      {
        return false;
      }

      destRect = Rectangle.FromLTRB(dstL, dstT, dstR, dstB);
      sourceRect = new RectangleF(srcX, srcY, srcW, srcH);
      return true;
    }

    private void ValidateTileIndex(TileLevelInfo info, int tx, int ty)
    {
      if (tx < 0 || tx >= info.TilesX)
      {
        throw new ArgumentOutOfRangeException("tx", tx, "Tile column index is out of range.");
      }

      if (ty < 0 || ty >= info.TilesY)
      {
        throw new ArgumentOutOfRangeException("ty", ty, "Tile row index is out of range.");
      }
    }

    private static int ClampInt(int value, int min, int max)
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

    private static bool IsFiniteFloat(float value)
    {
      return !float.IsNaN(value) && !float.IsInfinity(value);
    }
  }
}
