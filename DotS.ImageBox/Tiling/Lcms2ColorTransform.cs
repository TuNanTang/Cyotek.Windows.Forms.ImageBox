using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace DotS
{
  internal enum Lcms2CreateStatus
  {
    UnavailableOrFailed = 0,

    Created = 1,

    SkippedIdentity = 2
  }

  internal enum Lcms2AlphaMode
  {
    None = 0,

    Straight8 = 1,

    Straight16 = 2
  }

  internal struct Lcms2PixelFormatInfo
  {
    internal readonly uint LcmsInputFormat;

    internal readonly uint ExpectedColorSpace;

    internal readonly int BytesPerPixel;

    internal readonly Lcms2AlphaMode AlphaMode;

    internal readonly int AlphaOffset;

    internal readonly bool IsBgrOrder;

    internal Lcms2PixelFormatInfo(
      uint lcmsInputFormat,
      uint expectedColorSpace,
      int bytesPerPixel,
      Lcms2AlphaMode alphaMode,
      int alphaOffset,
      bool isBgrOrder)
    {
      this.LcmsInputFormat = lcmsInputFormat;
      this.ExpectedColorSpace = expectedColorSpace;
      this.BytesPerPixel = bytesPerPixel;
      this.AlphaMode = alphaMode;
      this.AlphaOffset = alphaOffset;
      this.IsBgrOrder = isBgrOrder;
    }
  }

  /// <summary>
  /// Single-thread-owned Little CMS 2 color transform wrapper.
  /// Manages <c>cmsContext</c> and <c>cmsHTRANSFORM</c> lifetime with reverse-order disposal.
  /// </summary>
  internal sealed class Lcms2ColorTransform : IDisposable
  {
    private static readonly Guid PixelFormat40bppCmykAlpha = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc92c");

    private static readonly Guid PixelFormat32bppCmyk = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc91c");

    private static readonly Guid PixelFormat80bppCmykAlpha = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc92d");

    private static readonly Guid PixelFormat64bppCmyk = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc91f");

    private static readonly Guid PixelFormat24bppBgr = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc90c");

    private static readonly Guid PixelFormat24bppRgb = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc90d");

    private static readonly Guid PixelFormat32bppBgr = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc90e");

    private static readonly Guid PixelFormat32bppBgra = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc90f");

    private static readonly Guid PixelFormat32bppRgba = new Guid("f5c7ad2d-6a8d-43dd-a7a8-a29935261ae9");

    private static readonly Guid PixelFormat8bppGray = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc908");

    private static readonly Guid PixelFormat16bppGray = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc90b");

    // 8 interior chromatic and neutral probe pixels (r, g, b) avoiding gamut-boundary clipping on wide-gamut profiles.
    private static readonly byte[] IdentityProbeRgb = new byte[]
    {
      192, 64, 64,
      64, 192, 64,
      64, 64, 192,
      192, 192, 64,
      64, 192, 192,
      192, 64, 192,
      32, 32, 32,
      128, 128, 128
    };

    private const int IdentityProbeCount = 8;

    private readonly Lcms2PixelFormatInfo _format;

    private IntPtr _hContext;

    private IntPtr _hTransform;

    private Lcms2ColorTransform(IntPtr hContext, IntPtr hTransform, Lcms2PixelFormatInfo format)
    {
      _hContext = hContext;
      _hTransform = hTransform;
      _format = format;
    }

    ~Lcms2ColorTransform()
    {
      this.Dispose(false);
    }

    internal Lcms2PixelFormatInfo Format
    {
      get { return _format; }
    }

    internal static bool IsCmykPixelFormat(Guid pixelFormat)
    {
      return pixelFormat == PixelFormat40bppCmykAlpha
        || pixelFormat == PixelFormat32bppCmyk
        || pixelFormat == PixelFormat80bppCmykAlpha
        || pixelFormat == PixelFormat64bppCmyk;
    }

    internal static bool TryMapPixelFormat(Guid pixelFormat, bool invertCmyk, out Lcms2PixelFormatInfo info)
    {
      if (pixelFormat == PixelFormat40bppCmykAlpha)
      {
        info = new Lcms2PixelFormatInfo(Lcms2Native.TypeCmyka8, Lcms2Native.SigCmykData, 5, Lcms2AlphaMode.Straight8, 4, false);
        return true;
      }

      if (pixelFormat == PixelFormat32bppCmyk)
      {
        uint lcmsFmt = invertCmyk ? Lcms2Native.TypeCmyk8Rev : Lcms2Native.TypeCmyk8;
        info = new Lcms2PixelFormatInfo(lcmsFmt, Lcms2Native.SigCmykData, 4, Lcms2AlphaMode.None, 0, false);
        return true;
      }

      if (pixelFormat == PixelFormat80bppCmykAlpha)
      {
        info = new Lcms2PixelFormatInfo(Lcms2Native.TypeCmyka16, Lcms2Native.SigCmykData, 10, Lcms2AlphaMode.Straight16, 8, false);
        return true;
      }

      if (pixelFormat == PixelFormat64bppCmyk)
      {
        info = new Lcms2PixelFormatInfo(Lcms2Native.TypeCmyk16, Lcms2Native.SigCmykData, 8, Lcms2AlphaMode.None, 0, false);
        return true;
      }

      if (pixelFormat == PixelFormat24bppBgr)
      {
        info = new Lcms2PixelFormatInfo(Lcms2Native.TypeBgr8, Lcms2Native.SigRgbData, 3, Lcms2AlphaMode.None, 0, true);
        return true;
      }

      if (pixelFormat == PixelFormat24bppRgb)
      {
        info = new Lcms2PixelFormatInfo(Lcms2Native.TypeRgb8, Lcms2Native.SigRgbData, 3, Lcms2AlphaMode.None, 0, false);
        return true;
      }

      if (pixelFormat == PixelFormat32bppBgr)
      {
        info = new Lcms2PixelFormatInfo(Lcms2Native.TypeBgra8, Lcms2Native.SigRgbData, 4, Lcms2AlphaMode.None, 0, true);
        return true;
      }

      if (pixelFormat == PixelFormat32bppBgra)
      {
        info = new Lcms2PixelFormatInfo(Lcms2Native.TypeBgra8, Lcms2Native.SigRgbData, 4, Lcms2AlphaMode.Straight8, 3, true);
        return true;
      }

      if (pixelFormat == PixelFormat32bppRgba)
      {
        info = new Lcms2PixelFormatInfo(Lcms2Native.TypeRgba8, Lcms2Native.SigRgbData, 4, Lcms2AlphaMode.Straight8, 3, false);
        return true;
      }

      if (pixelFormat == PixelFormat8bppGray)
      {
        info = new Lcms2PixelFormatInfo(Lcms2Native.TypeGray8, Lcms2Native.SigGrayData, 1, Lcms2AlphaMode.None, 0, false);
        return true;
      }

      if (pixelFormat == PixelFormat16bppGray)
      {
        info = new Lcms2PixelFormatInfo(Lcms2Native.TypeGray16, Lcms2Native.SigGrayData, 2, Lcms2AlphaMode.None, 0, false);
        return true;
      }

      info = new Lcms2PixelFormatInfo();
      return false;
    }

    internal static Lcms2CreateStatus TryCreate(
      Guid sourcePixelFormat,
      bool invertCmyk,
      byte[] sourceProfileBytes,
      ColorManagementOptions options,
      out Lcms2ColorTransform transform)
    {
      transform = null;

      if (sourceProfileBytes == null || sourceProfileBytes.Length == 0 || sourceProfileBytes.Length > ColorManagementOptions.MaxIccProfileBytes)
      {
        return Lcms2CreateStatus.UnavailableOrFailed;
      }

      Lcms2PixelFormatInfo fmtInfo;
      if (!TryMapPixelFormat(sourcePixelFormat, invertCmyk, out fmtInfo))
      {
        return Lcms2CreateStatus.UnavailableOrFailed;
      }

      if (!Lcms2Native.EnsureLoaded())
      {
        return Lcms2CreateStatus.UnavailableOrFailed;
      }

      ColorManagementOptions effectiveOptions = options ?? new ColorManagementOptions();
      byte[] destProfileBytes = effectiveOptions.GetDestinationProfileBytesInternal();
      if (destProfileBytes != null && destProfileBytes.Length == 0)
      {
        destProfileBytes = null;
      }

      IntPtr hContext = IntPtr.Zero;
      IntPtr hSrc = IntPtr.Zero;
      IntPtr hDst = IntPtr.Zero;
      IntPtr hTransform = IntPtr.Zero;
      GCHandle srcHandle = new GCHandle();
      GCHandle dstHandle = new GCHandle();
      bool srcPinned = false;
      bool dstPinned = false;
      bool retained = false;

      try
      {
        hContext = Lcms2Native.cmsCreateContext(IntPtr.Zero, IntPtr.Zero);
        if (hContext == IntPtr.Zero)
        {
          return Lcms2CreateStatus.UnavailableOrFailed;
        }

        srcHandle = GCHandle.Alloc(sourceProfileBytes, GCHandleType.Pinned);
        srcPinned = true;
        hSrc = Lcms2Native.cmsOpenProfileFromMemTHR(hContext, srcHandle.AddrOfPinnedObject(), (uint)sourceProfileBytes.Length);
        if (hSrc == IntPtr.Zero || Lcms2Native.cmsGetColorSpace(hSrc) != fmtInfo.ExpectedColorSpace)
        {
          return Lcms2CreateStatus.UnavailableOrFailed;
        }

        if (destProfileBytes != null)
        {
          dstHandle = GCHandle.Alloc(destProfileBytes, GCHandleType.Pinned);
          dstPinned = true;
          hDst = Lcms2Native.cmsOpenProfileFromMemTHR(hContext, dstHandle.AddrOfPinnedObject(), (uint)destProfileBytes.Length);
          if (hDst == IntPtr.Zero || Lcms2Native.cmsGetColorSpace(hDst) != Lcms2Native.SigRgbData)
          {
            return Lcms2CreateStatus.UnavailableOrFailed;
          }
        }
        else
        {
          hDst = Lcms2Native.cmsCreate_sRGBProfileTHR(hContext);
          if (hDst == IntPtr.Zero)
          {
            return Lcms2CreateStatus.UnavailableOrFailed;
          }
        }

        uint intent = ResolveIntent(effectiveOptions.RenderingIntent, hSrc);
        uint flags = Lcms2Native.FlagsHighResPrecalc
          | (effectiveOptions.UseBlackPointCompensation ? Lcms2Native.FlagsBlackPointCompensation : 0U);

        hTransform = Lcms2Native.cmsCreateTransformTHR(
          hContext,
          hSrc,
          fmtInfo.LcmsInputFormat,
          hDst,
          Lcms2Native.TypeBgra8,
          intent,
          flags);

        if (hTransform == IntPtr.Zero)
        {
          return Lcms2CreateStatus.UnavailableOrFailed;
        }

        if (fmtInfo.ExpectedColorSpace == Lcms2Native.SigRgbData && destProfileBytes == null)
        {
          if (IsIdentityRgbTransform(hTransform, fmtInfo))
          {
            return Lcms2CreateStatus.SkippedIdentity;
          }
        }

        transform = new Lcms2ColorTransform(hContext, hTransform, fmtInfo);
        retained = true;
        return Lcms2CreateStatus.Created;
      }
      catch (ExternalException)
      {
        return Lcms2CreateStatus.UnavailableOrFailed;
      }
      finally
      {
        // Strictly close profiles before freeing pinned profile byte arrays.
        if (hSrc != IntPtr.Zero)
        {
          Lcms2Native.cmsCloseProfile(hSrc);
        }

        if (hDst != IntPtr.Zero)
        {
          Lcms2Native.cmsCloseProfile(hDst);
        }

        if (srcPinned)
        {
          srcHandle.Free();
        }

        if (dstPinned)
        {
          dstHandle.Free();
        }

        if (!retained)
        {
          if (hTransform != IntPtr.Zero)
          {
            Lcms2Native.cmsDeleteTransform(hTransform);
          }

          if (hContext != IntPtr.Zero)
          {
            Lcms2Native.cmsDeleteContext(hContext);
          }
        }
      }
    }

    internal void Transform(byte[] inputBuffer, byte[] outputBuffer, int pixelCount)
    {
      if (_hTransform == IntPtr.Zero)
      {
        throw new ObjectDisposedException("Lcms2ColorTransform");
      }

      if (inputBuffer == null)
      {
        throw new ArgumentNullException("inputBuffer");
      }

      if (outputBuffer == null)
      {
        throw new ArgumentNullException("outputBuffer");
      }

      if (pixelCount < 0)
      {
        throw new ArgumentOutOfRangeException("pixelCount", pixelCount, "pixelCount cannot be negative.");
      }

      if (pixelCount == 0)
      {
        return;
      }

      long requiredInputBytes = (long)pixelCount * _format.BytesPerPixel;
      if (requiredInputBytes > inputBuffer.Length)
      {
        throw new ArgumentException("inputBuffer is smaller than required for pixelCount.", "inputBuffer");
      }

      long requiredOutputBytes = (long)pixelCount * 4L;
      if (requiredOutputBytes > outputBuffer.Length)
      {
        throw new ArgumentException("outputBuffer is smaller than required for pixelCount.", "outputBuffer");
      }

      Lcms2Native.cmsDoTransform(_hTransform, inputBuffer, outputBuffer, (uint)pixelCount);
    }

    public void Dispose()
    {
      this.Dispose(true);
      GC.SuppressFinalize(this);
    }

    private void Dispose(bool disposing)
    {
      IntPtr hTransform = Interlocked.Exchange(ref _hTransform, IntPtr.Zero);
      if (hTransform != IntPtr.Zero)
      {
        Lcms2Native.cmsDeleteTransform(hTransform);
      }

      IntPtr hContext = Interlocked.Exchange(ref _hContext, IntPtr.Zero);
      if (hContext != IntPtr.Zero)
      {
        Lcms2Native.cmsDeleteContext(hContext);
      }
    }

    private static uint ResolveIntent(ColorRenderingIntent renderingIntent, IntPtr hSrc)
    {
      switch (renderingIntent)
      {
        case ColorRenderingIntent.ProfileDefault:
          uint headerIntent = Lcms2Native.cmsGetHeaderRenderingIntent(hSrc);
          return headerIntent <= Lcms2Native.IntentAbsoluteColorimetric ? headerIntent : Lcms2Native.IntentPerceptual;

        case ColorRenderingIntent.Perceptual:
          return Lcms2Native.IntentPerceptual;

        case ColorRenderingIntent.RelativeColorimetric:
          return Lcms2Native.IntentRelativeColorimetric;

        case ColorRenderingIntent.Saturation:
          return Lcms2Native.IntentSaturation;

        case ColorRenderingIntent.AbsoluteColorimetric:
          return Lcms2Native.IntentAbsoluteColorimetric;

        default:
          return Lcms2Native.IntentRelativeColorimetric;
      }
    }

    private static bool IsIdentityRgbTransform(IntPtr hTransform, Lcms2PixelFormatInfo fmtInfo)
    {
      int bpp = fmtInfo.BytesPerPixel;
      byte[] probeIn = new byte[IdentityProbeCount * bpp];
      byte[] probeOut = new byte[IdentityProbeCount * 4];

      for (int i = 0; i < IdentityProbeCount; i++)
      {
        int rgbOff = i * 3;
        byte r = IdentityProbeRgb[rgbOff];
        byte g = IdentityProbeRgb[rgbOff + 1];
        byte b = IdentityProbeRgb[rgbOff + 2];

        int inOff = i * bpp;
        if (fmtInfo.IsBgrOrder)
        {
          probeIn[inOff] = b;
          probeIn[inOff + 1] = g;
          probeIn[inOff + 2] = r;
        }
        else
        {
          probeIn[inOff] = r;
          probeIn[inOff + 1] = g;
          probeIn[inOff + 2] = b;
        }

        if (bpp == 4)
        {
          probeIn[inOff + 3] = 255;
        }
      }

      Lcms2Native.cmsDoTransform(hTransform, probeIn, probeOut, (uint)IdentityProbeCount);

      for (int i = 0; i < IdentityProbeCount; i++)
      {
        int rgbOff = i * 3;
        int r = IdentityProbeRgb[rgbOff];
        int g = IdentityProbeRgb[rgbOff + 1];
        int b = IdentityProbeRgb[rgbOff + 2];

        int outOff = i * 4;
        int outB = probeOut[outOff];
        int outG = probeOut[outOff + 1];
        int outR = probeOut[outOff + 2];

        if (Math.Abs(outR - r) > 1 || Math.Abs(outG - g) > 1 || Math.Abs(outB - b) > 1)
        {
          return false;
        }
      }

      return true;
    }
  }
}
