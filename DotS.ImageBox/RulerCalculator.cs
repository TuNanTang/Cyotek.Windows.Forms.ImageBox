using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using Cyotek.Windows.Forms;

namespace DotS
{
  /// <summary>
  /// Pure math and formatting helpers for ruler DPI resolution, coordinate mapping, and adaptive 1-2-5 ticks.
  /// </summary>
  internal static class RulerCalculator
  {
    public const double DefaultDpi = 96.0;

    public const float DefaultDpiFloat = 96F;

    public const double MillimetersPerInch = 25.4;

    public const double CentimetersPerInch = 2.54;

    public const double PointsPerInch = 72.0;

    public const double MinMajorTickPixels = 48.0;

    public const double MinMinorTickPixels = 4.0;

    public const double LabelPaddingPx = 8.0;

    public const long MaxMajorTickCount = 100000L;

    private const double MaxSafeIndexMagnitude = 1e15;

    private static readonly int[] _subdivisionsMantissa1 = new int[] { 10, 5, 2, 1 };

    private static readonly int[] _subdivisionsMantissa2 = new int[] { 10, 4, 2, 1 };

    private static readonly int[] _subdivisionsMantissa5 = new int[] { 10, 5, 1 };

    public static string GetUnitAbbreviation(RulerUnit unit)
    {
      switch (unit)
      {
        case RulerUnit.Pixel:
          return "px";
        case RulerUnit.Millimeter:
          return "mm";
        case RulerUnit.Centimeter:
          return "cm";
        case RulerUnit.Inch:
          return "in";
        case RulerUnit.Point:
          return "pt";
        default:
          throw new ArgumentOutOfRangeException("unit", unit, "Unsupported ruler unit.");
      }
    }

    public static bool IsFinite(double value)
    {
      return !double.IsNaN(value) && !double.IsInfinity(value);
    }

    public static bool IsFinite(float value)
    {
      return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    public static float ResolveEffectiveDpi(float overrideDpi, float imageDpi, bool hasImage)
    {
      if (IsFinite(overrideDpi) && overrideDpi > 0F)
      {
        return overrideDpi;
      }

      if (hasImage && IsFinite(imageDpi) && imageDpi > 0F)
      {
        return imageDpi;
      }

      return DefaultDpiFloat;
    }

    public static double GetImagePixelsPerUnit(RulerUnit unit, double dpi)
    {
      if (unit == RulerUnit.Pixel)
      {
        return 1.0;
      }

      if (!IsFinite(dpi) || dpi <= 0.0)
      {
        return double.NaN;
      }

      switch (unit)
      {
        case RulerUnit.Inch:
          return dpi;
        case RulerUnit.Centimeter:
          return dpi / CentimetersPerInch;
        case RulerUnit.Millimeter:
          return dpi / MillimetersPerInch;
        case RulerUnit.Point:
          return dpi / PointsPerInch;
        default:
          throw new ArgumentOutOfRangeException("unit", unit, "Unsupported ruler unit.");
      }
    }

    public static void ComputeAxisMappings(
      Rectangle viewport,
      Point autoScrollPosition,
      Size viewSize,
      ImageBoxSizeMode sizeMode,
      double zoomFactor,
      RulerUnit unit,
      float effectiveDpiX,
      float effectiveDpiY,
      out RulerAxisMapping axisX,
      out RulerAxisMapping axisY)
    {
      double originX;
      double originY;
      double pxPerImgX;
      double pxPerImgY;
      bool hasView;

      hasView = viewSize.Width > 0 && viewSize.Height > 0;

      if (hasView && sizeMode == ImageBoxSizeMode.Stretch)
      {
        if (viewport.Width > 0 && viewport.Height > 0)
        {
          originX = viewport.Left;
          originY = viewport.Top;
          pxPerImgX = viewport.Width / (double)viewSize.Width;
          pxPerImgY = viewport.Height / (double)viewSize.Height;
        }
        else
        {
          axisX = RulerAxisMapping.Invalid;
          axisY = RulerAxisMapping.Invalid;
          return;
        }
      }
      else if (hasView)
      {
        originX = viewport.Left + autoScrollPosition.X;
        originY = viewport.Top + autoScrollPosition.Y;
        pxPerImgX = zoomFactor;
        pxPerImgY = zoomFactor;
      }
      else
      {
        originX = 0.0;
        originY = 0.0;
        pxPerImgX = zoomFactor;
        pxPerImgY = zoomFactor;
      }

      axisX = CreateAxisMapping(originX, pxPerImgX, unit, effectiveDpiX);
      axisY = CreateAxisMapping(originY, pxPerImgY, unit, effectiveDpiY);
    }

    public static RulerAxisMapping CreateAxisMapping(double originInClient, double screenPixelsPerImagePixel, RulerUnit unit, float effectiveDpi)
    {
      double dpi;
      double imagePixelsPerUnit;
      double screenPixelsPerUnit;

      dpi = effectiveDpi;
      if (!IsFinite(originInClient) || !IsFinite(screenPixelsPerImagePixel) || screenPixelsPerImagePixel <= 0.0 || !IsFinite(dpi) || dpi <= 0.0)
      {
        return RulerAxisMapping.Invalid;
      }

      imagePixelsPerUnit = GetImagePixelsPerUnit(unit, dpi);
      screenPixelsPerUnit = screenPixelsPerImagePixel * imagePixelsPerUnit;

      if (!IsFinite(screenPixelsPerUnit) || screenPixelsPerUnit <= 0.0)
      {
        return RulerAxisMapping.Invalid;
      }

      return new RulerAxisMapping(originInClient, screenPixelsPerImagePixel, screenPixelsPerUnit, dpi);
    }

    public static double InnerClientToImage(RulerAxisMapping axis, double clientCoordinate)
    {
      double result;

      if (!axis.IsValid || !IsFinite(clientCoordinate))
      {
        return double.NaN;
      }

      result = (clientCoordinate - axis.OriginInClient) / axis.ScreenPixelsPerImagePixel;
      return IsFinite(result) ? result : double.NaN;
    }

    public static double ImageToInnerClient(RulerAxisMapping axis, double imageCoordinate)
    {
      double result;

      if (!axis.IsValid || !IsFinite(imageCoordinate))
      {
        return double.NaN;
      }

      result = axis.OriginInClient + (imageCoordinate * axis.ScreenPixelsPerImagePixel);
      return IsFinite(result) ? result : double.NaN;
    }

    public static double ImageToUnit(RulerUnit unit, double dpi, double imagePixels)
    {
      double imagePixelsPerUnit;
      double result;

      if (!IsFinite(imagePixels))
      {
        return double.NaN;
      }

      imagePixelsPerUnit = GetImagePixelsPerUnit(unit, dpi);
      if (!IsFinite(imagePixelsPerUnit) || imagePixelsPerUnit <= 0.0)
      {
        return double.NaN;
      }

      result = imagePixels / imagePixelsPerUnit;
      return IsFinite(result) ? result : double.NaN;
    }

    public static double UnitToImage(RulerUnit unit, double dpi, double unitValue)
    {
      double imagePixelsPerUnit;
      double result;

      if (!IsFinite(unitValue))
      {
        return double.NaN;
      }

      imagePixelsPerUnit = GetImagePixelsPerUnit(unit, dpi);
      if (!IsFinite(imagePixelsPerUnit) || imagePixelsPerUnit <= 0.0)
      {
        return double.NaN;
      }

      result = unitValue * imagePixelsPerUnit;
      return IsFinite(result) ? result : double.NaN;
    }

    public static double ComputeNiceStep(double rawStep, bool integerOnly, out int mantissa, out int exponent)
    {
      double power;
      double fraction;
      double majorStep;

      mantissa = 0;
      exponent = 0;

      if (!IsFinite(rawStep) || rawStep <= 0.0)
      {
        return double.NaN;
      }

      if (integerOnly && rawStep < 1.0)
      {
        rawStep = 1.0;
      }

      exponent = (int)Math.Floor(Math.Log10(rawStep));
      power = Math.Pow(10.0, exponent);
      if (!IsFinite(power) || power <= 0.0)
      {
        mantissa = 0;
        exponent = 0;
        return double.NaN;
      }

      fraction = rawStep / power;
      if (fraction <= 1.0 + 1e-12)
      {
        mantissa = 1;
      }
      else if (fraction <= 2.0 + 1e-12)
      {
        mantissa = 2;
      }
      else if (fraction <= 5.0 + 1e-12)
      {
        mantissa = 5;
      }
      else
      {
        mantissa = 1;
        exponent += 1;
      }

      majorStep = mantissa * Math.Pow(10.0, exponent);
      if (integerOnly && majorStep < 1.0)
      {
        mantissa = 1;
        exponent = 0;
        majorStep = 1.0;
      }

      if (!IsFinite(majorStep) || majorStep <= 0.0)
      {
        mantissa = 0;
        exponent = 0;
        return double.NaN;
      }

      return majorStep;
    }

    public static int ComputeSubdivisions(double majorStep, int mantissa, double screenPixelsPerUnit, bool integerOnly, out int midTickIndex)
    {
      int[] candidates;
      int selected;

      midTickIndex = -1;

      if (!IsFinite(majorStep) || majorStep <= 0.0 || !IsFinite(screenPixelsPerUnit) || screenPixelsPerUnit <= 0.0)
      {
        return 1;
      }

      switch (mantissa)
      {
        case 1:
          candidates = _subdivisionsMantissa1;
          break;
        case 2:
          candidates = _subdivisionsMantissa2;
          break;
        case 5:
          candidates = _subdivisionsMantissa5;
          break;
        default:
          candidates = _subdivisionsMantissa1;
          break;
      }

      selected = 1;
      for (int i = 0; i < candidates.Length; i++)
      {
        int sub = candidates[i];
        double minorStep = majorStep / sub;

        if (minorStep * screenPixelsPerUnit < MinMinorTickPixels)
        {
          continue;
        }

        if (integerOnly)
        {
          if (minorStep < 1.0 - 1e-12 || Math.Abs(minorStep - Math.Round(minorStep)) > 1e-9)
          {
            continue;
          }
        }

        selected = sub;
        break;
      }

      midTickIndex = (selected >= 4 && selected % 2 == 0) ? (selected / 2) : -1;
      return selected;
    }

    public static RulerTickLayout ComputeTickLayout(double screenPixelsPerUnit, bool integerOnly, double minMajorTickPixels)
    {
      double effectiveMinPx;
      double rawStep;
      int mantissa;
      int exponent;
      double majorStep;
      int subdivisions;
      int midTickIndex;

      if (!IsFinite(screenPixelsPerUnit) || screenPixelsPerUnit <= 0.0)
      {
        return RulerTickLayout.Invalid;
      }

      effectiveMinPx = IsFinite(minMajorTickPixels) && minMajorTickPixels > 0.0
        ? Math.Max(MinMajorTickPixels, minMajorTickPixels)
        : MinMajorTickPixels;

      rawStep = effectiveMinPx / screenPixelsPerUnit;
      majorStep = ComputeNiceStep(rawStep, integerOnly, out mantissa, out exponent);
      if (!IsFinite(majorStep) || majorStep <= 0.0)
      {
        return RulerTickLayout.Invalid;
      }

      subdivisions = ComputeSubdivisions(majorStep, mantissa, screenPixelsPerUnit, integerOnly, out midTickIndex);
      return new RulerTickLayout(majorStep, mantissa, exponent, subdivisions, midTickIndex);
    }

    public static string[] GetCandidateLabels(double minUnit, double maxUnit, double majorStep, int mantissa, int exponent)
    {
      long firstIndex;
      long lastIndex;
      long[] indices;
      List<string> labels;

      if (!IsFinite(minUnit) || !IsFinite(maxUnit) || !IsFinite(majorStep) || majorStep <= 0.0)
      {
        return new string[0];
      }

      if (minUnit > maxUnit)
      {
        double temp = minUnit;
        minUnit = maxUnit;
        maxUnit = temp;
      }

      if (!TryComputeIndexBounds(minUnit, maxUnit, majorStep, out firstIndex, out lastIndex))
      {
        return new string[0];
      }

      indices = new long[]
      {
        firstIndex > long.MinValue ? firstIndex - 1 : firstIndex,
        firstIndex,
        firstIndex < long.MaxValue ? firstIndex + 1 : firstIndex,
        lastIndex > long.MinValue ? lastIndex - 1 : lastIndex,
        lastIndex,
        lastIndex < long.MaxValue ? lastIndex + 1 : lastIndex
      };

      labels = new List<string>(indices.Length);
      for (int i = 0; i < indices.Length; i++)
      {
        string text = FormatTickLabel(indices[i], mantissa, exponent);
        if (!string.IsNullOrEmpty(text) && !labels.Contains(text))
        {
          labels.Add(text);
        }
      }

      return labels.ToArray();
    }

    public static string FormatTickLabel(long majorIndex, int mantissa, int exponent)
    {
      int decimals;
      double step;
      double rawValue;
      double value;
      string format;

      step = mantissa * Math.Pow(10.0, exponent);
      rawValue = majorIndex * step;
      if (!IsFinite(rawValue))
      {
        return string.Empty;
      }

      decimals = exponent < 0 ? -exponent : 0;
      value = Math.Round(rawValue, Math.Min(decimals, 15), MidpointRounding.AwayFromZero);
      if (value == 0.0)
      {
        value = 0.0;
      }

      format = decimals > 0
        ? "0." + new string('#', Math.Min(decimals, 10))
        : "0";

      return value.ToString(format, CultureInfo.InvariantCulture);
    }

    public static bool TryGetTickIndexRange(double minUnit, double maxUnit, double majorStep, out long firstIndex, out long lastIndex)
    {
      firstIndex = 0;
      lastIndex = -1;

      if (!IsFinite(minUnit) || !IsFinite(maxUnit) || !IsFinite(majorStep) || majorStep <= 0.0)
      {
        return false;
      }

      if (minUnit > maxUnit)
      {
        double temp = minUnit;
        minUnit = maxUnit;
        maxUnit = temp;
      }

      if (!TryComputeIndexBounds(minUnit, maxUnit, majorStep, out firstIndex, out lastIndex))
      {
        return false;
      }

      if (lastIndex < firstIndex || (lastIndex - firstIndex) > MaxMajorTickCount)
      {
        firstIndex = 0;
        lastIndex = -1;
        return false;
      }

      return true;
    }

    private static bool TryComputeIndexBounds(double minUnit, double maxUnit, double majorStep, out long firstIndex, out long lastIndex)
    {
      double firstDouble;
      double lastDouble;

      firstIndex = 0;
      lastIndex = 0;

      firstDouble = Math.Floor(minUnit / majorStep);
      lastDouble = Math.Ceiling(maxUnit / majorStep);

      if (!IsFinite(firstDouble) || !IsFinite(lastDouble))
      {
        return false;
      }

      if (firstDouble < -MaxSafeIndexMagnitude || lastDouble > MaxSafeIndexMagnitude)
      {
        return false;
      }

      firstIndex = (long)firstDouble;
      lastIndex = (long)lastDouble;
      return true;
    }
  }
}
