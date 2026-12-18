using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using Cyotek.Windows.Forms;
using Xunit;
using DotsImageBox = DotS.ImageBox;

namespace DotS.Tests
{
  public class TiledImageControllerTests
  {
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
      thread.Join();

      if (captured != null)
      {
        ExceptionDispatchInfo.Capture(captured).Throw();
      }
    }

    private sealed class FakeDecoder : ITiledImageDecoder
    {
      private readonly TiledImageMetadata _metadata;

      public FakeDecoder(int width, int height, float dpiX = 300F, float dpiY = 300F)
      {
        _metadata = new TiledImageMetadata(new Size(width, height), dpiX, dpiY, false);
      }

      public TiledImageMetadata Metadata
      {
        get { return _metadata; }
      }

      public void CopyRowsPbgra32(int startY, int rowCount, byte[] buffer, int bufferStride)
      {
        int width = _metadata.ImageSize.Width;
        for (int row = 0; row < rowCount; row++)
        {
          int y = startY + row;
          int rowOffset = row * bufferStride;
          for (int x = 0; x < width; x++)
          {
            int offset = rowOffset + (x * 4);
            buffer[offset] = (byte)(x % 256);
            buffer[offset + 1] = (byte)(y % 256);
            buffer[offset + 2] = (byte)((x + y) % 256);
            buffer[offset + 3] = 255;
          }
        }
      }

      public void Dispose()
      {
      }
    }

    private sealed class FakeDecoderFactory : ITiledImageDecoderFactory
    {
      private readonly int _width;

      private readonly int _height;

      private readonly float _dpiX;

      private readonly float _dpiY;

      public FakeDecoderFactory(int width, int height, float dpiX = 300F, float dpiY = 300F)
      {
        _width = width;
        _height = height;
        _dpiX = dpiX;
        _dpiY = dpiY;
      }

      public bool TryOpen(string fileName, out ITiledImageDecoder decoder)
      {
        decoder = new FakeDecoder(_width, _height, _dpiX, _dpiY);
        return true;
      }
    }

    private static string CreateTempPng(int width, int height)
    {
      string path = Path.Combine(Path.GetTempPath(), "dots_test_" + Guid.NewGuid().ToString("N") + ".png");
      using (Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb))
      {
        bmp.Save(path, ImageFormat.Png);
      }

      return path;
    }

    private static void PumpUntil(Func<bool> condition, int timeoutMs = 10000)
    {
      int start = Environment.TickCount;
      while (!condition() && unchecked(Environment.TickCount - start) < timeoutMs)
      {
        Application.DoEvents();
        Thread.Sleep(10);
      }
    }

    [Fact]
    public void CreateExtendedZoomLevels_PreventsReverseJumpAtTwoPercent()
    {
      ZoomLevelCollection levels = TiledImageController.CreateExtendedZoomLevels();
      Assert.Equal(1, levels.PreviousZoom(2));
      Assert.Equal(3, levels.NextZoom(2));
      Assert.Equal(5, levels.NextZoom(3));
      Assert.Equal(7, levels.NextZoom(5));
    }

    [Fact]
    public void InvalidateImageRect_HandlesModesPaddingAndEmptyInputs()
    {
      RunOnStaThread(() =>
      {
        using (Form form = new Form())
        using (DotsImageBox box = new DotsImageBox())
        {
          box.Size = new Size(400, 300);
          box.AllowOverscroll = true;
          form.Controls.Add(box);
          form.CreateControl();

          // No image loaded should not throw.
          box.InvalidateImageRect(new RectangleF(0, 0, 100, 100));
          box.InvalidateImageRect(RectangleF.Empty);

          using (Bitmap bmp = new Bitmap(200, 150))
          {
            box.InnerImageBox.Image = bmp;
            box.InnerImageBox.Padding = new Padding(10);
            box.InvalidateImageRect(new RectangleF(-50, -50, 300, 250));

            box.InnerImageBox.SizeMode = ImageBoxSizeMode.Stretch;
            box.InvalidateImageRect(new RectangleF(10, 20, 100, 80));

            RulerAxisMapping axisX;
            RulerAxisMapping axisY;
            box.GetCurrentAxisMappings(out axisX, out axisY);
            Assert.True(axisX.IsValid);
            Assert.True(axisY.IsValid);
          }
        }
      });
    }

    [Fact]
    public void LoadFile_RoutingThresholds_DirectAndTiledAndCorruptPreservesPrevious()
    {
      RunOnStaThread(() =>
      {
        string smallPng = CreateTempPng(100, 80);
        string corruptFile = Path.Combine(Path.GetTempPath(), "dots_corrupt_" + Guid.NewGuid().ToString("N") + ".bin");
        File.WriteAllBytes(corruptFile, new byte[] { 1, 2, 3, 4, 5, 6 });

        try
        {
          using (Form form = new Form())
          using (DotsImageBox box = new DotsImageBox())
          using (TiledImageController controller = new TiledImageController(box))
          {
            box.Size = new Size(400, 300);
            form.Controls.Add(box);
            IntPtr boxHandle = box.Handle;
            GC.KeepAlive(boxHandle);

            // Small PNG routes to Direct mode and does not lock source file.
            TiledImageLoadResult r1 = controller.LoadFile(smallPng);
            Assert.Equal(TiledImageLoadMode.Direct, r1.Mode);
            Assert.False(controller.IsTiledMode);
            Assert.False(box.InnerImageBox.VirtualMode);
            using (FileStream exclusive = File.Open(smallPng, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
              Assert.True(exclusive.CanRead);
            }

            // Corrupt file throws and preserves previous direct image.
            Assert.ThrowsAny<Exception>(() => controller.LoadFile(corruptFile));
            Assert.Equal(TiledImageLoadMode.Direct, controller.Mode);
            Assert.NotNull(box.InnerImageBox.Image);

            // Exceeding TiledPixelThreshold forces Tiled mode.
            controller.Options.TiledPixelThreshold = 100;
            TiledImageLoadResult r2 = controller.LoadFile(smallPng);
            Assert.Equal(TiledImageLoadMode.Tiled, r2.Mode);
            Assert.True(controller.IsTiledMode);
            Assert.True(box.InnerImageBox.VirtualMode);

            PumpUntil(() => controller.IsBuildCompleted);
            Assert.True(controller.IsBuildCompleted);
            Assert.Null(controller.BuildError);
          }
        }
        finally
        {
          if (File.Exists(smallPng))
          {
            File.Delete(smallPng);
          }

          if (File.Exists(corruptFile))
          {
            File.Delete(corruptFile);
          }
        }
      });
    }

    [Fact]
    public void LoadFile_Regular2500x1800Png_RoutesDirect_AndGdiRejectedUsesFullSizeWicDirect()
    {
      RunOnStaThread(() =>
      {
        string mediumPng = CreateTempPng(2500, 1800);
        string dummyPath = Path.Combine(Path.GetTempPath(), "dots_fake_" + Guid.NewGuid().ToString("N") + ".fake");
        File.WriteAllBytes(dummyPath, new byte[] { 0xDE, 0xAD, 0xBE, 0xEF });

        try
        {
          using (Form form = new Form())
          using (DotsImageBox box = new DotsImageBox())
          using (TiledImageController controller = new TiledImageController(box))
          {
            box.Size = new Size(400, 300);
            form.Controls.Add(box);
            form.CreateControl();

            // 2500 x 1800 = 4.5 MP <= 16 MP, maxDim = 2500 <= 8192 -> Direct.
            TiledImageLoadResult mediumResult = controller.LoadFile(mediumPng);
            Assert.Equal(TiledImageLoadMode.Direct, mediumResult.Mode);
            Assert.Equal(new Size(2500, 1800), mediumResult.ImageSize);

            // GDI+ cannot decode dummyPath, but fake decoder reports 3000 x 3000 (9 MP <= 16 MP, <= 8192) -> full-size Direct (no 2048 downsample).
            TiledImageLoadResult fakeResult = controller.LoadFile(dummyPath, new FakeDecoderFactory(3000, 3000, 150F, 150F));
            Assert.Equal(TiledImageLoadMode.Direct, fakeResult.Mode);
            Assert.True(fakeResult.UsedWicFallback);
            Assert.Equal(new Size(3000, 3000), box.InnerImageBox.Image.Size);
          }
        }
        finally
        {
          if (File.Exists(mediumPng))
          {
            File.Delete(mediumPng);
          }

          if (File.Exists(dummyPath))
          {
            File.Delete(dummyPath);
          }
        }
      });
    }

    [Fact]
    public void Controller_ExtremeEdgeTiles_513x513_DrawWithoutGdiException()
    {
      RunOnStaThread(() =>
      {
        using (Form form = new Form())
        using (DotsImageBox box = new DotsImageBox())
        using (TiledImageController controller = new TiledImageController(box))
        {
          box.Size = new Size(600, 600);
          form.Controls.Add(box);
          IntPtr boxHandle = box.Handle;
          GC.KeepAlive(boxHandle);

          controller.LoadTiled(new FakeDecoder(513, 513), new FakeDecoderFactory(513, 513), "edge_513");
          PumpUntil(() => controller.IsBuildCompleted);

          int[] zooms = new int[] { 133, 400 };
          foreach (int zoom in zooms)
          {
            box.InnerImageBox.SizeMode = ImageBoxSizeMode.Normal;
            box.InnerImageBox.Zoom = zoom;
            using (Bitmap target = new Bitmap(box.Width, box.Height))
            {
              box.DrawToBitmap(target, new Rectangle(Point.Empty, box.Size));
              PumpUntil(() => controller.CachedTileCount > 0, 2000);
              box.DrawToBitmap(target, new Rectangle(Point.Empty, box.Size));
            }
          }

          box.InnerImageBox.SizeMode = ImageBoxSizeMode.Stretch;
          using (Bitmap target = new Bitmap(box.Width, box.Height))
          {
            box.DrawToBitmap(target, new Rectangle(Point.Empty, box.Size));
          }
        }
      });
    }

    [Fact]
    public void Controller_DpiSync_ManualOverrideAndExternalVirtualModeOff()
    {
      RunOnStaThread(() =>
      {
        string smallPng = CreateTempPng(64, 64);
        try
        {
          using (Form form = new Form())
          using (DotsImageBox box = new DotsImageBox())
          using (TiledImageController controller = new TiledImageController(box))
          {
            box.Size = new Size(400, 300);
            form.Controls.Add(box);
            IntPtr boxHandle = box.Handle;
            GC.KeepAlive(boxHandle);

            controller.LoadTiled(new FakeDecoder(600, 700, 300F, 300F), new FakeDecoderFactory(600, 700, 300F, 300F), "dpi_test");
            Assert.True(controller.IsTiledMode);
            Assert.Equal(300F, box.RulerDpiX);
            Assert.Equal(300F, box.RulerDpiY);
            PumpUntil(() => controller.IsBuildCompleted);

            // Draw with AllowOverscroll and high zoom.
            box.AllowOverscroll = true;
            box.InnerImageBox.Zoom = 400;
            using (Bitmap target = new Bitmap(box.Width, box.Height))
            {
              box.DrawToBitmap(target, new Rectangle(Point.Empty, box.Size));
            }

            // Switching back to small PNG resets auto DPI to 0.
            controller.LoadFile(smallPng);
            Assert.False(controller.IsTiledMode);
            Assert.False(box.InnerImageBox.VirtualMode);
            Assert.Equal(0F, box.RulerDpiX);
            Assert.Equal(0F, box.RulerDpiY);

            // Manual DPI change should be preserved when switching back.
            controller.LoadTiled(new FakeDecoder(600, 700, 300F, 300F), new FakeDecoderFactory(600, 700, 300F, 300F), "dpi_test_2");
            box.RulerDpiX = 120F;
            controller.NotifyUserChangedRulerDpi();
            controller.LoadFile(smallPng);
            Assert.Equal(120F, box.RulerDpiX);

            // External VirtualMode = false clears tiled mode cleanly and raises StateChanged.
            controller.LoadTiled(new FakeDecoder(600, 700, 300F, 300F), new FakeDecoderFactory(600, 700, 300F, 300F), "vm_off_test");
            Assert.True(controller.IsTiledMode);
            int stateChanges = 0;
            controller.StateChanged += delegate { stateChanges++; };
            box.InnerImageBox.VirtualMode = false;
            Assert.False(controller.IsTiledMode);
            Assert.True(stateChanges > 0);
          }
        }
        finally
        {
          if (File.Exists(smallPng))
          {
            File.Delete(smallPng);
          }
        }
      });
    }

    [Fact]
    public void Controller_CacheAntiThrashing_ConvergesWithinBudget()
    {
      RunOnStaThread(() =>
      {
        const int size = 3072; // 6x6 = 36 tiles of 512x512
        const long maxCacheBytes = 16L * 1024L * 1024L; // capacity = 16 tiles

        using (Form form = new Form())
        using (DotsImageBox box = new DotsImageBox())
        using (TiledImageController controller = new TiledImageController(box))
        {
          // Size child control >= 3072 + rulers so full image is visible at 100%.
          box.Size = new Size(size + 64, size + 64);
          form.Controls.Add(box);
          box.CreateControl();

          controller.Options.MaxCacheBytes = maxCacheBytes;
          controller.Options.AutoZoomToFitOnTiledLoad = false;
          controller.LoadTiled(new FakeDecoder(size, size), new FakeDecoderFactory(size, size), "thrash_test");
          PumpUntil(() => controller.IsBuildCompleted);

          box.InnerImageBox.Zoom = 100;
          using (Bitmap surface = new Bitmap(box.Width, box.Height))
          {
            for (int round = 0; round < 6; round++)
            {
              box.DrawToBitmap(surface, new Rectangle(Point.Empty, box.Size));
              PumpUntil(() => false, 150);
            }

            Assert.True(controller.CachedTileCount <= 16, "Expected <= 16 cached tiles, got " + controller.CachedTileCount);
            Assert.True(controller.CachedBytes <= maxCacheBytes);
          }
        }
      });
    }

    [Fact]
    public void Controller_RapidSwitchesThenDispose_DoesNotDeadlock()
    {
      RunOnStaThread(() =>
      {
        using (Form form = new Form())
        using (DotsImageBox box = new DotsImageBox())
        {
          box.Size = new Size(400, 300);
          form.Controls.Add(box);
          form.CreateControl();

          using (TiledImageController controller = new TiledImageController(box))
          {
            controller.LoadTiled(new FakeDecoder(600, 700), new FakeDecoderFactory(600, 700), "switch_1");
            controller.LoadTiled(new FakeDecoder(800, 900), new FakeDecoderFactory(800, 900), "switch_2");
            controller.LoadTiled(new FakeDecoder(1024, 1024), new FakeDecoderFactory(1024, 1024), "switch_3");
            PumpUntil(() => controller.IsBuildCompleted, 3000);
          }
        }
      });
    }
  }
}
