using System;
using System.Drawing;

namespace DotS
{
  /// <summary>
  /// Immutable single-axis metrics for symmetric overscroll layout and coordinate clamping.
  /// </summary>
  internal struct OverscrollAxisMetrics
  {
    private readonly bool _isValid;

    private readonly int _insideStart;

    private readonly int _insideLength;

    private readonly int _paddingTotal;

    private readonly int _scaledImageLength;

    private readonly int _effectiveMinVisible;

    private readonly int _pad;

    private readonly int _minScrollSize;

    private readonly int _maxScroll;

    private readonly int _minOrigin;

    private readonly int _maxOrigin;

    private readonly int _centeredOrigin;

    public OverscrollAxisMetrics(
      int insideStart,
      int insideLength,
      int paddingTotal,
      int scaledImageLength,
      int effectiveMinVisible,
      int pad,
      int minScrollSize,
      int maxScroll,
      int minOrigin,
      int maxOrigin,
      int centeredOrigin)
    {
      _isValid = true;
      _insideStart = insideStart;
      _insideLength = insideLength;
      _paddingTotal = paddingTotal;
      _scaledImageLength = scaledImageLength;
      _effectiveMinVisible = effectiveMinVisible;
      _pad = pad;
      _minScrollSize = minScrollSize;
      _maxScroll = maxScroll;
      _minOrigin = minOrigin;
      _maxOrigin = maxOrigin;
      _centeredOrigin = centeredOrigin;
    }

    public bool IsValid
    {
      get { return _isValid; }
    }

    public int InsideStart
    {
      get { return _insideStart; }
    }

    public int InsideLength
    {
      get { return _insideLength; }
    }

    public int PaddingTotal
    {
      get { return _paddingTotal; }
    }

    public int ScaledImageLength
    {
      get { return _scaledImageLength; }
    }

    public int EffectiveMinVisible
    {
      get { return _effectiveMinVisible; }
    }

    public int Pad
    {
      get { return _pad; }
    }

    public int MinScrollSize
    {
      get { return _minScrollSize; }
    }

    public int MaxScroll
    {
      get { return _maxScroll; }
    }

    public int MinOrigin
    {
      get { return _minOrigin; }
    }

    public int MaxOrigin
    {
      get { return _maxOrigin; }
    }

    public int CenteredOrigin
    {
      get { return _centeredOrigin; }
    }

    public int ClampScrollValue(int scrollValue)
    {
      if (!_isValid || scrollValue <= 0)
      {
        return 0;
      }

      if (scrollValue >= _maxScroll)
      {
        return _maxScroll;
      }

      return scrollValue;
    }

    public int ClampOrigin(int targetOrigin)
    {
      if (!_isValid)
      {
        return 0;
      }

      if (targetOrigin <= _minOrigin)
      {
        return _minOrigin;
      }

      if (targetOrigin >= _maxOrigin)
      {
        return _maxOrigin;
      }

      return targetOrigin;
    }

    public int OriginToScrollValue(int targetOrigin)
    {
      if (!_isValid)
      {
        return 0;
      }

      long raw = (long)_maxOrigin - targetOrigin;
      if (raw <= 0L)
      {
        return 0;
      }

      if (raw >= _maxScroll)
      {
        return _maxScroll;
      }

      return (int)raw;
    }

    public int ScrollValueToOrigin(int scrollValue)
    {
      if (!_isValid)
      {
        return 0;
      }

      int clamped = this.ClampScrollValue(scrollValue);
      return OverscrollCalculator.ClampLongToInt((long)_maxOrigin - clamped);
    }

    public int AutoScrollPositionToOrigin(int autoScrollPosition)
    {
      if (!_isValid)
      {
        return 0;
      }

      long raw = (long)_maxOrigin + autoScrollPosition;
      if (raw <= _minOrigin)
      {
        return _minOrigin;
      }

      if (raw >= _maxOrigin)
      {
        return _maxOrigin;
      }

      return (int)raw;
    }
  }

  /// <summary>
  /// Pure math helpers for four-way symmetric overscroll bounds, visible image slices, and floating-point zoom anchoring.
  /// </summary>
  internal static class OverscrollCalculator
  {
    public const int DefaultMinimumVisible = 32;

    public static OverscrollAxisMetrics ComputeAxis(
      int insideStart,
      int insideLength,
      int paddingTotal,
      int scaledImageLength,
      int minimumVisible)
    {
      if (minimumVisible < 1)
      {
        throw new ArgumentOutOfRangeException("minimumVisible", minimumVisible, "minimumVisible must be at least 1.");
      }

      if (insideLength <= 0 || scaledImageLength <= 0)
      {
        return default(OverscrollAxisMetrics);
      }

      int safePadding = paddingTotal > 0 ? paddingTotal : 0;
      int effectiveMinVisible = Math.Min(minimumVisible, Math.Min(scaledImageLength, insideLength));
      int pad = insideLength - effectiveMinVisible;
      long rawMinSize = (long)scaledImageLength + (2L * pad) + safePadding;
      int minScrollSize = rawMinSize >= int.MaxValue ? int.MaxValue : (int)rawMinSize;
      long rawMaxScroll = (long)minScrollSize - ((long)insideLength + safePadding);
      int maxScroll = rawMaxScroll <= 0L ? 0 : (int)Math.Min(int.MaxValue, rawMaxScroll);
      int maxOrigin = ClampLongToInt((long)insideStart + pad);
      int minOrigin = ClampLongToInt((long)maxOrigin - maxScroll);
      int centeredOrigin = ClampLongToInt((long)insideStart + (((long)insideLength - scaledImageLength) / 2L));

      return new OverscrollAxisMetrics(
        insideStart,
        insideLength,
        safePadding,
        scaledImageLength,
        effectiveMinVisible,
        pad,
        minScrollSize,
        maxScroll,
        minOrigin,
        maxOrigin,
        centeredOrigin);
    }

    public static Rectangle ComputeVisibleViewport(Rectangle inside, Point origin, Size scaledImageSize)
    {
      if (inside.Width <= 0 || inside.Height <= 0 || scaledImageSize.Width <= 0 || scaledImageSize.Height <= 0)
      {
        return Rectangle.Empty;
      }

      int left = Math.Max(inside.Left, origin.X);
      int top = Math.Max(inside.Top, origin.Y);
      long right = Math.Min((long)inside.Right, (long)origin.X + scaledImageSize.Width);
      long bottom = Math.Min((long)inside.Bottom, (long)origin.Y + scaledImageSize.Height);

      if (right <= left || bottom <= top)
      {
        return Rectangle.Empty;
      }

      return new Rectangle(left, top, (int)(right - left), (int)(bottom - top));
    }

    public static RectangleF ComputeSourceRegion(Rectangle viewport, Point origin, Size viewSize, double zoomFactor)
    {
      if (viewport.IsEmpty || viewport.Width <= 0 || viewport.Height <= 0 || viewSize.Width <= 0 || viewSize.Height <= 0 || !RulerCalculator.IsFinite(zoomFactor) || zoomFactor <= 0.0)
      {
        return RectangleF.Empty;
      }

      double srcLeft = (viewport.Left - (double)origin.X) / zoomFactor;
      double srcTop = (viewport.Top - (double)origin.Y) / zoomFactor;
      double srcWidth = viewport.Width / zoomFactor;
      double srcHeight = viewport.Height / zoomFactor;

      if (srcLeft < 0.0)
      {
        srcLeft = 0.0;
      }
      else if (srcLeft > viewSize.Width)
      {
        srcLeft = viewSize.Width;
      }

      if (srcTop < 0.0)
      {
        srcTop = 0.0;
      }
      else if (srcTop > viewSize.Height)
      {
        srcTop = viewSize.Height;
      }

      if (srcLeft + srcWidth > viewSize.Width)
      {
        srcWidth = viewSize.Width - srcLeft;
      }

      if (srcTop + srcHeight > viewSize.Height)
      {
        srcHeight = viewSize.Height - srcTop;
      }

      if (srcWidth < 0.0)
      {
        srcWidth = 0.0;
      }

      if (srcHeight < 0.0)
      {
        srcHeight = 0.0;
      }

      float left = (float)srcLeft;
      float top = (float)srcTop;
      float width = (float)srcWidth;
      float height = (float)srcHeight;

      if (left < 0F)
      {
        left = 0F;
      }
      else if (left > viewSize.Width)
      {
        left = viewSize.Width;
      }

      if (top < 0F)
      {
        top = 0F;
      }
      else if (top > viewSize.Height)
      {
        top = viewSize.Height;
      }

      if (left + width > viewSize.Width)
      {
        width = Math.Max(0F, viewSize.Width - left);
      }

      if (top + height > viewSize.Height)
      {
        height = Math.Max(0F, viewSize.Height - top);
      }

      return new RectangleF(left, top, width, height);
    }

    public static void ComputeAnchorImagePoint(
      Point anchorScreen,
      Point origin,
      double scaleX,
      double scaleY,
      out double imageX,
      out double imageY)
    {
      imageX = (anchorScreen.X - (double)origin.X) / scaleX;
      imageY = (anchorScreen.Y - (double)origin.Y) / scaleY;
    }

    public static Point ComputeAnchoredZoomOrigin(
      Point anchorScreen,
      double anchorImageX,
      double anchorImageY,
      double newZoomFactor)
    {
      if (!RulerCalculator.IsFinite(anchorImageX) || !RulerCalculator.IsFinite(anchorImageY) || !RulerCalculator.IsFinite(newZoomFactor) || newZoomFactor <= 0.0)
      {
        return anchorScreen;
      }

      double rawX = anchorScreen.X - (anchorImageX * newZoomFactor);
      double rawY = anchorScreen.Y - (anchorImageY * newZoomFactor);

      return new Point(
        ClampDoubleToInt(Math.Round(rawX, MidpointRounding.AwayFromZero)),
        ClampDoubleToInt(Math.Round(rawY, MidpointRounding.AwayFromZero)));
    }

    public static Point ComputeAnchoredZoomOrigin(
      Point anchorScreen,
      Point oldOrigin,
      double oldZoomFactor,
      double newZoomFactor)
    {
      if (!RulerCalculator.IsFinite(oldZoomFactor) || oldZoomFactor <= 0.0 || !RulerCalculator.IsFinite(newZoomFactor) || newZoomFactor <= 0.0)
      {
        return oldOrigin;
      }

      double anchorImageX;
      double anchorImageY;
      ComputeAnchorImagePoint(anchorScreen, oldOrigin, oldZoomFactor, oldZoomFactor, out anchorImageX, out anchorImageY);
      return ComputeAnchoredZoomOrigin(anchorScreen, anchorImageX, anchorImageY, newZoomFactor);
    }

    public static int ClampLongToInt(long value)
    {
      if (value <= int.MinValue)
      {
        return int.MinValue;
      }

      if (value >= int.MaxValue)
      {
        return int.MaxValue;
      }

      return (int)value;
    }

    public static int ClampDoubleToInt(double value)
    {
      if (double.IsNaN(value))
      {
        return 0;
      }

      if (value <= int.MinValue)
      {
        return int.MinValue;
      }

      if (value >= int.MaxValue)
      {
        return int.MaxValue;
      }

      return (int)value;
    }
  }
}
