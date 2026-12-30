using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using Xunit;
using DotsImageBox = DotS.ImageBox;

namespace DotS.Tests
{
  public class Lcms2ColorManagementTests
  {
    private static readonly Guid PixelFormat40bppCmykAlpha = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc92c");

    private static readonly Guid PixelFormat32bppCmyk = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc91c");

    private static readonly Guid PixelFormat80bppCmykAlpha = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc92d");

    private static readonly Guid PixelFormat24bppBgr = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc90c");

    private static readonly Guid PixelFormat24bppRgb = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc90d");

    private static readonly Guid PixelFormat32bppBgra = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc90f");

    private static readonly Guid PixelFormat32bppRgba = new Guid("f5c7ad2d-6a8d-43dd-a7a8-a29935261ae9");

    private static string ResolveTestFilePath(string fileName)
    {
      string dir = AppDomain.CurrentDomain.BaseDirectory;
      for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
      {
        string candidate = Path.Combine(Path.Combine(dir, "TestFiles"), fileName);
        if (File.Exists(candidate))
        {
          return candidate;
        }

        dir = Path.GetDirectoryName(dir);
      }

      throw new FileNotFoundException("Could not locate TestFiles\\" + fileName);
    }

    private static void RunOnStaThread(Action action)
    {
      Exception captured = null;
      Thread thread = new Thread(() =>
      {
        try
        {
          action();
        }
        catch (Exception ex)
        {
          captured = ex;
        }
      });

      thread.SetApartmentState(ApartmentState.STA);
      thread.IsBackground = true;
      thread.Start();
      if (!thread.Join(130000))
      {
        throw new TimeoutException("STA test thread did not complete within 130000 ms.");
      }

      if (captured != null)
      {
        ExceptionDispatchInfo.Capture(captured).Throw();
      }
    }

    [Fact]
    public void Lcms2Native_EnsureLoaded_Succeeds()
    {
      Assert.True(Lcms2Native.EnsureLoaded(), "Expected dots_lcms2.dll to load cleanly. Error: " + Lcms2Native.LastLoadError);
    }

    [Fact]
    public void Lcms2ColorTransform_BasicCmykSwatches_HaveExpectedChannelOrder()
    {
      byte[] cmykIcc = ExtractEmbeddedIccFromFile(ResolveTestFilePath("cmyk-blue.tif"));
      Assert.NotNull(cmykIcc);
      Assert.True(cmykIcc.Length > 128);

      Lcms2ColorTransform transform;
      Lcms2CreateStatus status = Lcms2ColorTransform.TryCreate(
        PixelFormat32bppCmyk,
        false,
        cmykIcc,
        new ColorManagementOptions(),
        out transform);

      Assert.Equal(Lcms2CreateStatus.Created, status);
      Assert.NotNull(transform);

      using (transform)
      {
        // 5 swatches: Cyan, Magenta, Yellow, Black, White
        byte[] input = new byte[]
        {
          255, 0, 0, 0,
          0, 255, 0, 0,
          0, 0, 255, 0,
          0, 0, 0, 255,
          0, 0, 0, 0
        };
        byte[] output = new byte[5 * 4];
        transform.Transform(input, output, 5);

        // BGRA layout: [0]=B, [1]=G, [2]=R
        // Pure Cyan -> low R, high G/B
        Assert.True(output[2] < 40 && output[1] > 120 && output[0] > 180,
          string.Format("Cyan swatch unexpected RGB=({0},{1},{2})", output[2], output[1], output[0]));
        // Pure Magenta -> high R, low G
        Assert.True(output[6] > 180 && output[5] < 60,
          string.Format("Magenta swatch unexpected RGB=({0},{1},{2})", output[6], output[5], output[4]));
        // Pure Yellow -> high R/G, low B
        Assert.True(output[10] > 220 && output[9] > 200 && output[8] < 40,
          string.Format("Yellow swatch unexpected RGB=({0},{1},{2})", output[10], output[9], output[8]));
        // Pure Black -> dark
        Assert.True(output[14] < 60 && output[13] < 60 && output[12] < 60,
          string.Format("Black swatch unexpected RGB=({0},{1},{2})", output[14], output[13], output[12]));
        // Pure White -> bright white
        Assert.True(output[18] > 245 && output[17] > 245 && output[16] > 245,
          string.Format("White swatch unexpected RGB=({0},{1},{2})", output[18], output[17], output[16]));
      }
    }

    [Fact]
    public void WicTiledImageDecoder_CmykBlueTif_RendersExpectedColorTransparencyAndStrides()
    {
      string path = ResolveTestFilePath("cmyk-blue.tif");
      WicTiledImageDecoder decoder;
      Assert.True(WicTiledImageDecoder.TryOpen(path, out decoder));
      using (decoder)
      {
        Assert.True(decoder.Metadata.UsedColorManagement);
        Assert.True(decoder.UsedLcms2);
        Assert.Equal(new Size(500, 500), decoder.Metadata.ImageSize);
        Assert.Equal(300F, decoder.Metadata.DpiX);
        Assert.Equal(300F, decoder.Metadata.DpiY);

        int compactStride = 500 * 4;
        byte[] full = new byte[compactStride * 500];
        decoder.CopyRowsPbgra32(0, 500, full, compactStride);

        // Verify exact opaque/transparent pixel counts and target Photoshop #1C4A9E (28, 74, 158) on every opaque pixel
        int opaqueCount = 0;
        int transparentCount = 0;
        byte sampleR = 0, sampleG = 0, sampleB = 0;
        for (int off = 0; off < full.Length; off += 4)
        {
          byte a = full[off + 3];
          if (a == 0)
          {
            Assert.Equal(0, full[off]);
            Assert.Equal(0, full[off + 1]);
            Assert.Equal(0, full[off + 2]);
            transparentCount++;
          }
          else
          {
            Assert.Equal(255, a);
            byte b = full[off];
            byte g = full[off + 1];
            byte r = full[off + 2];
            if (opaqueCount == 0)
            {
              sampleR = r;
              sampleG = g;
              sampleB = b;
            }

            Assert.True(Math.Abs(r - 28) <= 4 && Math.Abs(g - 74) <= 4 && Math.Abs(b - 158) <= 4,
              string.Format("Expected ~#1C4A9E (28,74,158), actual RGB=({0},{1},{2})", r, g, b));
            Assert.True(r < 40, "Must not match legacy uncorrected #444C8C (R=68).");
            opaqueCount++;
          }
        }

        Assert.Equal(33024, opaqueCount);
        Assert.Equal(216976, transparentCount);
        Assert.True(sampleB > 150 && sampleR < 40);

        // Non-compact stride + cross-slice row counts (1, 63, 64, 65)
        int paddedStride = compactStride + 17;
        int[] rowCounts = new int[] { 1, 63, 64, 65 };
        for (int rcIndex = 0; rcIndex < rowCounts.Length; rcIndex++)
        {
          int rc = rowCounts[rcIndex];
          byte[] padded = new byte[paddedStride * rc];
          for (int i = 0; i < padded.Length; i++)
          {
            padded[i] = 0xA5;
          }

          int startY = 200;
          decoder.CopyRowsPbgra32(startY, rc, padded, paddedStride);

          for (int row = 0; row < rc; row++)
          {
            int expectedRowOff = (startY + row) * compactStride;
            int actualRowOff = row * paddedStride;
            for (int col = 0; col < compactStride; col++)
            {
              Assert.Equal(full[expectedRowOff + col], padded[actualRowOff + col]);
            }

            for (int pad = compactStride; pad < paddedStride; pad++)
            {
              Assert.Equal(0xA5, padded[actualRowOff + pad]);
            }
          }
        }
      }
    }

    [Fact]
    public void Lcms2ColorTransform_IdentityProbe_SkipsSrgbAndRetainsDisplayP3AndAdobeRgb()
    {
      byte[] srgbIcc = BuildMinimalRgbIccProfile(
        0.4360747, 0.2225045, 0.0139322,
        0.3850649, 0.7168786, 0.0971045,
        0.1430804, 0.0606169, 0.7141733,
        true);

      byte[] displayP3Icc = BuildMinimalRgbIccProfile(
        0.515121, 0.241196, -0.001053,
        0.291977, 0.692245, 0.041885,
        0.157104, 0.066574, 0.784073,
        true);

      byte[] adobeRgbIcc = BuildMinimalRgbIccProfile(
        0.6097559, 0.3111242, 0.0194811,
        0.2052401, 0.6256560, 0.0608902,
        0.1492240, 0.0632197, 0.7448387,
        false);

      // All 4 RGB/BGR channel layouts with sRGB ICC must skip as identity
      Guid[] rgbFormats = new Guid[]
      {
        PixelFormat24bppRgb,
        PixelFormat24bppBgr,
        PixelFormat32bppBgra,
        PixelFormat32bppRgba
      };

      for (int i = 0; i < rgbFormats.Length; i++)
      {
        Lcms2ColorTransform skipped;
        Lcms2CreateStatus status = Lcms2ColorTransform.TryCreate(
          rgbFormats[i],
          false,
          srgbIcc,
          new ColorManagementOptions(),
          out skipped);

        Assert.Equal(Lcms2CreateStatus.SkippedIdentity, status);
        Assert.Null(skipped);
      }

      // Display P3 (identical sRGB TRC + D65 white point) MUST NOT be skipped as identity
      Lcms2ColorTransform p3Transform;
      Lcms2CreateStatus p3Status = Lcms2ColorTransform.TryCreate(
        PixelFormat24bppBgr,
        false,
        displayP3Icc,
        new ColorManagementOptions(),
        out p3Transform);
      Assert.Equal(Lcms2CreateStatus.Created, p3Status);
      Assert.NotNull(p3Transform);
      p3Transform.Dispose();

      // Adobe RGB MUST NOT be skipped as identity
      Lcms2ColorTransform adobeTransform;
      Lcms2CreateStatus adobeStatus = Lcms2ColorTransform.TryCreate(
        PixelFormat24bppBgr,
        false,
        adobeRgbIcc,
        new ColorManagementOptions(),
        out adobeTransform);
      Assert.Equal(Lcms2CreateStatus.Created, adobeStatus);
      Assert.NotNull(adobeTransform);
      adobeTransform.Dispose();

      // sRGB source with custom non-sRGB destination ICC MUST NOT be skipped
      ColorManagementOptions customDest = new ColorManagementOptions();
      customDest.SetDestinationProfileBytes(displayP3Icc);
      Lcms2ColorTransform customTransform;
      Lcms2CreateStatus customStatus = Lcms2ColorTransform.TryCreate(
        PixelFormat24bppBgr,
        false,
        srgbIcc,
        customDest,
        out customTransform);
      Assert.Equal(Lcms2CreateStatus.Created, customStatus);
      Assert.NotNull(customTransform);
      customTransform.Dispose();
    }

    [Fact]
    public void TiledImageController_SmallImageRouting_CoversSrgbDisplayP3CmykJpegAndAnimatedGif()
    {
      byte[] srgbIcc = BuildMinimalRgbIccProfile(
        0.4360747, 0.2225045, 0.0139322,
        0.3850649, 0.7168786, 0.0971045,
        0.1430804, 0.0606169, 0.7141733,
        true);

      byte[] displayP3Icc = BuildMinimalRgbIccProfile(
        0.515121, 0.241196, -0.001053,
        0.291977, 0.692245, 0.041885,
        0.157104, 0.066574, 0.784073,
        true);

      byte[] cmykIcc = ExtractEmbeddedIccFromFile(ResolveTestFilePath("cmyk-blue.tif"));

      string tempDir = Path.Combine(Path.GetTempPath(), "dots_lcms2_tests_" + Guid.NewGuid().ToString("N"));
      Directory.CreateDirectory(tempDir);

      try
      {
        string srgbPng = Path.Combine(tempDir, "small_srgb.png");
        string p3Png = Path.Combine(tempDir, "small_p3.png");
        string cmykJpg = Path.Combine(tempDir, "small_cmyk.jpg");
        string animGif = Path.Combine(tempDir, "anim.gif");

        WriteWicEncodedImage(srgbPng, GuidContainerFormatPng, PixelFormat24bppBgr, 16, 16, CreateSolidRgb24(16, 16, 192, 64, 64, true), srgbIcc);
        WriteWicEncodedImage(p3Png, GuidContainerFormatPng, PixelFormat24bppBgr, 16, 16, CreateSolidRgb24(16, 16, 192, 64, 64, true), displayP3Icc);
        WriteWicEncodedImage(cmykJpg, GuidContainerFormatJpeg, PixelFormat32bppCmyk, 16, 16, CreateSolidCmyk32(16, 16, 234, 189, 0, 0), cmykIcc);
        WriteTwoFrameAnimatedGif(animGif);

        RunOnStaThread(() =>
        {
          using (DotsImageBox imageBox = new DotsImageBox())
          using (TiledImageController controller = new TiledImageController(imageBox))
          {
            // 1. Small sRGB PNG -> skips lcms2, uses GDI+ fast path
            TiledImageLoadResult srgbResult = controller.LoadFile(srgbPng);
            Assert.Equal(TiledImageLoadMode.Direct, srgbResult.Mode);
            Assert.False(srgbResult.UsedColorManagement);
            Assert.False(srgbResult.UsedWicFallback);
            Assert.False(controller.Metadata.UsedColorManagement);

            // 2. Small Display P3 PNG with PreferColorManagedDirectLoad = true -> WIC + lcms2
            controller.Options.PreferColorManagedDirectLoad = true;
            TiledImageLoadResult p3Result = controller.LoadFile(p3Png);
            Assert.Equal(TiledImageLoadMode.Direct, p3Result.Mode);
            Assert.True(p3Result.UsedColorManagement);
            Assert.True(p3Result.UsedWicFallback);
            Assert.True(controller.Metadata.UsedColorManagement);

            // 3. Small Display P3 PNG with PreferColorManagedDirectLoad = false -> GDI+ and consistent UsedColorManagement == false
            controller.Options.PreferColorManagedDirectLoad = false;
            TiledImageLoadResult p3GdiResult = controller.LoadFile(p3Png);
            Assert.Equal(TiledImageLoadMode.Direct, p3GdiResult.Mode);
            Assert.False(p3GdiResult.UsedColorManagement);
            Assert.False(p3GdiResult.UsedWicFallback);
            Assert.False(controller.Metadata.UsedColorManagement);

            // 4. Small Photoshop-style APP14 CMYK JPEG -> WIC + lcms2, accurate blue (not inverted negative!)
            controller.Options.PreferColorManagedDirectLoad = true;
            TiledImageLoadResult cmykJpgResult = controller.LoadFile(cmykJpg);
            Assert.Equal(TiledImageLoadMode.Direct, cmykJpgResult.Mode);
            Assert.True(cmykJpgResult.UsedColorManagement);
            Assert.True(cmykJpgResult.UsedWicFallback);
            Bitmap jpgBitmap = imageBox.InnerImageBox.Image as Bitmap;
            Assert.NotNull(jpgBitmap);
            Color px = jpgBitmap.GetPixel(8, 8);
            Assert.True(Math.Abs(px.R - 28) <= 8 && Math.Abs(px.G - 74) <= 8 && Math.Abs(px.B - 158) <= 8,
              string.Format("CMYK JPEG expected ~#1C4A9E (28,74,158), actual RGB=({0},{1},{2})", px.R, px.G, px.B));

            // 5. Animated GIF -> preserves frame count > 1 via GDI+ even when PreferColorManagedDirectLoad = true
            TiledImageLoadResult gifResult = controller.LoadFile(animGif);
            Assert.Equal(TiledImageLoadMode.Direct, gifResult.Mode);
            Assert.False(gifResult.UsedWicFallback);
            Assert.NotNull(imageBox.InnerImageBox.Image);
            Assert.True(imageBox.InnerImageBox.Image.GetFrameCount(FrameDimension.Time) > 1);
          }
        });
      }
      finally
      {
        try
        {
          Directory.Delete(tempDir, true);
        }
        catch (IOException)
        {
        }
      }
    }

    [Fact]
    public void WicTiledImageDecoder_AlphaPremultiply8BitAnd16Bit_MatchesExactFormula()
    {
      byte[] cmykIcc = ExtractEmbeddedIccFromFile(ResolveTestFilePath("cmyk-blue.tif"));
      string tempDir = Path.Combine(Path.GetTempPath(), "dots_lcms2_alpha_" + Guid.NewGuid().ToString("N"));
      Directory.CreateDirectory(tempDir);

      try
      {
        // Expected straight RGB for C=234, M=189, Y=0, K=0
        Lcms2ColorTransform refTransform;
        Assert.Equal(Lcms2CreateStatus.Created, Lcms2ColorTransform.TryCreate(
          PixelFormat32bppCmyk, false, cmykIcc, new ColorManagementOptions(), out refTransform));
        byte[] refOut = new byte[4];
        using (refTransform)
        {
          refTransform.Transform(new byte[] { 234, 189, 0, 0 }, refOut, 1);
        }

        byte expB = refOut[0];
        byte expG = refOut[1];
        byte expR = refOut[2];

        // 1. 40bppCMYKAlpha (A = 0, 1, 128, 254, 255) + 1 all-transparent row
        string tif8 = Path.Combine(tempDir, "cmyka8.tif");
        byte[] alphas8 = new byte[] { 0, 1, 128, 254, 255 };
        byte[] raw8 = new byte[2 * 5 * 5];
        for (int x = 0; x < 5; x++)
        {
          int off = x * 5;
          raw8[off] = 234;
          raw8[off + 1] = 189;
          raw8[off + 2] = 0;
          raw8[off + 3] = 0;
          raw8[off + 4] = alphas8[x];
        }
        // Row 1 left all-zero (all-transparent fast path)

        WriteUncompressedCmykaTiff(tif8, 5, 2, 8, raw8, cmykIcc);
        WicTiledImageDecoder dec8;
        Assert.True(WicTiledImageDecoder.TryOpen(tif8, out dec8));
        using (dec8)
        {
          Assert.True(dec8.UsedLcms2);
          byte[] out8 = new byte[2 * 5 * 4];
          dec8.CopyRowsPbgra32(0, 2, out8, 5 * 4);
          for (int x = 0; x < 5; x++)
          {
            byte a = alphas8[x];
            int off = x * 4;
            Assert.Equal(a, out8[off + 3]);
            Assert.Equal((byte)((expB * a + 127) / 255), out8[off]);
            Assert.Equal((byte)((expG * a + 127) / 255), out8[off + 1]);
            Assert.Equal((byte)((expR * a + 127) / 255), out8[off + 2]);
          }

          // Row 1 all-transparent check
          for (int i = 5 * 4; i < out8.Length; i++)
          {
            Assert.Equal(0, out8[i]);
          }
        }

        // 2. 80bppCMYKAlpha (A16 = 0, 32768, 65535)
        string tif16 = Path.Combine(tempDir, "cmyka16.tif");
        ushort[] alphas16 = new ushort[] { 0, 32768, 65535 };
        byte[] raw16 = new byte[3 * 10];
        ushort c16 = (ushort)(234 * 257);
        ushort m16 = (ushort)(189 * 257);
        for (int x = 0; x < 3; x++)
        {
          int off = x * 10;
          raw16[off] = (byte)(c16 & 0xFF);
          raw16[off + 1] = (byte)(c16 >> 8);
          raw16[off + 2] = (byte)(m16 & 0xFF);
          raw16[off + 3] = (byte)(m16 >> 8);
          raw16[off + 8] = (byte)(alphas16[x] & 0xFF);
          raw16[off + 9] = (byte)(alphas16[x] >> 8);
        }

        WriteUncompressedCmykaTiff(tif16, 3, 1, 16, raw16, cmykIcc);
        WicTiledImageDecoder dec16;
        Assert.True(WicTiledImageDecoder.TryOpen(tif16, out dec16));
        using (dec16)
        {
          Assert.True(dec16.UsedLcms2);
          byte[] out16 = new byte[3 * 4];
          dec16.CopyRowsPbgra32(0, 1, out16, 3 * 4);
          for (int x = 0; x < 3; x++)
          {
            byte a = (byte)((alphas16[x] * 255 + 32767) / 65535);
            int off = x * 4;
            Assert.Equal(a, out16[off + 3]);
            Assert.True(Math.Abs(out16[off] - ((expB * a + 127) / 255)) <= 1);
            Assert.True(Math.Abs(out16[off + 1] - ((expG * a + 127) / 255)) <= 1);
            Assert.True(Math.Abs(out16[off + 2] - ((expR * a + 127) / 255)) <= 1);
          }
        }
      }
      finally
      {
        try
        {
          Directory.Delete(tempDir, true);
        }
        catch (IOException)
        {
        }
      }
    }

    [Fact]
    public void Lcms2_SecurityBoundaries_OptionsCloning_AndIdempotentDispose()
    {
      byte[] cmykIcc = ExtractEmbeddedIccFromFile(ResolveTestFilePath("cmyk-blue.tif"));
      byte[] srgbIcc = BuildMinimalRgbIccProfile(
        0.4360747, 0.2225045, 0.0139322,
        0.3850649, 0.7168786, 0.0971045,
        0.1430804, 0.0606169, 0.7141733,
        true);

      // Malformed / truncated / mismatched colorspace ICC
      Lcms2ColorTransform bad;
      Assert.Equal(Lcms2CreateStatus.UnavailableOrFailed, Lcms2ColorTransform.TryCreate(
        PixelFormat32bppCmyk, false, new byte[] { 1, 2, 3, 4, 5 }, new ColorManagementOptions(), out bad));
      Assert.Null(bad);

      Assert.Equal(Lcms2CreateStatus.UnavailableOrFailed, Lcms2ColorTransform.TryCreate(
        PixelFormat32bppCmyk, false, srgbIcc, new ColorManagementOptions(), out bad));
      Assert.Null(bad);

      // Short input / output buffers throw ArgumentException
      Lcms2ColorTransform valid;
      Assert.Equal(Lcms2CreateStatus.Created, Lcms2ColorTransform.TryCreate(
        PixelFormat32bppCmyk, false, cmykIcc, new ColorManagementOptions(), out valid));
      Assert.Throws<ArgumentException>(() => valid.Transform(new byte[3], new byte[4], 1));
      Assert.Throws<ArgumentException>(() => valid.Transform(new byte[4], new byte[3], 1));

      // Repeated Dispose is idempotent
      valid.Dispose();
      valid.Dispose();

      // ColorManagementOptions defensive copy + empty array normalization + size guard
      ColorManagementOptions opts = new ColorManagementOptions();
      Assert.True(opts.IsDefault());
      opts.SetDestinationProfileBytes(new byte[0]);
      opts.SetDefaultCmykProfileBytes(new byte[0]);
      Assert.Null(opts.GetDestinationProfileBytes());
      Assert.Null(opts.GetDefaultCmykProfileBytes());
      Assert.True(opts.IsDefault());

      byte[] mutable = new byte[] { 10, 20, 30 };
      opts.SetDestinationProfileBytes(mutable);
      mutable[0] = 99;
      byte[] snap = opts.GetDestinationProfileBytes();
      Assert.Equal(10, snap[0]);
      snap[0] = 88;
      Assert.Equal(10, opts.GetDestinationProfileBytes()[0]);

      Assert.Throws<ArgumentOutOfRangeException>(() => opts.SetDestinationProfileBytes(new byte[ColorManagementOptions.MaxIccProfileBytes + 1]));

      // Enabled = false skips lcms2 and WIC color management
      ColorManagementOptions disabled = new ColorManagementOptions();
      disabled.Enabled = false;
      WicTiledImageDecoderFactory factory = new WicTiledImageDecoderFactory(disabled);
      disabled.Enabled = true; // Mutating caller object after factory creation must not affect factory snapshot

      ITiledImageDecoder opened;
      Assert.True(factory.TryOpen(ResolveTestFilePath("cmyk-blue.tif"), out opened));
      using (opened)
      {
        Assert.False(opened.Metadata.UsedColorManagement);
      }
    }

    #region Test Helpers (Synthetic ICC v2 + WIC Encoding + Animated GIF)

    private static readonly Guid ClsidWicImagingFactory = new Guid("cacaf262-9370-4615-a13b-9f5539da4c0a");

    private static readonly Guid GuidContainerFormatPng = new Guid("1b7cfaf4-713f-473c-bbcd-6137425faeaf");

    private static readonly Guid GuidContainerFormatJpeg = new Guid("19e4a5aa-5662-4fc5-a0c0-1758028e1057");

    private static readonly Guid GuidContainerFormatTiff = new Guid("163bcc30-e2e9-4f0b-961d-a3e9fdb788a3");

    private static byte[] CreateSolidRgb24(int width, int height, byte r, byte g, byte b, bool bgrOrder)
    {
      byte[] data = new byte[width * height * 3];
      for (int i = 0; i < data.Length; i += 3)
      {
        data[i] = bgrOrder ? b : r;
        data[i + 1] = g;
        data[i + 2] = bgrOrder ? r : b;
      }

      return data;
    }

    private static byte[] CreateSolidCmyk32(int width, int height, byte c, byte m, byte y, byte k)
    {
      byte[] data = new byte[width * height * 4];
      for (int i = 0; i < data.Length; i += 4)
      {
        data[i] = c;
        data[i + 1] = m;
        data[i + 2] = y;
        data[i + 3] = k;
      }

      return data;
    }

    private static void WriteUncompressedCmykaTiff(string path, int width, int height, ushort bitsPerSample, byte[] pixels, byte[] iccBytes)
    {
      // Minimal little-endian baseline TIFF with 5-channel CMYKA (Photometric=5, SamplesPerPixel=5, ExtraSamples=1, ICC tag 34675).
      using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
      using (BinaryWriter bw = new BinaryWriter(fs))
      {
        const int entryCount = 11;
        int ifdOffset = 8;
        int afterIfd = ifdOffset + 2 + (entryCount * 12) + 4;
        int bpsOffset = afterIfd; // 5 * 2 = 10 bytes
        int iccOffset = bpsOffset + 12; // 4-byte aligned
        int pixelOffset = (iccOffset + iccBytes.Length + 3) & ~3;

        bw.Write((byte)'I');
        bw.Write((byte)'I');
        bw.Write((ushort)42);
        bw.Write((uint)ifdOffset);

        bw.Write((ushort)entryCount);
        WriteTiffTag(bw, 256, 4, 1, (uint)width); // ImageWidth
        WriteTiffTag(bw, 257, 4, 1, (uint)height); // ImageLength
        WriteTiffTag(bw, 258, 3, 5, (uint)bpsOffset); // BitsPerSample (5 shorts)
        WriteTiffTag(bw, 259, 3, 1, 1U); // Compression = None
        WriteTiffTag(bw, 262, 3, 1, 5U); // PhotometricInterpretation = Separated (CMYK)
        WriteTiffTag(bw, 273, 4, 1, (uint)pixelOffset); // StripOffsets
        WriteTiffTag(bw, 277, 3, 1, 5U); // SamplesPerPixel = 5
        WriteTiffTag(bw, 278, 4, 1, (uint)height); // RowsPerStrip
        WriteTiffTag(bw, 279, 4, 1, (uint)pixels.Length); // StripByteCounts
        WriteTiffTag(bw, 338, 3, 1, 2U); // ExtraSamples = Unassociated (Straight) Alpha
        WriteTiffTag(bw, 34675, 7, (uint)iccBytes.Length, (uint)iccOffset); // ICCProfile
        bw.Write(0U); // Next IFD = 0

        for (int i = 0; i < 5; i++)
        {
          bw.Write(bitsPerSample);
        }

        bw.Write((ushort)0); // padding to iccOffset
        bw.Write(iccBytes);
        while (fs.Position < pixelOffset)
        {
          bw.Write((byte)0);
        }

        bw.Write(pixels);
      }
    }

    private static void WriteTiffTag(BinaryWriter bw, ushort tag, ushort type, uint count, uint valueOrOffset)
    {
      bw.Write(tag);
      bw.Write(type);
      bw.Write(count);
      bw.Write(valueOrOffset);
    }

    private static byte[] BuildMinimalRgbIccProfile(
      double rx, double ry, double rz,
      double gx, double gy, double gz,
      double bx, double by, double bz,
      bool useSrgbTrc)
    {
      // Build a minimal valid ICC v2.1.0 RGB display profile with wtpt, rXYZ, gXYZ, bXYZ, rTRC, gTRC, bTRC (shared).
      // Header (128) + TagCount (4) + 7 tags * 12 (84) = 216
      // Data: wtpt (20) + rXYZ (20) + gXYZ (20) + bXYZ (20) + curv (12 + 256*2 = 524)
      int curvSize = 12 + (256 * 2);
      int totalSize = 216 + 80 + curvSize;
      byte[] icc = new byte[totalSize];

      WriteBigEndianUInt32(icc, 0, (uint)totalSize);
      WriteTag(icc, 4, "lcms");
      icc[8] = 2; // v2.1.0
      icc[9] = 0x10;
      WriteTag(icc, 12, "mntr");
      WriteTag(icc, 16, "RGB ");
      WriteTag(icc, 20, "XYZ ");
      WriteTag(icc, 36, "acsp");
      // D50 PCS illuminant
      WriteS15Fixed16(icc, 68, 0.9642);
      WriteS15Fixed16(icc, 72, 1.0000);
      WriteS15Fixed16(icc, 76, 0.8249);

      WriteBigEndianUInt32(icc, 128, 7U);
      int tagOff = 132;
      int wtptOff = 216;
      int rXyzOff = 236;
      int gXyzOff = 256;
      int bXyzOff = 276;
      int trcOff = 296;

      WriteTagEntry(icc, ref tagOff, "wtpt", wtptOff, 20);
      WriteTagEntry(icc, ref tagOff, "rXYZ", rXyzOff, 20);
      WriteTagEntry(icc, ref tagOff, "gXYZ", gXyzOff, 20);
      WriteTagEntry(icc, ref tagOff, "bXYZ", bXyzOff, 20);
      WriteTagEntry(icc, ref tagOff, "rTRC", trcOff, curvSize);
      WriteTagEntry(icc, ref tagOff, "gTRC", trcOff, curvSize);
      WriteTagEntry(icc, ref tagOff, "bTRC", trcOff, curvSize);

      // D65 white point
      WriteXyzType(icc, wtptOff, 0.95045, 1.00000, 1.08905);
      WriteXyzType(icc, rXyzOff, rx, ry, rz);
      WriteXyzType(icc, gXyzOff, gx, gy, gz);
      WriteXyzType(icc, bXyzOff, bx, by, bz);

      // TRC curve (256-entry LUT)
      WriteTag(icc, trcOff, "curv");
      WriteBigEndianUInt32(icc, trcOff + 8, 256U);
      for (int i = 0; i < 256; i++)
      {
        double v = i / 255.0;
        double lin = useSrgbTrc
          ? (v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4))
          : Math.Pow(v, 2.19921875);
        int q = (int)Math.Round(lin * 65535.0);
        if (q < 0) q = 0;
        if (q > 65535) q = 65535;
        int p = trcOff + 12 + (i * 2);
        icc[p] = (byte)(q >> 8);
        icc[p + 1] = (byte)(q & 0xFF);
      }

      return icc;
    }

    private static void WriteTag(byte[] buf, int off, string fourCc)
    {
      buf[off] = (byte)fourCc[0];
      buf[off + 1] = (byte)fourCc[1];
      buf[off + 2] = (byte)fourCc[2];
      buf[off + 3] = (byte)fourCc[3];
    }

    private static void WriteTagEntry(byte[] buf, ref int off, string sig, int dataOff, int size)
    {
      WriteTag(buf, off, sig);
      WriteBigEndianUInt32(buf, off + 4, (uint)dataOff);
      WriteBigEndianUInt32(buf, off + 8, (uint)size);
      off += 12;
    }

    private static void WriteXyzType(byte[] buf, int off, double x, double y, double z)
    {
      WriteTag(buf, off, "XYZ ");
      WriteS15Fixed16(buf, off + 8, x);
      WriteS15Fixed16(buf, off + 12, y);
      WriteS15Fixed16(buf, off + 16, z);
    }

    private static void WriteS15Fixed16(byte[] buf, int off, double value)
    {
      int fixedVal = (int)Math.Round(value * 65536.0);
      WriteBigEndianUInt32(buf, off, unchecked((uint)fixedVal));
    }

    private static void WriteBigEndianUInt32(byte[] buf, int off, uint value)
    {
      buf[off] = (byte)(value >> 24);
      buf[off + 1] = (byte)(value >> 16);
      buf[off + 2] = (byte)(value >> 8);
      buf[off + 3] = (byte)(value & 0xFF);
    }

    private static void WriteTwoFrameAnimatedGif(string path)
    {
      // Minimal valid 2-frame 1x1 GIF89a with Netscape loop extension
      byte[] gif = new byte[]
      {
        0x47, 0x49, 0x46, 0x38, 0x39, 0x61, // GIF89a
        0x01, 0x00, 0x01, 0x00, 0x80, 0x00, 0x00, // 1x1, GCT 2 colors
        0xFF, 0x00, 0x00, 0x00, 0x00, 0xFF, // Red, Blue
        0x21, 0xFF, 0x0B, 0x4E, 0x45, 0x54, 0x53, 0x43, 0x41, 0x50, 0x45, 0x32, 0x2E, 0x30, 0x03, 0x01, 0x00, 0x00, 0x00,
        0x21, 0xF9, 0x04, 0x04, 0x0A, 0x00, 0x00, 0x00,
        0x2C, 0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00, 0x02, 0x02, 0x44, 0x01, 0x00,
        0x21, 0xF9, 0x04, 0x04, 0x0A, 0x00, 0x00, 0x00,
        0x2C, 0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00, 0x02, 0x02, 0x4C, 0x01, 0x00,
        0x3B
      };
      File.WriteAllBytes(path, gif);
    }

    private static byte[] ExtractEmbeddedIccFromFile(string fileName)
    {
      IWICImagingFactoryTest factory = (IWICImagingFactoryTest)Activator.CreateInstance(Type.GetTypeFromCLSID(ClsidWicImagingFactory));
      IWICBitmapDecoderTest decoder = null;
      IWICBitmapFrameDecodeTest frame = null;
      IWICColorContextTest[] contexts = null;
      try
      {
        factory.CreateDecoderFromFilename(fileName, IntPtr.Zero, 0x80000000U, 0U, out decoder);
        decoder.GetFrame(0U, out frame);
        uint count;
        if (frame.GetColorContexts(0U, null, out count) < 0 || count == 0U)
        {
          return null;
        }

        contexts = new IWICColorContextTest[count];
        for (int i = 0; i < contexts.Length; i++)
        {
          factory.CreateColorContext(out contexts[i]);
        }

        uint actual;
        frame.GetColorContexts(count, contexts, out actual);
        for (int i = 0; i < actual; i++)
        {
          uint type;
          if (contexts[i].GetType(out type) >= 0 && type == 1U)
          {
            uint size;
            contexts[i].GetProfileBytes(0U, null, out size);
            byte[] bytes = new byte[size];
            uint read;
            contexts[i].GetProfileBytes(size, bytes, out read);
            return bytes;
          }
        }

        return null;
      }
      finally
      {
        if (contexts != null)
        {
          for (int i = 0; i < contexts.Length; i++)
          {
            if (contexts[i] != null) Marshal.FinalReleaseComObject(contexts[i]);
          }
        }

        if (frame != null) Marshal.FinalReleaseComObject(frame);
        if (decoder != null) Marshal.FinalReleaseComObject(decoder);
        if (factory != null) Marshal.FinalReleaseComObject(factory);
      }
    }

    private static void WriteWicEncodedImage(string path, Guid containerFormat, Guid pixelFormat, int width, int height, byte[] pixels, byte[] iccBytes)
    {
      IWICImagingFactoryTest factory = (IWICImagingFactoryTest)Activator.CreateInstance(Type.GetTypeFromCLSID(ClsidWicImagingFactory));
      IWICStreamTest stream = null;
      IWICBitmapEncoderTest encoder = null;
      IWICBitmapFrameEncodeTest frame = null;
      IWICColorContextTest colorCtx = null;
      try
      {
        factory.CreateStream(out stream);
        stream.InitializeFromFilename(path, 0x40000000U);
        Guid container = containerFormat;
        factory.CreateEncoder(ref container, IntPtr.Zero, out encoder);
        IntPtr pUnk = Marshal.GetIUnknownForObject(stream);
        try
        {
          encoder.Initialize(pUnk, 2U);
        }
        finally
        {
          Marshal.Release(pUnk);
        }

        IntPtr props;
        encoder.CreateNewFrame(out frame, out props);
        frame.Initialize(props);
        if (props != IntPtr.Zero)
        {
          Marshal.Release(props);
        }

        frame.SetSize((uint)width, (uint)height);
        Guid fmt = pixelFormat;
        frame.SetPixelFormat(ref fmt);
        Assert.Equal(pixelFormat, fmt);

        if (iccBytes != null && iccBytes.Length > 0)
        {
          factory.CreateColorContext(out colorCtx);
          Assert.True(colorCtx.InitializeFromMemory(iccBytes, (uint)iccBytes.Length) >= 0);
          frame.SetColorContexts(1U, new IWICColorContextTest[] { colorCtx });
        }

        uint stride = (uint)(pixels.Length / height);
        frame.WritePixels((uint)height, stride, (uint)pixels.Length, pixels);
        frame.Commit();
        encoder.Commit();
      }
      finally
      {
        if (colorCtx != null) Marshal.FinalReleaseComObject(colorCtx);
        if (frame != null) Marshal.FinalReleaseComObject(frame);
        if (encoder != null) Marshal.FinalReleaseComObject(encoder);
        if (stream != null) Marshal.FinalReleaseComObject(stream);
        if (factory != null) Marshal.FinalReleaseComObject(factory);
      }
    }

    [ComImport, Guid("3C613A02-34B2-44ea-9A7C-45AEA9C6FD6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICColorContextTest
    {
      [PreserveSig] int InitializeFromFilename([MarshalAs(UnmanagedType.LPWStr)] string fileName);
      [PreserveSig] int InitializeFromMemory([In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 1)] byte[] buffer, uint bufferSize);
      [PreserveSig] int InitializeFromExifColorSpace(uint value);
      [PreserveSig] int GetType(out uint type);
      [PreserveSig] int GetProfileBytes(uint bufferSize, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] byte[] buffer, out uint actualSize);
      [PreserveSig] int GetExifColorSpace(out uint value);
    }

    [ComImport, Guid("3B16811B-6A43-4ec9-A813-3D930C13B940"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICBitmapFrameDecodeTest
    {
      void GetSize(out uint w, out uint h);
      void GetPixelFormat(out Guid fmt);
      void GetResolution(out double dx, out double dy);
      void CopyPalette(IntPtr pal);
      void CopyPixels(IntPtr rect, uint stride, uint size, IntPtr buf);
      void GetMetadataQueryReader(out IntPtr r);
      [PreserveSig] int GetColorContexts(uint count, [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] IWICColorContextTest[] contexts, out uint actualCount);
      void GetThumbnail(out IntPtr t);
    }

    [ComImport, Guid("9EDDE9E7-8DEE-47ea-99DF-E6FAF2ED44BF"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICBitmapDecoderTest
    {
      void QueryCapability(IntPtr s, out uint cap);
      void Initialize(IntPtr s, uint opt);
      void GetContainerFormat(out Guid fmt);
      void GetDecoderInfo(out IntPtr info);
      void CopyPalette(IntPtr pal);
      void GetMetadataQueryReader(out IntPtr r);
      void GetPreview(out IntPtr p);
      void GetColorContexts(uint c, IntPtr[] ctx, out uint ac);
      void GetThumbnail(out IntPtr t);
      void GetFrameCount(out uint c);
      void GetFrame(uint i, out IWICBitmapFrameDecodeTest f);
    }

    [ComImport, Guid("00000105-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICBitmapFrameEncodeTest
    {
      void Initialize(IntPtr props);
      void SetSize(uint w, uint h);
      void SetResolution(double dx, double dy);
      void SetPixelFormat(ref Guid fmt);
      void SetColorContexts(uint count, [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] IWICColorContextTest[] contexts);
      void SetPalette(IntPtr pal);
      void SetThumbnail(IntPtr t);
      void WritePixels(uint lineCount, uint stride, uint size, [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] byte[] pixels);
      void WriteSource(IntPtr src, IntPtr rect);
      void Commit();
    }

    [ComImport, Guid("00000103-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICBitmapEncoderTest
    {
      void Initialize(IntPtr stream, uint cacheOption);
      void GetContainerFormat(out Guid fmt);
      void GetEncoderInfo(out IntPtr info);
      void SetColorContexts(uint c, IntPtr[] ctx);
      void SetPalette(IntPtr pal);
      void SetThumbnail(IntPtr t);
      void SetPreview(IntPtr p);
      void CreateNewFrame(out IWICBitmapFrameEncodeTest frame, out IntPtr props);
      void Commit();
    }

    [ComImport, Guid("135FF860-22B7-4ddf-B0F6-218F4F299A43"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICStreamTest
    {
      void Read(IntPtr pv, uint cb, out uint pcbRead);
      void Write(IntPtr pv, uint cb, out uint pcbWritten);
      void Seek(long dlibMove, uint dwOrigin, out long plibNewPosition);
      void SetSize(long libNewSize);
      void CopyTo(IntPtr pstm, long cb, out long pcbRead, out long pcbWritten);
      void Commit(uint grfCommitFlags);
      void Revert();
      void LockRegion(long libOffset, long cb, uint dwLockType);
      void UnlockRegion(long libOffset, long cb, uint dwLockType);
      void Stat(IntPtr pstatstg, uint grfStatFlag);
      void Clone(out IntPtr ppstm);
      void InitializeFromIStream(IntPtr pIStream);
      void InitializeFromFilename([MarshalAs(UnmanagedType.LPWStr)] string wzFileName, uint dwDesiredAccess);
    }

    [ComImport, Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICImagingFactoryTest
    {
      void CreateDecoderFromFilename([MarshalAs(UnmanagedType.LPWStr)] string fn, IntPtr v, uint access, uint opt, out IWICBitmapDecoderTest d);
      void CreateDecoderFromStream(IntPtr s, IntPtr v, uint opt, out IWICBitmapDecoderTest d);
      void CreateDecoderFromFileHandle(IntPtr h, IntPtr v, uint opt, out IWICBitmapDecoderTest d);
      void CreateComponentInfo(ref Guid clsid, out IntPtr info);
      void CreateDecoder(ref Guid fmt, IntPtr v, out IWICBitmapDecoderTest d);
      void CreateEncoder(ref Guid fmt, IntPtr v, out IWICBitmapEncoderTest e);
      void CreatePalette(out IntPtr p);
      void CreateFormatConverter(out IntPtr c);
      void CreateBitmapScaler(out IntPtr s);
      void CreateBitmapClipper(out IntPtr c);
      void CreateBitmapFlipRotator(out IntPtr r);
      void CreateStream(out IWICStreamTest s);
      void CreateColorContext(out IWICColorContextTest ctx);
    }

    #endregion
  }
}
