using System;
using System.Drawing;
using System.Globalization;
using System.Threading;
using Cyotek.Windows.Forms;
using Xunit;

namespace DotS.Tests
{
  public class RulerCalculatorTests
  {
    [Theory]
    [InlineData(RulerUnit.Pixel, "px")]
    [InlineData(RulerUnit.Millimeter, "mm")]
    [InlineData(RulerUnit.Centimeter, "cm")]
    [InlineData(RulerUnit.Inch, "in")]
    [InlineData(RulerUnit.Point, "pt")]
    public void GetUnitAbbreviation_ReturnsExpectedText(RulerUnit unit, string expected)
    {
      Assert.Equal(expected, RulerCalculator.GetUnitAbbreviation(unit));
    }

    [Fact]
    public void ResolveEffectiveDpi_PrefersOverrideAndFallsBackProperly()
    {
      Assert.Equal(300F, RulerCalculator.ResolveEffectiveDpi(300F, 150F, true));
      Assert.Equal(150F, RulerCalculator.ResolveEffectiveDpi(0F, 150F, true));
      Assert.Equal(96F, RulerCalculator.ResolveEffectiveDpi(0F, 0F, true));
      Assert.Equal(96F, RulerCalculator.ResolveEffectiveDpi(0F, -1F, true));
      Assert.Equal(96F, RulerCalculator.ResolveEffectiveDpi(0F, float.NaN, true));
      Assert.Equal(96F, RulerCalculator.ResolveEffectiveDpi(0F, float.PositiveInfinity, true));
      Assert.Equal(96F, RulerCalculator.ResolveEffectiveDpi(0F, 300F, false));
      Assert.Equal(96F, RulerCalculator.ResolveEffectiveDpi(float.NaN, 0F, true));
    }

    [Fact]
    public void ResolveEffectiveDpi_SupportsAnisotropicAxes()
    {
      float dpiX = RulerCalculator.ResolveEffectiveDpi(0F, 300F, true);
      float dpiY = RulerCalculator.ResolveEffectiveDpi(0F, 150F, true);
      Assert.Equal(300F, dpiX);
      Assert.Equal(150F, dpiY);
    }

    [Fact]
    public void GetImagePixelsPerUnit_At300Dpi_MatchesPhysicalEquivalences()
    {
      const double dpi = 300.0;
      Assert.Equal(1.0, RulerCalculator.GetImagePixelsPerUnit(RulerUnit.Pixel, dpi), 10);
      Assert.Equal(300.0, RulerCalculator.GetImagePixelsPerUnit(RulerUnit.Inch, dpi), 10);
      Assert.Equal(300.0, RulerCalculator.GetImagePixelsPerUnit(RulerUnit.Millimeter, dpi) * 25.4, 10);
      Assert.Equal(300.0, RulerCalculator.GetImagePixelsPerUnit(RulerUnit.Centimeter, dpi) * 2.54, 10);
      Assert.Equal(300.0, RulerCalculator.GetImagePixelsPerUnit(RulerUnit.Point, dpi) * 72.0, 10);
    }

    [Fact]
    public void ComputeTickLayout_PixelAtMaxZoom_ClampsToIntegers()
    {
      RulerTickLayout layout = RulerCalculator.ComputeTickLayout(35.0, true, RulerCalculator.MinMajorTickPixels);
      Assert.True(layout.IsValid);
      Assert.True(layout.MajorStep >= 1.0);
      Assert.Equal(Math.Round(layout.MajorStep), layout.MajorStep);

      double minorStep = layout.MajorStep / layout.Subdivisions;
      Assert.True(minorStep >= 1.0);
      Assert.Equal(Math.Round(minorStep), minorStep);

      // Even at an extreme scale where rawStep < 1, major and minor stay >= 1 integer.
      RulerTickLayout extreme = RulerCalculator.ComputeTickLayout(200.0, true, RulerCalculator.MinMajorTickPixels);
      Assert.True(extreme.IsValid);
      Assert.Equal(1.0, extreme.MajorStep);
      Assert.Equal(1, extreme.Subdivisions);
    }

    [Fact]
    public void ComputeTickLayout_PixelAtMinZoom_Produces125Series()
    {
      RulerTickLayout layout = RulerCalculator.ComputeTickLayout(0.01, true, RulerCalculator.MinMajorTickPixels);
      Assert.True(layout.IsValid);
      Assert.True(layout.Mantissa == 1 || layout.Mantissa == 2 || layout.Mantissa == 5);
      Assert.Equal(5000.0, layout.MajorStep, 6);
    }

    [Fact]
    public void ComputeTickLayout_PhysicalUnitAtHighZoom_ProducesFractionalStep()
    {
      // 300 DPI inches at 1000% zoom -> 3000 px/in -> rawStep = 48/3000 = 0.016 -> 0.02 in
      RulerTickLayout layout = RulerCalculator.ComputeTickLayout(3000.0, false, RulerCalculator.MinMajorTickPixels);
      Assert.True(layout.IsValid);
      Assert.Equal(0.02, layout.MajorStep, 10);
      Assert.True(layout.Exponent < 0);
      Assert.True(layout.Subdivisions >= 4);
      Assert.Equal(layout.Subdivisions / 2, layout.MidTickIndex);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-10.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ComputeTickLayout_InvalidScale_ReturnsInvalid(double scale)
    {
      RulerTickLayout layout = RulerCalculator.ComputeTickLayout(scale, false, RulerCalculator.MinMajorTickPixels);
      Assert.False(layout.IsValid);
    }

    [Fact]
    public void FormatTickLabel_HandlesNegativeZeroFloatingNoiseAndCultures()
    {
      CultureInfo originalCulture = Thread.CurrentThread.CurrentCulture;
      try
      {
        Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

        Assert.Equal("0", RulerCalculator.FormatTickLabel(0, 1, -1));
        Assert.Equal("0", RulerCalculator.FormatTickLabel(0, -1, -1));
        Assert.Equal("0.3", RulerCalculator.FormatTickLabel(3, 1, -1));
        Assert.Equal("1", RulerCalculator.FormatTickLabel(100, 1, -2));
        Assert.Equal("-12.5", RulerCalculator.FormatTickLabel(-25, 5, -1));
      }
      finally
      {
        Thread.CurrentThread.CurrentCulture = originalCulture;
      }
    }

    [Fact]
    public void GetCandidateLabels_IncludesAdjacentFractionalLabelsWhenEndpointsAreIntegers()
    {
      string[] labels = RulerCalculator.GetCandidateLabels(-100.0, 100.0, 0.5, 5, -1);
      Assert.Contains("-99.5", labels);
      Assert.Contains("-100.5", labels);
      Assert.Contains("99.5", labels);
      Assert.Contains("100.5", labels);
      Assert.Contains("-100", labels);
      Assert.Contains("100", labels);
    }

    [Fact]
    public void ComputeAxisMappings_CoversNormalAutoCenterStretchAndEmpty()
    {
      RulerAxisMapping axisX;
      RulerAxisMapping axisY;

      // Normal with scroll offset and centered viewport
      RulerCalculator.ComputeAxisMappings(
        new Rectangle(20, 30, 100, 80),
        new Point(-15, -25),
        new Size(200, 160),
        ImageBoxSizeMode.Normal,
        2.0,
        RulerUnit.Pixel,
        96F,
        96F,
        out axisX,
        out axisY);

      Assert.True(axisX.IsValid);
      Assert.True(axisY.IsValid);
      Assert.Equal(5.0, axisX.OriginInClient, 10);
      Assert.Equal(5.0, axisY.OriginInClient, 10);
      Assert.Equal(2.0, axisX.ScreenPixelsPerImagePixel, 10);
      Assert.Equal(2.0, axisY.ScreenPixelsPerImagePixel, 10);

      // Stretch with anisotropic scaling
      RulerCalculator.ComputeAxisMappings(
        new Rectangle(4, 6, 400, 100),
        new Point(0, 0),
        new Size(200, 200),
        ImageBoxSizeMode.Stretch,
        1.0,
        RulerUnit.Pixel,
        96F,
        96F,
        out axisX,
        out axisY);

      Assert.True(axisX.IsValid);
      Assert.True(axisY.IsValid);
      Assert.Equal(4.0, axisX.OriginInClient, 10);
      Assert.Equal(6.0, axisY.OriginInClient, 10);
      Assert.Equal(2.0, axisX.ScreenPixelsPerImagePixel, 10);
      Assert.Equal(0.5, axisY.ScreenPixelsPerImagePixel, 10);

      // Empty view size (no image)
      RulerCalculator.ComputeAxisMappings(
        Rectangle.Empty,
        new Point(-10, -10),
        Size.Empty,
        ImageBoxSizeMode.Normal,
        1.5,
        RulerUnit.Inch,
        150F,
        300F,
        out axisX,
        out axisY);

      Assert.True(axisX.IsValid);
      Assert.True(axisY.IsValid);
      Assert.Equal(0.0, axisX.OriginInClient, 10);
      Assert.Equal(0.0, axisY.OriginInClient, 10);
      Assert.Equal(225.0, axisX.ScreenPixelsPerUnit, 10);
      Assert.Equal(450.0, axisY.ScreenPixelsPerUnit, 10);
    }

    [Fact]
    public void TryGetTickIndexRange_RejectsExcessiveTickCountsAndOverflow()
    {
      long first;
      long last;

      Assert.False(RulerCalculator.TryGetTickIndexRange(0.0, 1e9, 1.0, out first, out last));
      Assert.False(RulerCalculator.TryGetTickIndexRange(double.MinValue, double.MaxValue, 1.0, out first, out last));
      Assert.True(RulerCalculator.TryGetTickIndexRange(-10.0, 20.0, 5.0, out first, out last));
      Assert.Equal(-2L, first);
      Assert.Equal(4L, last);
    }
  }
}
