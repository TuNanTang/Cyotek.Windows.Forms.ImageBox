using System;
using System.Drawing;
using Xunit;

namespace DotS.Tests
{
  public class OverscrollCalculatorTests
  {
    [Fact]
    public void ComputeAxis_InvalidInputs_ReturnsInvalidOrThrows()
    {
      Assert.Throws<ArgumentOutOfRangeException>(() => OverscrollCalculator.ComputeAxis(0, 200, 0, 100, 0));
      Assert.Throws<ArgumentOutOfRangeException>(() => OverscrollCalculator.ComputeAxis(0, 200, 0, 100, -10));

      Assert.False(OverscrollCalculator.ComputeAxis(0, 0, 0, 100, 32).IsValid);
      Assert.False(OverscrollCalculator.ComputeAxis(0, -10, 0, 100, 32).IsValid);
      Assert.False(OverscrollCalculator.ComputeAxis(0, 200, 0, 0, 32).IsValid);
      Assert.False(OverscrollCalculator.ComputeAxis(0, 200, 0, -50, 32).IsValid);
    }

    [Theory]
    [InlineData(0, 300, 0, 800, 32, 32, 268, 1336, 1036, -768, 268)]
    [InlineData(0, 300, 0, 100, 32, 32, 268, 636, 336, -68, 268)]
    [InlineData(0, 300, 0, 12, 32, 12, 288, 588, 288, 0, 288)]
    [InlineData(0, 20, 0, 800, 32, 20, 0, 800, 780, -780, 0)]
    [InlineData(0, 16, 0, 12, 32, 12, 4, 20, 4, 0, 4)]
    [InlineData(0, 16, 0, 16, 32, 16, 0, 16, 0, 0, 0)]
    [InlineData(10, 280, 24, 500, 32, 32, 248, 1020, 716, -458, 258)]
    public void ComputeAxis_CoversLargeSmallTinyAndPadding(
      int insideStart,
      int insideLength,
      int paddingTotal,
      int scaledLength,
      int minVisible,
      int expectedM,
      int expectedPad,
      int expectedMinScroll,
      int expectedMaxScroll,
      int expectedMinOrigin,
      int expectedMaxOrigin)
    {
      OverscrollAxisMetrics m = OverscrollCalculator.ComputeAxis(insideStart, insideLength, paddingTotal, scaledLength, minVisible);

      Assert.True(m.IsValid);
      Assert.Equal(expectedM, m.EffectiveMinVisible);
      Assert.Equal(expectedPad, m.Pad);
      Assert.Equal(expectedMinScroll, m.MinScrollSize);
      Assert.Equal(expectedMaxScroll, m.MaxScroll);
      Assert.Equal(expectedMinOrigin, m.MinOrigin);
      Assert.Equal(expectedMaxOrigin, m.MaxOrigin);
      Assert.Equal(insideStart + insideLength - expectedM, m.ScrollValueToOrigin(0));
      Assert.Equal(insideStart - (scaledLength - expectedM), m.ScrollValueToOrigin(m.MaxScroll));
      Assert.Equal(m.MaxOrigin, m.AutoScrollPositionToOrigin(0));
      Assert.Equal(m.MinOrigin, m.AutoScrollPositionToOrigin(-m.MaxScroll));
    }

    [Theory]
    [InlineData(0, 300, 0, 800, 32)]
    [InlineData(0, 301, 0, 800, 32)]
    [InlineData(0, 300, 0, 100, 32)]
    [InlineData(0, 300, 0, 101, 32)]
    [InlineData(5, 250, 14, 173, 25)]
    public void ComputeAxis_CenteringInvariantHoldsWithinOnePixel(
      int insideStart,
      int insideLength,
      int paddingTotal,
      int scaledLength,
      int minVisible)
    {
      OverscrollAxisMetrics m = OverscrollCalculator.ComputeAxis(insideStart, insideLength, paddingTotal, scaledLength, minVisible);
      int centerScroll = m.OriginToScrollValue(m.CenteredOrigin);

      Assert.True(Math.Abs(centerScroll - (m.MaxScroll / 2)) <= 1);
      Assert.Equal(m.CenteredOrigin, m.ScrollValueToOrigin(centerScroll));
    }

    [Fact]
    public void ComputeAxis_IntMaxValueOverflow_ClampsWithoutWrapping()
    {
      OverscrollAxisMetrics m = OverscrollCalculator.ComputeAxis(0, 500, 20, int.MaxValue - 10, 32);

      Assert.True(m.IsValid);
      Assert.Equal(int.MaxValue, m.MinScrollSize);
      Assert.True(m.MaxScroll > 0);
      Assert.Equal(int.MaxValue - 520, m.MaxScroll);
      Assert.True(m.MinOrigin < m.MaxOrigin);
      Assert.Equal(0, m.OriginToScrollValue(int.MaxValue));
      Assert.Equal(m.MaxScroll, m.OriginToScrollValue(int.MinValue));
      Assert.Equal(m.MaxOrigin, m.ScrollValueToOrigin(-50));
      Assert.Equal(m.MinOrigin, m.ScrollValueToOrigin(int.MaxValue));
    }

    [Fact]
    public void ComputeVisibleViewportAndSourceRegion_AllCasesRemainNonNegativeAndInBounds()
    {
      Rectangle inside = new Rectangle(10, 20, 200, 150);
      Size viewSize = new Size(400, 300);
      double zoom = 2.0;
      Size scaled = new Size(800, 600);

      // Fully covering inside
      Rectangle vp1 = OverscrollCalculator.ComputeVisibleViewport(inside, new Point(-100, -80), scaled);
      Assert.Equal(inside, vp1);
      RectangleF src1 = OverscrollCalculator.ComputeSourceRegion(vp1, new Point(-100, -80), viewSize, zoom);
      Assert.Equal(new RectangleF(55F, 50F, 100F, 75F), src1);

      // Top-left blank margin
      Rectangle vp2 = OverscrollCalculator.ComputeVisibleViewport(inside, new Point(110, 90), scaled);
      Assert.Equal(new Rectangle(110, 90, 100, 80), vp2);
      RectangleF src2 = OverscrollCalculator.ComputeSourceRegion(vp2, new Point(110, 90), viewSize, zoom);
      Assert.Equal(0F, src2.Left);
      Assert.Equal(0F, src2.Top);
      Assert.Equal(50F, src2.Width);
      Assert.Equal(40F, src2.Height);

      // Bottom-right blank margin
      Rectangle vp3 = OverscrollCalculator.ComputeVisibleViewport(inside, new Point(-750, -540), scaled);
      Assert.Equal(new Rectangle(10, 20, 40, 40), vp3);
      RectangleF src3 = OverscrollCalculator.ComputeSourceRegion(vp3, new Point(-750, -540), viewSize, zoom);
      Assert.True(src3.Left >= 0F && src3.Top >= 0F);
      Assert.True(src3.Right <= viewSize.Width);
      Assert.True(src3.Bottom <= viewSize.Height);

      // All-four-sides blank (small image centered inside)
      Rectangle vp4 = OverscrollCalculator.ComputeVisibleViewport(inside, new Point(60, 50), new Size(80, 60));
      Assert.Equal(new Rectangle(60, 50, 80, 60), vp4);
      RectangleF src4 = OverscrollCalculator.ComputeSourceRegion(vp4, new Point(60, 50), new Size(80, 60), 1.0);
      Assert.Equal(new RectangleF(0F, 0F, 80F, 60F), src4);

      // Completely outside
      Rectangle vp5 = OverscrollCalculator.ComputeVisibleViewport(inside, new Point(300, 300), scaled);
      Assert.Equal(Rectangle.Empty, vp5);
      Assert.Equal(RectangleF.Empty, OverscrollCalculator.ComputeSourceRegion(vp5, new Point(300, 300), viewSize, zoom));
    }

    [Theory]
    [InlineData(100, 100, 50, 50, 1.0, 16.0)]
    [InlineData(100, 100, 50, 50, 16.0, 35.0)]
    [InlineData(20, 15, 180, 120, 1.0, 16.0)]
    [InlineData(20, 15, 180, 120, 16.0, 35.0)]
    [InlineData(290, 220, 40, 30, 1.0, 35.0)]
    public void ComputeAnchoredZoomOrigin_KeepsAnchorWithinHalfPixel(
      int anchorX,
      int anchorY,
      int oldOriginX,
      int oldOriginY,
      double oldZoom,
      double newZoom)
    {
      Point anchor = new Point(anchorX, anchorY);
      Point oldOrigin = new Point(oldOriginX, oldOriginY);
      double imgX = (anchor.X - (double)oldOrigin.X) / oldZoom;
      double imgY = (anchor.Y - (double)oldOrigin.Y) / oldZoom;

      Point newOrigin = OverscrollCalculator.ComputeAnchoredZoomOrigin(anchor, oldOrigin, oldZoom, newZoom);
      double projectedX = newOrigin.X + (imgX * newZoom);
      double projectedY = newOrigin.Y + (imgY * newZoom);

      Assert.True(Math.Abs(projectedX - anchor.X) <= 0.500001);
      Assert.True(Math.Abs(projectedY - anchor.Y) <= 0.500001);
    }

    [Fact]
    public void ComputeAnchorImagePoint_AnisotropicStretchScale_MatchesExactCoordinates()
    {
      double imgX;
      double imgY;
      OverscrollCalculator.ComputeAnchorImagePoint(new Point(200, 150), new Point(0, 0), 2.0, 3.0, out imgX, out imgY);

      Assert.Equal(100.0, imgX, 6);
      Assert.Equal(50.0, imgY, 6);
    }
  }
}
