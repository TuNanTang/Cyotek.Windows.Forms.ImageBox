using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using Cyotek.Windows.Forms;
using Xunit;
using CyotekImageBox = Cyotek.Windows.Forms.ImageBox;
using DotsImageBox = DotS.ImageBox;

namespace DotS.Tests
{
  public class DotSImageBoxControlTests
  {
    private const int WM_KEYDOWN = 0x0100;

    private const int WM_MOUSEHWHEEL = 0x020E;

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

    private sealed class TestableRuler : ImageBoxRuler
    {
      public TestableRuler(Orientation orientation)
        : base(orientation)
      {
      }

      public void SimulateMouseDown(MouseEventArgs e)
      {
        this.OnMouseDown(e);
      }

      public void SimulateMouseMove(MouseEventArgs e)
      {
        this.OnMouseMove(e);
      }

      public void SimulateMouseUp(MouseEventArgs e)
      {
        this.OnMouseUp(e);
      }

      public void SimulateMouseCaptureChanged()
      {
        this.OnMouseCaptureChanged(EventArgs.Empty);
      }

      public void SimulatePaint(Graphics g, Rectangle clip)
      {
        this.OnPaint(new PaintEventArgs(g, clip));
      }
    }

    private interface ITestableHost
    {
      int PaintCount { get; }

      void SimulateMouseDown(MouseEventArgs e);

      void SimulateMouseMove(MouseEventArgs e);

      void SimulateMouseUp(MouseEventArgs e);

      void SimulateMouseLeave();

      void SimulateMouseCaptureChanged();

      void SimulateKeyDown(KeyEventArgs e);

      void SimulateMouseWheel(MouseEventArgs e);

      IntPtr SimulateWndProc(int msg, IntPtr wParam, IntPtr lParam);
    }

    private sealed class TestableImageBox : DotsImageBox
    {
      public bool InterceptMouseDown;

      public bool InterceptMouseMove;

      public bool InterceptMouseUp;

      public bool InterceptKeyDown;

      public Cursor CustomCursor;

      public int InnerMouseUpCalls;

      public int InnerMouseCaptureChangedCalls;

      public ITestableHost TestHost
      {
        get { return (ITestableHost)this.InnerImageBox; }
      }

      public TestableRuler TestHorizontalRuler
      {
        get { return (TestableRuler)this.HorizontalRuler; }
      }

      public TestableRuler TestVerticalRuler
      {
        get { return (TestableRuler)this.VerticalRuler; }
      }

      protected override CyotekImageBox CreateInnerImageBox()
      {
        return new TestableHostImageBox(this);
      }

      protected override ImageBoxRuler CreateRuler(Orientation orientation)
      {
        return new TestableRuler(orientation);
      }

      protected override bool OnInnerMouseDown(MouseEventArgs e)
      {
        return this.InterceptMouseDown;
      }

      protected override bool OnInnerMouseMove(MouseEventArgs e)
      {
        return this.InterceptMouseMove;
      }

      protected override bool OnInnerMouseUp(MouseEventArgs e)
      {
        this.InnerMouseUpCalls++;
        return this.InterceptMouseUp;
      }

      protected override void OnInnerMouseCaptureChanged(EventArgs e)
      {
        this.InnerMouseCaptureChangedCalls++;
      }

      protected override Cursor GetInnerCursor(Point clientLocation)
      {
        return this.CustomCursor;
      }

      protected override bool OnInnerKeyDown(KeyEventArgs e)
      {
        return this.InterceptKeyDown;
      }

      private sealed class TestableHostImageBox : HostImageBox, ITestableHost
      {
        private int _paintCount;

        public int PaintCount
        {
          get { return _paintCount; }
        }

        public TestableHostImageBox(DotsImageBox owner)
          : base(owner)
        {
        }

        public void SimulateMouseDown(MouseEventArgs e)
        {
          this.OnMouseDown(e);
        }

        public void SimulateMouseMove(MouseEventArgs e)
        {
          this.OnMouseMove(e);
        }

        public void SimulateMouseUp(MouseEventArgs e)
        {
          this.OnMouseUp(e);
        }

        public void SimulateMouseLeave()
        {
          this.OnMouseLeave(EventArgs.Empty);
        }

        public void SimulateMouseCaptureChanged()
        {
          this.OnMouseCaptureChanged(EventArgs.Empty);
        }

        public void SimulateKeyDown(KeyEventArgs e)
        {
          this.OnKeyDown(e);
        }

        public void SimulateMouseWheel(MouseEventArgs e)
        {
          this.OnMouseWheel(e);
        }

        public IntPtr SimulateWndProc(int msg, IntPtr wParam, IntPtr lParam)
        {
          Message m = Message.Create(this.Handle, msg, wParam, lParam);
          this.WndProc(ref m);
          return m.Result;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
          _paintCount++;
          base.OnPaint(e);
        }
      }
    }

    [Fact]
    public void DefaultsAndPropertyValidation_MatchContract()
    {
      RunOnStaThread(() =>
      {
        using (DotsImageBox box = new DotsImageBox())
        {
          Assert.False(box.AutoScroll);
          Assert.Equal(new Size(200, 200), box.Size);
          Assert.Equal(BorderStyle.Fixed3D, box.BorderStyle);
          Assert.Equal(BorderStyle.None, box.InnerImageBox.BorderStyle);
          Assert.False(box.ShowHorizontalRuler);
          Assert.False(box.ShowVerticalRuler);
          Assert.True(box.ShowRulerCursor);
          Assert.True(box.AllowRulerUnitMenu);
          Assert.Equal(RulerUnit.Pixel, box.RulerUnit);
          Assert.Equal(22, box.RulerSize);
          Assert.Equal(0F, box.RulerDpiX);
          Assert.Equal(0F, box.RulerDpiY);
          Assert.Null(box.RulerFont);
          Assert.False(box.ShouldSerializeRulerFont());
          Assert.Equal(SystemColors.Control, box.RulerBackColor);
          Assert.Equal(SystemColors.ControlText, box.RulerForeColor);
          Assert.Equal(SystemColors.ControlDarkDark, box.RulerTickColor);
          Assert.Equal(SystemColors.ControlDark, box.RulerBorderColor);
          Assert.Equal(SystemColors.Highlight, box.RulerCursorColor);

          box.AutoScroll = true;
          Assert.False(box.AutoScroll);

          Assert.Throws<ArgumentOutOfRangeException>(() => box.RulerSize = 11);
          Assert.Throws<ArgumentOutOfRangeException>(() => box.RulerSize = 129);
          Assert.Throws<ArgumentOutOfRangeException>(() => box.RulerDpiX = -1F);
          Assert.Throws<ArgumentOutOfRangeException>(() => box.RulerDpiX = float.NaN);
          Assert.Throws<ArgumentOutOfRangeException>(() => box.RulerDpiX = float.PositiveInfinity);
          Assert.Throws<ArgumentOutOfRangeException>(() => box.RulerDpiY = -0.1F);
          Assert.Throws<ArgumentOutOfRangeException>(() => box.RulerDpiY = float.NaN);
          Assert.Throws<ArgumentOutOfRangeException>(() => box.RulerDpiY = float.NegativeInfinity);
          Assert.Throws<InvalidEnumArgumentException>(() => box.RulerUnit = (RulerUnit)999);
          Assert.Throws<InvalidEnumArgumentException>(() => box.BorderStyle = (BorderStyle)999);
          Assert.Throws<ArgumentOutOfRangeException>(() => box.InvalidateInnerStrip(Orientation.Horizontal, 10, 0));
        }
      });
    }

    [Fact]
    public void LayoutAndHandleCreation_RespectsVisibilityTinySizeAndRestoresInnerDock()
    {
      RunOnStaThread(() =>
      {
        using (Form form = new Form())
        using (DotsImageBox box = new DotsImageBox())
        {
          box.BorderStyle = BorderStyle.None;
          box.Size = new Size(300, 200);
          box.RulerSize = 24;
          form.StartPosition = FormStartPosition.Manual;
          form.Location = new Point(-2000, -2000);
          form.ShowInTaskbar = false;
          form.Opacity = 0.0;
          form.Controls.Add(box);
          form.Show();

          Assert.False(box.HorizontalRuler.Visible);
          Assert.False(box.VerticalRuler.Visible);
          Assert.False(box.HorizontalRuler.IsHandleCreated);
          Assert.False(box.VerticalRuler.IsHandleCreated);
          Assert.Equal(new Rectangle(0, 0, 300, 200), box.InnerImageBox.Bounds);

          // Horizontal only
          box.ShowHorizontalRuler = true;
          Assert.True(box.HorizontalRuler.Visible);
          Assert.False(box.VerticalRuler.Visible);
          Assert.False(box.VerticalRuler.IsHandleCreated);
          Assert.False(box.CornerControl.Visible);
          Assert.Equal(new Rectangle(0, 0, 300, 24), box.HorizontalRuler.Bounds);
          Assert.Equal(new Rectangle(0, 24, 300, 176), box.InnerImageBox.Bounds);

          // Vertical only
          box.ShowHorizontalRuler = false;
          box.ShowVerticalRuler = true;
          Assert.False(box.HorizontalRuler.Visible);
          Assert.True(box.VerticalRuler.Visible);
          Assert.False(box.CornerControl.Visible);
          Assert.Equal(new Rectangle(0, 0, 24, 200), box.VerticalRuler.Bounds);
          Assert.Equal(new Rectangle(24, 0, 276, 200), box.InnerImageBox.Bounds);

          // Both enabled
          box.ShowHorizontalRuler = true;
          Assert.True(box.CornerControl.Visible);
          Assert.Equal(new Rectangle(0, 0, 24, 24), box.CornerControl.Bounds);
          Assert.Equal(new Rectangle(24, 0, 276, 24), box.HorizontalRuler.Bounds);
          Assert.Equal(new Rectangle(0, 24, 24, 176), box.VerticalRuler.Bounds);
          Assert.Equal(new Rectangle(24, 24, 276, 176), box.InnerImageBox.Bounds);

          // Misconfigured inner layout is restored on PerformLayout
          box.InnerImageBox.Dock = DockStyle.Fill;
          box.InnerImageBox.AutoSize = true;
          box.PerformLayout();
          Assert.Equal(DockStyle.None, box.InnerImageBox.Dock);
          Assert.False(box.InnerImageBox.AutoSize);
          Assert.Equal(new Rectangle(24, 24, 276, 176), box.InnerImageBox.Bounds);

          // Tiny size produces non-negative bounds and paints safely
          box.Size = new Size(10, 10);
          Assert.True(box.InnerImageBox.Width >= 0 && box.InnerImageBox.Height >= 0);
          Assert.True(box.HorizontalRuler.Width >= 0 && box.HorizontalRuler.Height >= 0);
          Assert.True(box.VerticalRuler.Width >= 0 && box.VerticalRuler.Height >= 0);
          Assert.Equal(new Size(10, 10), box.CornerControl.Size);
        }
      });
    }

    [Fact]
    public void BorderStyleCombinations_KeepRulerOriginAlignedWithInnerImageOrigin()
    {
      RunOnStaThread(() =>
      {
        BorderStyle[] styles = new BorderStyle[] { BorderStyle.None, BorderStyle.FixedSingle, BorderStyle.Fixed3D };

        using (Form form = new Form())
        using (Bitmap bmp = new Bitmap(100, 80))
        using (DotsImageBox box = new DotsImageBox())
        {
          box.Size = new Size(320, 240);
          box.RulerSize = 22;
          box.ShowHorizontalRuler = true;
          box.ShowVerticalRuler = true;
          box.InnerImageBox.AutoCenter = false;
          box.InnerImageBox.Image = bmp;

          form.Controls.Add(box);
          form.CreateControl();
          box.CreateControl();
          box.InnerImageBox.CreateControl();
          box.HorizontalRuler.CreateControl();
          box.VerticalRuler.CreateControl();

          foreach (BorderStyle outer in styles)
          {
            box.BorderStyle = outer;
            foreach (BorderStyle inner in styles)
            {
              box.InnerImageBox.BorderStyle = inner;
              box.InvalidateRulers();

              Point expectedInnerOriginInHost = box.PointToClient(box.InnerImageBox.PointToScreen(Point.Empty));
              Rectangle viewport = box.InnerImageBox.GetImageViewPort();
              Point scroll = box.InnerImageBox.AutoScrollPosition;

              Assert.Equal(expectedInnerOriginInHost.X - box.HorizontalRuler.Left, box.HorizontalRuler.ActiveTrackStart);
              Assert.Equal(expectedInnerOriginInHost.Y - box.VerticalRuler.Top, box.VerticalRuler.ActiveTrackStart);
              Assert.Equal(box.InnerImageBox.ClientSize.Width, box.HorizontalRuler.ActiveTrackLength);
              Assert.Equal(box.InnerImageBox.ClientSize.Height, box.VerticalRuler.ActiveTrackLength);
              Assert.Equal(box.HorizontalRuler.ActiveTrackStart + viewport.Left + scroll.X, box.HorizontalRuler.OriginInRuler, 6);
              Assert.Equal(box.VerticalRuler.ActiveTrackStart + viewport.Top + scroll.Y, box.VerticalRuler.OriginInRuler, 6);
            }
          }
        }
      });
    }

    [Fact]
    public void EffectiveDpi_HandlesAnisotropicOverrideVirtualModeAndDisposedImage()
    {
      RunOnStaThread(() =>
      {
        using (DotsImageBox box = new DotsImageBox())
        {
          Assert.Equal(96F, box.GetEffectiveRulerDpiX());
          Assert.Equal(96F, box.GetEffectiveRulerDpiY());

          Bitmap bmp = new Bitmap(64, 64);
          bmp.SetResolution(300F, 150F);
          box.InnerImageBox.Image = bmp;

          Assert.Equal(300F, box.GetEffectiveRulerDpiX());
          Assert.Equal(150F, box.GetEffectiveRulerDpiY());

          box.RulerDpiX = 600F;
          Assert.Equal(600F, box.GetEffectiveRulerDpiX());
          Assert.Equal(150F, box.GetEffectiveRulerDpiY());

          box.RulerDpiX = 0F;
          box.InnerImageBox.VirtualMode = true;
          Assert.Equal(96F, box.GetEffectiveRulerDpiX());
          Assert.Equal(96F, box.GetEffectiveRulerDpiY());

          box.InnerImageBox.VirtualMode = false;
          bmp.Dispose();
          Assert.Equal(96F, box.GetEffectiveRulerDpiX());
          Assert.Equal(96F, box.GetEffectiveRulerDpiY());
        }
      });
    }

    [Fact]
    public void CoordinateConversions_RoundTripAcrossModesAndScroll()
    {
      RunOnStaThread(() =>
      {
        using (Form form = new Form())
        using (Bitmap bmp = new Bitmap(400, 200))
        using (DotsImageBox box = new DotsImageBox())
        {
          bmp.SetResolution(300F, 150F);
          box.Size = new Size(250, 200);
          box.ShowHorizontalRuler = true;
          box.ShowVerticalRuler = true;
          box.RulerUnit = RulerUnit.Millimeter;
          box.InnerImageBox.Image = bmp;

          form.Controls.Add(box);
          form.CreateControl();
          box.CreateControl();

          ImageBoxSizeMode[] modes = new ImageBoxSizeMode[] { ImageBoxSizeMode.Normal, ImageBoxSizeMode.Fit, ImageBoxSizeMode.Stretch };
          foreach (ImageBoxSizeMode mode in modes)
          {
            box.InnerImageBox.SizeMode = mode;
            if (mode == ImageBoxSizeMode.Normal)
            {
              box.InnerImageBox.Zoom = 200;
              box.InnerImageBox.ScrollTo(50, 30);
            }

            double clientX = box.ImageToInnerClient(Orientation.Horizontal, 123.5);
            double imageX = box.InnerClientToImage(Orientation.Horizontal, clientX);
            Assert.Equal(123.5, imageX, 6);

            double clientY = box.ImageToInnerClient(Orientation.Vertical, 77.25);
            double imageY = box.InnerClientToImage(Orientation.Vertical, clientY);
            Assert.Equal(77.25, imageY, 6);

            double mmX = box.ImageToUnit(Orientation.Horizontal, 300.0);
            Assert.Equal(25.4, mmX, 6);
            Assert.Equal(300.0, box.UnitToImage(Orientation.Horizontal, mmX), 6);

            double mmY = box.ImageToUnit(Orientation.Vertical, 150.0);
            Assert.Equal(25.4, mmY, 6);
            Assert.Equal(150.0, box.UnitToImage(Orientation.Vertical, mmY), 6);
          }
        }
      });
    }

    [Fact]
    public void UnitMenuIsolationAndCornerCancel_WorkAsExpected()
    {
      RunOnStaThread(() =>
      {
        using (ContextMenuStrip hostMenu = new ContextMenuStrip())
        using (DotsImageBox box = new DotsImageBox())
        {
          hostMenu.Items.Add("Host Image Menu");
          box.InnerImageBox.ContextMenuStrip = hostMenu;

          // Lazy: before showing rulers, no menu attached yet
          Assert.Null(box.HorizontalRuler.ContextMenuStrip);

          box.ShowHorizontalRuler = true;
          box.ShowVerticalRuler = true;
          ContextMenuStrip rulerMenu = box.HorizontalRuler.ContextMenuStrip;
          Assert.NotNull(rulerMenu);
          Assert.Same(rulerMenu, box.VerticalRuler.ContextMenuStrip);
          Assert.Same(rulerMenu, box.CornerControl.ContextMenuStrip);
          Assert.Same(hostMenu, box.InnerImageBox.ContextMenuStrip);
          Assert.Equal(5, rulerMenu.Items.Count);
          Assert.Equal("px", rulerMenu.Items[0].Text);
          Assert.Equal("mm", rulerMenu.Items[1].Text);
          Assert.Equal("cm", rulerMenu.Items[2].Text);
          Assert.Equal("in", rulerMenu.Items[3].Text);
          Assert.Equal("pt", rulerMenu.Items[4].Text);

          // Cancel corner click suppresses popup
          bool cornerClicked = false;
          box.RulerCornerClicked += (s, e) =>
          {
            cornerClicked = true;
            e.Cancel = true;
          };
          box.TriggerCornerClick();
          Assert.True(cornerClicked);
          Assert.False(rulerMenu.Visible);

          // Disable menu detaches from rulers without touching inner host menu
          box.AllowRulerUnitMenu = false;
          Assert.Null(box.HorizontalRuler.ContextMenuStrip);
          Assert.Null(box.VerticalRuler.ContextMenuStrip);
          Assert.Null(box.CornerControl.ContextMenuStrip);
          Assert.Same(hostMenu, box.InnerImageBox.ContextMenuStrip);

          // Re-enable reattaches
          box.AllowRulerUnitMenu = true;
          Assert.Same(rulerMenu, box.HorizontalRuler.ContextMenuStrip);
        }
      });
    }

    [Fact]
    public void WheelOverRuler_IsBlockedWithHandledAndZeroResult()
    {
      RunOnStaThread(() =>
      {
        using (Form form = new Form())
        using (Bitmap bmp = new Bitmap(600, 600))
        using (TestableImageBox box = new TestableImageBox())
        {
          box.BorderStyle = BorderStyle.None;
          box.Size = new Size(300, 300);
          box.RulerSize = 24;
          box.ShowHorizontalRuler = true;
          box.ShowVerticalRuler = true;
          box.InnerImageBox.Image = bmp;
          box.InnerImageBox.Zoom = 100;
          box.InnerImageBox.ScrollTo(100, 100);

          form.StartPosition = FormStartPosition.Manual;
          form.Location = new Point(-2000, -2000);
          form.ShowInTaskbar = false;
          form.Opacity = 0.0;
          form.Controls.Add(box);
          form.Show();

          int initialZoom = box.InnerImageBox.Zoom;
          Point rulerHostPoint = new Point(80, 10);
          Point screenPoint = box.PointToScreen(rulerHostPoint);
          Point innerPoint = box.InnerImageBox.PointToClient(screenPoint);

          HandledMouseEventArgs wheelArgs = new HandledMouseEventArgs(MouseButtons.None, 0, innerPoint.X, innerPoint.Y, 120);
          box.TestHost.SimulateMouseWheel(wheelArgs);
          Assert.True(wheelArgs.Handled);
          Assert.Equal(initialZoom, box.InnerImageBox.Zoom);

          // Horizontal wheel in ScrollAndZoom mode
          box.InnerImageBox.MouseWheelMode = ImageBoxMouseWheelMode.ScrollAndZoom;
          int initialScrollX = box.InnerImageBox.HorizontalScroll.Value;
          IntPtr wParam = new IntPtr(120 << 16);
          IntPtr lParam = new IntPtr((screenPoint.Y << 16) | (screenPoint.X & 0xFFFF));
          IntPtr result = box.TestHost.SimulateWndProc(WM_MOUSEHWHEEL, wParam, lParam);
          Assert.Equal(IntPtr.Zero, result);
          Assert.Equal(initialScrollX, box.InnerImageBox.HorizontalScroll.Value);

          // Outside ruler (inside inner image area), vertical wheel still zooms
          box.InnerImageBox.MouseWheelMode = ImageBoxMouseWheelMode.Zoom;
          HandledMouseEventArgs insideWheel = new HandledMouseEventArgs(MouseButtons.None, 0, 50, 50, 120);
          box.TestHost.SimulateMouseWheel(insideWheel);
          Assert.True(box.InnerImageBox.Zoom > initialZoom);
        }
      });
    }

    [Fact]
    public void RulerDrag_LifecycleEscapeCancelAndDisposeFilterCleanup()
    {
      RunOnStaThread(() =>
      {
        using (Form form = new Form())
        using (TestableImageBox box = new TestableImageBox())
        {
          box.BorderStyle = BorderStyle.None;
          box.Size = new Size(300, 300);
          box.RulerSize = 24;
          box.ShowHorizontalRuler = true;
          box.ShowVerticalRuler = true;

          form.Controls.Add(box);
          form.CreateControl();
          box.CreateControl();

          List<string> events = new List<string>();
          bool? completedCancelled = null;

          box.RulerDragStarting += (s, e) =>
          {
            events.Add("starting");
            e.Handled = true;
          };
          box.RulerDragging += (s, e) => events.Add("dragging");
          box.RulerDragCompleted += (s, e) =>
          {
            events.Add("completed");
            completedCancelled = e.Cancelled;
          };

          TestableRuler hRuler = box.TestHorizontalRuler;
          hRuler.SimulateMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 50, 10, 0));
          Assert.False(hRuler.IsDragging);

          // Move past drag threshold
          int threshold = Math.Max(SystemInformation.DragSize.Height, SystemInformation.DragSize.Width) + 5;
          hRuler.SimulateMouseMove(new MouseEventArgs(MouseButtons.Left, 0, 50, 10 + threshold, 0));
          Assert.True(hRuler.IsDragging);
          Assert.True(hRuler.IsEscapeFilterRegistered);

          hRuler.SimulateMouseMove(new MouseEventArgs(MouseButtons.Left, 0, 50, 60, 0));
          hRuler.SimulateMouseUp(new MouseEventArgs(MouseButtons.Left, 1, 50, 60, 0));
          Assert.False(hRuler.IsDragging);
          Assert.False(hRuler.IsEscapeFilterRegistered);
          Assert.Equal(false, completedCancelled);
          Assert.Equal(new[] { "starting", "dragging", "completed" }, events);

          // Escape cancellation via Application.FilterMessage (even when focus is not on ruler)
          events.Clear();
          completedCancelled = null;
          hRuler.SimulateMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 50, 10, 0));
          hRuler.SimulateMouseMove(new MouseEventArgs(MouseButtons.Left, 0, 50, 10 + threshold, 0));
          Assert.True(hRuler.IsDragging);
          Assert.True(hRuler.IsEscapeFilterRegistered);

          Message escMsg = Message.Create(IntPtr.Zero, WM_KEYDOWN, new IntPtr((int)Keys.Escape), IntPtr.Zero);
          bool consumed = Application.FilterMessage(ref escMsg);
          Assert.True(consumed);
          Assert.False(hRuler.IsDragging);
          Assert.False(hRuler.IsEscapeFilterRegistered);
          Assert.Equal(true, completedCancelled);

          // Start drag again and dispose -> filter must be removed
          hRuler.SimulateMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 50, 10, 0));
          hRuler.SimulateMouseMove(new MouseEventArgs(MouseButtons.Left, 0, 50, 10 + threshold, 0));
          Assert.True(hRuler.IsEscapeFilterRegistered);
          box.Dispose();
          Assert.False(hRuler.IsEscapeFilterRegistered);
        }
      });
    }

    [Fact]
    public void HostImageBoxHooks_InterceptSelectionClickZoomUpdateCursorsAndResetCursor()
    {
      RunOnStaThread(() =>
      {
        using (Form form = new Form())
        using (Bitmap bmp = new Bitmap(200, 200))
        using (TestableImageBox box = new TestableImageBox())
        {
          box.BorderStyle = BorderStyle.None;
          box.Size = new Size(300, 300);
          box.RulerSize = 24;
          box.ShowHorizontalRuler = true;
          box.ShowVerticalRuler = true;
          box.InnerImageBox.Image = bmp;
          box.InnerImageBox.SelectionMode = ImageBoxSelectionMode.Rectangle;
          box.InnerImageBox.AllowClickZoom = true;
          box.InnerImageBox.Zoom = 100;

          form.Controls.Add(box);
          form.CreateControl();
          box.CreateControl();

          int paintBefore = box.TestHost.PaintCount;
          box.InterceptMouseDown = true;
          box.InterceptMouseMove = true;
          box.CustomCursor = Cursors.HSplit;

          box.TestHost.SimulateMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 40, 50, 0));
          box.TestHost.SimulateMouseMove(new MouseEventArgs(MouseButtons.Left, 0, 90, 110, 0));
          Assert.False(box.InnerImageBox.IsSelecting);
          Assert.Equal(box.HorizontalRuler.ActiveTrackStart + 90, box.HorizontalRuler.CursorPosition);
          Assert.Equal(box.VerticalRuler.ActiveTrackStart + 110, box.VerticalRuler.CursorPosition);
          Assert.Equal(Cursors.HSplit, box.InnerImageBox.Cursor);
          Assert.Equal(paintBefore, box.TestHost.PaintCount);

          // MouseUp suppressed -> no click zoom
          box.InterceptMouseUp = false;
          box.TestHost.SimulateMouseUp(new MouseEventArgs(MouseButtons.Left, 1, 90, 110, 0));
          Assert.Equal(100, box.InnerImageBox.Zoom);
          Assert.Equal(1, box.InnerMouseUpCalls);

          // Cursor resets to Default when CustomCursor returns to null and move is not intercepted
          box.InterceptMouseMove = false;
          box.CustomCursor = null;
          box.TestHost.SimulateMouseMove(new MouseEventArgs(MouseButtons.None, 0, 95, 115, 0));
          Assert.Equal(Cursors.Default, box.InnerImageBox.Cursor);

          // Cursor resets on MouseLeave
          box.CustomCursor = Cursors.VSplit;
          box.TestHost.SimulateMouseMove(new MouseEventArgs(MouseButtons.None, 0, 96, 116, 0));
          Assert.Equal(Cursors.VSplit, box.InnerImageBox.Cursor);
          box.TestHost.SimulateMouseLeave();
          Assert.Equal(Cursors.Default, box.InnerImageBox.Cursor);

          // Cursor resets on MouseCaptureChanged
          box.TestHost.SimulateMouseMove(new MouseEventArgs(MouseButtons.None, 0, 96, 116, 0));
          Assert.Equal(Cursors.VSplit, box.InnerImageBox.Cursor);
          box.TestHost.SimulateMouseCaptureChanged();
          Assert.Equal(Cursors.Default, box.InnerImageBox.Cursor);
          Assert.Equal(1, box.InnerMouseCaptureChangedCalls);
        }
      });
    }

    [Fact]
    public void Dispose_DoesNotDisposeExternalRulerFont_AndZeroSizePaintDoesNotThrow()
    {
      RunOnStaThread(() =>
      {
        using (Font externalFont = new Font("Arial", 8F, FontStyle.Regular, GraphicsUnit.Point))
        {
          using (TestableImageBox box = new TestableImageBox())
          {
            box.RulerFont = externalFont;
            Assert.True(box.ShouldSerializeRulerFont());

            box.TestHorizontalRuler.Size = Size.Empty;
            using (Bitmap surface = new Bitmap(10, 10))
            using (Graphics g = Graphics.FromImage(surface))
            {
              box.TestHorizontalRuler.SimulatePaint(g, new Rectangle(0, 0, 10, 10));
            }
          }

          // External font remains usable after control disposal
          Assert.Equal("Arial", externalFont.Name);
          Assert.Equal(8F, externalFont.Size);
        }
      });
    }

    [Fact]
    public void ToggleRulerBeforeFormShow_KeepsHiddenAndNoHandleAfterShow()
    {
      RunOnStaThread(() =>
      {
        using (Form form = new Form())
        using (DotsImageBox box = new DotsImageBox())
        {
          form.StartPosition = FormStartPosition.Manual;
          form.Location = new Point(-2000, -2000);
          form.ShowInTaskbar = false;
          form.Opacity = 0.0;
          form.Controls.Add(box);

          box.ShowHorizontalRuler = true;
          box.ShowHorizontalRuler = false;
          box.ShowVerticalRuler = true;
          box.ShowVerticalRuler = false;

          form.Show();
          Assert.False(box.HorizontalRuler.Visible);
          Assert.False(box.VerticalRuler.Visible);
          Assert.False(box.HorizontalRuler.IsHandleCreated);
          Assert.False(box.VerticalRuler.IsHandleCreated);
          Assert.False(box.CornerControl.Visible);
          Assert.False(box.CornerControl.IsHandleCreated);
        }
      });
    }

    [Fact]
    public void InnerKeyDownIntercept_SetsHandledAndBlocksZoomShortcut()
    {
      RunOnStaThread(() =>
      {
        using (TestableImageBox box = new TestableImageBox())
        {
          box.InnerImageBox.Zoom = 100;
          box.InterceptKeyDown = true;

          KeyEventArgs args = new KeyEventArgs(Keys.Add);
          box.TestHost.SimulateKeyDown(args);
          Assert.True(args.Handled);
          Assert.Equal(100, box.InnerImageBox.Zoom);
        }
      });
    }

    [Fact]
    public void RulerPaint_SucceedsAcrossUnitsAndZoomRange()
    {
      RunOnStaThread(() =>
      {
        using (Bitmap bmp = new Bitmap(500, 400))
        using (TestableImageBox box = new TestableImageBox())
        using (Bitmap surface = new Bitmap(300, 300))
        using (Graphics g = Graphics.FromImage(surface))
        {
          bmp.SetResolution(300F, 150F);
          box.Size = new Size(300, 300);
          box.ShowHorizontalRuler = true;
          box.ShowVerticalRuler = true;
          box.InnerImageBox.Image = bmp;

          int[] zooms = new int[] { 1, 25, 100, 400, 3500 };
          RulerUnit[] units = new RulerUnit[]
          {
            RulerUnit.Pixel,
            RulerUnit.Millimeter,
            RulerUnit.Centimeter,
            RulerUnit.Inch,
            RulerUnit.Point
          };

          foreach (RulerUnit unit in units)
          {
            box.RulerUnit = unit;
            foreach (int zoom in zooms)
            {
              box.InnerImageBox.Zoom = zoom;
              box.InvalidateRulers();
              box.TestHorizontalRuler.SimulatePaint(g, box.TestHorizontalRuler.ClientRectangle);
              box.TestVerticalRuler.SimulatePaint(g, box.TestVerticalRuler.ClientRectangle);
            }
          }
        }
      });
    }

    private sealed class PlainInnerImageBox : CyotekImageBox
    {
      public void SimulateMouseMove(MouseEventArgs e)
      {
        this.OnMouseMove(e);
      }
    }

    private sealed class CustomInnerImageBoxHost : DotsImageBox
    {
      protected override CyotekImageBox CreateInnerImageBox()
      {
        return new PlainInnerImageBox();
      }
    }

    [Fact]
    public void CustomNonHostInnerImageBox_FallsBackToMouseMoveForRulerCursor()
    {
      RunOnStaThread(() =>
      {
        using (CustomInnerImageBoxHost box = new CustomInnerImageBoxHost())
        {
          box.ShowHorizontalRuler = true;
          box.ShowVerticalRuler = true;
          PlainInnerImageBox inner = (PlainInnerImageBox)box.InnerImageBox;
          inner.SimulateMouseMove(new MouseEventArgs(MouseButtons.None, 0, 42, 77, 0));

          Assert.Equal(box.HorizontalRuler.ActiveTrackStart + 42, box.HorizontalRuler.CursorPosition);
          Assert.Equal(box.VerticalRuler.ActiveTrackStart + 77, box.VerticalRuler.CursorPosition);
        }
      });
    }
  }
}
