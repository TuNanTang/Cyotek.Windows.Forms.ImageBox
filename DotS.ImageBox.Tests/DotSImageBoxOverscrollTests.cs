using System;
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
  public class DotSImageBoxOverscrollTests
  {
    private const int WM_HSCROLL = 0x0114;

    private const int WM_VSCROLL = 0x0115;

    private const int SB_BOTTOM = 7;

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

    private interface IOverscrollTestHost
    {
      bool HasHScroll { get; }

      bool HasVScroll { get; }

      void CallScrollToAxis(ScrollOrientation orientation, int value);

      void CallOnScroll(ScrollEventArgs e);

      void CallProcessMouseZoom(bool isZoomIn, Point cursorPosition);

      void CallMouseWheel(MouseEventArgs e);

      void CallKeyDown(KeyEventArgs e);

      void CallMouseDown(MouseEventArgs e);

      void CallMouseMove(MouseEventArgs e);

      void CallMouseUp(MouseEventArgs e);

      void SendScrollMessage(int msg, int scrollCode);
    }

    private sealed class OverscrollTestImageBox : DotsImageBox
    {
      public IOverscrollTestHost TestHost
      {
        get { return (IOverscrollTestHost)this.InnerImageBox; }
      }

      protected override CyotekImageBox CreateInnerImageBox()
      {
        return new OverscrollTestHostImageBox(this);
      }

      private sealed class OverscrollTestHostImageBox : HostImageBox, IOverscrollTestHost
      {
        public OverscrollTestHostImageBox(DotsImageBox owner)
          : base(owner)
        {
        }

        public bool HasHScroll
        {
          get { return this.HScroll; }
        }

        public bool HasVScroll
        {
          get { return this.VScroll; }
        }

        public void CallScrollToAxis(ScrollOrientation orientation, int value)
        {
          this.ScrollTo(orientation, value);
        }

        public void CallOnScroll(ScrollEventArgs e)
        {
          this.OnScroll(e);
        }

        public void CallProcessMouseZoom(bool isZoomIn, Point cursorPosition)
        {
          this.ProcessMouseZoom(isZoomIn, cursorPosition);
        }

        public void CallMouseWheel(MouseEventArgs e)
        {
          this.OnMouseWheel(e);
        }

        public void CallKeyDown(KeyEventArgs e)
        {
          this.OnKeyDown(e);
        }

        public void CallMouseDown(MouseEventArgs e)
        {
          this.OnMouseDown(e);
        }

        public void CallMouseMove(MouseEventArgs e)
        {
          this.OnMouseMove(e);
        }

        public void CallMouseUp(MouseEventArgs e)
        {
          this.OnMouseUp(e);
        }

        public void SendScrollMessage(int msg, int scrollCode)
        {
          Message m = Message.Create(this.Handle, msg, new IntPtr(scrollCode), IntPtr.Zero);
          this.WndProc(ref m);
        }
      }
    }

    private static Form CreateHiddenHostForm(Control child, Size clientSize)
    {
      Form form = new Form();
      form.StartPosition = FormStartPosition.Manual;
      form.Location = new Point(-2000, -2000);
      form.ShowInTaskbar = false;
      form.Opacity = 0.0;
      form.ClientSize = clientSize;
      child.Location = Point.Empty;
      child.Size = clientSize;
      form.Controls.Add(child);
      form.Show();
      Application.DoEvents();
      return form;
    }

    [Fact]
    public void DefaultsAndValidation_MatchContract()
    {
      RunOnStaThread(() =>
      {
        using (OverscrollTestImageBox box = new OverscrollTestImageBox())
        {
          int allowChangedCount = 0;
          int minChangedCount = 0;
          box.AllowOverscrollChanged += (s, e) => allowChangedCount++;
          box.OverscrollMinimumVisibleChanged += (s, e) => minChangedCount++;

          Assert.False(box.AllowOverscroll);
          Assert.Equal(32, box.OverscrollMinimumVisible);
          Assert.Equal(Point.Empty, box.GetImageOrigin());

          Assert.Throws<ArgumentOutOfRangeException>(() => box.OverscrollMinimumVisible = 0);
          Assert.Throws<ArgumentOutOfRangeException>(() => box.OverscrollMinimumVisible = -5);

          box.AllowOverscroll = true;
          box.AllowOverscroll = true;
          box.OverscrollMinimumVisible = 48;
          box.OverscrollMinimumVisible = 48;

          Assert.Equal(1, allowChangedCount);
          Assert.Equal(1, minChangedCount);
        }
      });
    }

    [Fact]
    public void LargeImage_FourEdgeClampingAndMinVisibleUpdates()
    {
      RunOnStaThread(() =>
      {
        using (Bitmap bmp = new Bitmap(800, 600))
        using (OverscrollTestImageBox box = new OverscrollTestImageBox())
        using (Form form = CreateHiddenHostForm(box, new Size(300, 240)))
        {
          box.BorderStyle = BorderStyle.None;
          box.AllowOverscroll = true;
          box.InnerImageBox.Image = bmp;

          Rectangle inside = box.InnerImageBox.GetInsideViewPort(true);
          Assert.True(box.TestHost.HasHScroll);
          Assert.True(box.TestHost.HasVScroll);

          box.SetImageOrigin(new Point(10000, 10000));
          Point expectedMax = new Point(inside.Left + inside.Width - 32, inside.Top + inside.Height - 32);
          Assert.Equal(expectedMax, box.GetImageOrigin());

          Point? observedInEvent = null;
          box.InnerImageBox.AutoScrollPositionChanged += (s, e) => observedInEvent = box.GetImageOrigin();
          box.SetImageOrigin(new Point(50, 40));
          Assert.Equal(new Point(50, 40), observedInEvent);

          box.SetImageOrigin(new Point(-10000, -10000));
          Assert.Equal(new Point(inside.Left - (800 - 32), inside.Top - (600 - 32)), box.GetImageOrigin());

          box.OverscrollMinimumVisible = 64;
          inside = box.InnerImageBox.GetInsideViewPort(true);
          Assert.Equal(new Point(inside.Left - (800 - 64), inside.Top - (600 - 64)), box.GetImageOrigin());

          box.OverscrollMinimumVisible = 1;
          box.SetImageOrigin(new Point(10000, 10000));
          inside = box.InnerImageBox.GetInsideViewPort(true);
          Assert.Equal(new Point(inside.Left + inside.Width - 1, inside.Top + inside.Height - 1), box.GetImageOrigin());
        }
      });
    }

    [Fact]
    public void SmallImage_AllowsOverscrollAndKeepsScrollbars_TinyAxisHidesScrollbar()
    {
      RunOnStaThread(() =>
      {
        using (Bitmap small = new Bitmap(100, 80))
        using (Bitmap tiny = new Bitmap(16, 16))
        using (OverscrollTestImageBox box = new OverscrollTestImageBox())
        using (Form form = CreateHiddenHostForm(box, new Size(300, 240)))
        {
          box.BorderStyle = BorderStyle.None;
          box.AllowOverscroll = true;
          box.InnerImageBox.Image = small;

          Assert.True(box.TestHost.HasHScroll);
          Assert.True(box.TestHost.HasVScroll);

          Rectangle inside = box.InnerImageBox.GetInsideViewPort(true);
          box.SetImageOrigin(new Point(5000, 5000));
          Assert.Equal(new Point(inside.Left + inside.Width - 32, inside.Top + inside.Height - 32), box.GetImageOrigin());

          box.SetImageOrigin(new Point(-5000, -5000));
          Assert.Equal(new Point(inside.Left - (100 - 32), inside.Top - (80 - 32)), box.GetImageOrigin());

          // When S <= m && C <= m, maxScroll == 0 so scrollbar hides
          box.OverscrollMinimumVisible = 32;
          box.InnerImageBox.Image = tiny;
          box.Size = new Size(16, 16);
          Application.DoEvents();
          Assert.False(box.TestHost.HasHScroll);
          Assert.False(box.TestHost.HasVScroll);
        }
      });
    }

    [Fact]
    public void ToggleAllowOverscroll_PreservesOriginWithoutJumpAndRestoresNativeRange()
    {
      RunOnStaThread(() =>
      {
        using (Bitmap small = new Bitmap(100, 80))
        using (Bitmap large = new Bitmap(800, 600))
        using (OverscrollTestImageBox box = new OverscrollTestImageBox())
        using (Form form = CreateHiddenHostForm(box, new Size(300, 240)))
        {
          box.BorderStyle = BorderStyle.None;

          // Centered small image: false -> true preserves visual origin
          box.InnerImageBox.Image = small;
          Point beforeSmall = box.GetImageOrigin();
          box.AllowOverscroll = true;
          Assert.Equal(beforeSmall, box.GetImageOrigin());

          // Overscrolled positive origin: true -> false clamps to native 0,0 (and centered)
          box.AllowOverscroll = false;
          Assert.Equal(new Size(100, 80), box.InnerImageBox.AutoScrollMinSize);

          // Scrolled large image: false -> true preserves scrolled origin
          box.InnerImageBox.Image = large;
          box.InnerImageBox.AutoScrollPosition = new Point(120, 90);
          Point beforeLarge = box.GetImageOrigin();
          Assert.Equal(new Point(-120, -90), beforeLarge);

          box.AllowOverscroll = true;
          Assert.Equal(beforeLarge, box.GetImageOrigin());

          // Back to false keeps scrolled origin inside native range
          box.SetImageOrigin(new Point(-150, -75));
          box.AllowOverscroll = false;
          Assert.Equal(new Size(800, 600), box.InnerImageBox.AutoScrollMinSize);
          Assert.Equal(new Point(-150, -75), box.GetImageOrigin());

          // Positive overscroll clamps back to 0 when disabled
          box.AllowOverscroll = true;
          box.SetImageOrigin(new Point(80, 60));
          box.AllowOverscroll = false;
          Assert.Equal(Point.Empty, box.GetImageOrigin());
        }
      });
    }

    [Fact]
    public void SizeModeAndAutoScroll_PauseAndResumeOverscroll()
    {
      RunOnStaThread(() =>
      {
        using (Bitmap bmp = new Bitmap(400, 300))
        using (OverscrollTestImageBox box = new OverscrollTestImageBox())
        using (Form form = CreateHiddenHostForm(box, new Size(300, 240)))
        {
          box.BorderStyle = BorderStyle.None;
          box.AllowOverscroll = true;
          box.InnerImageBox.AutoCenter = true;
          box.InnerImageBox.Image = bmp;
          box.SetImageOrigin(new Point(120, 100));
          Assert.Equal(new Point(120, 100), box.GetImageOrigin());

          box.InnerImageBox.SizeMode = ImageBoxSizeMode.Fit;
          Assert.False(box.TestHost.HasHScroll);
          Assert.False(box.TestHost.HasVScroll);

          box.InnerImageBox.SizeMode = ImageBoxSizeMode.Normal;
          Rectangle inside = box.InnerImageBox.GetInsideViewPort(true);
          int scaledW = (int)Math.Round(400 * box.InnerImageBox.ZoomFactor);
          int scaledH = (int)Math.Round(300 * box.InnerImageBox.ZoomFactor);
          Point expectedCenter = new Point(inside.Left + ((inside.Width - scaledW) / 2), inside.Top + ((inside.Height - scaledH) / 2));
          Assert.Equal(expectedCenter, box.GetImageOrigin());

          box.InnerImageBox.SizeMode = ImageBoxSizeMode.Stretch;
          Assert.Equal(Point.Empty, box.GetImageOrigin());
          box.InnerImageBox.SizeMode = ImageBoxSizeMode.Normal;

          box.InnerImageBox.AutoScroll = false;
          Assert.Equal(Size.Empty, box.InnerImageBox.AutoScrollMinSize);
          Assert.False(box.TestHost.HasHScroll);

          box.InnerImageBox.AutoScroll = true;
          Assert.True(box.TestHost.HasHScroll);
          Assert.True(box.TestHost.HasVScroll);
        }
      });
    }

    [Fact]
    public void ScrollToCenterAtCenterToImageZoomToRegionAndZoomToFit_AlignAccurately()
    {
      RunOnStaThread(() =>
      {
        using (Bitmap bmp = new Bitmap(800, 600))
        using (OverscrollTestImageBox box = new OverscrollTestImageBox())
        using (Form form = CreateHiddenHostForm(box, new Size(300, 240)))
        {
          box.BorderStyle = BorderStyle.None;
          box.AllowOverscroll = true;
          box.InnerImageBox.Image = bmp;

          box.InnerImageBox.ScrollTo(new Point(50, 40), new Point(150, 120));
          Assert.Equal(new Point(100, 80), box.GetImageOrigin());

          box.InnerImageBox.CenterAt(new Point(400, 300));
          Size client = box.InnerImageBox.ClientSize;
          Assert.Equal(new Point((client.Width / 2) - 400, (client.Height / 2) - 300), box.GetImageOrigin());

          box.InnerImageBox.CenterToImage();
          Rectangle inside = box.InnerImageBox.GetInsideViewPort(true);
          Assert.Equal(new Point(inside.Left + ((inside.Width - 800) / 2), inside.Top + ((inside.Height - 600) / 2)), box.GetImageOrigin());

          box.InnerImageBox.ZoomToRegion(new RectangleF(100F, 100F, 100F, 100F));
          inside = box.InnerImageBox.GetInsideViewPort(true);
          double zf = box.InnerImageBox.ZoomFactor;
          Point origin = box.GetImageOrigin();
          double projectedCenterX = origin.X + (150.0 * zf);
          double projectedCenterY = origin.Y + (150.0 * zf);
          Assert.True(Math.Abs(projectedCenterX - (inside.Left + (inside.Width / 2))) <= 1.0);
          Assert.True(Math.Abs(projectedCenterY - (inside.Top + (inside.Height / 2))) <= 1.0);

          box.InnerImageBox.ZoomToFit();
          inside = box.InnerImageBox.GetInsideViewPort(true);
          int scaledW = Convert.ToInt32(800 * box.InnerImageBox.ZoomFactor);
          int scaledH = Convert.ToInt32(600 * box.InnerImageBox.ZoomFactor);
          Assert.True(scaledW <= inside.Width);
          Assert.True(scaledH <= inside.Height);
          Rectangle vp = box.InnerImageBox.GetImageViewPort();
          Assert.Equal(scaledW, vp.Width);
          Assert.Equal(scaledH, vp.Height);
          Assert.Equal(new Point(inside.Left + ((inside.Width - scaledW) / 2), inside.Top + ((inside.Height - scaledH) / 2)), box.GetImageOrigin());
        }
      });
    }

    [Fact]
    public void ScrollbarOvershoot_ClampsOriginAndWritesBackWin32ThumbPosition()
    {
      RunOnStaThread(() =>
      {
        using (Bitmap bmp = new Bitmap(800, 600))
        using (OverscrollTestImageBox box = new OverscrollTestImageBox())
        using (Form form = CreateHiddenHostForm(box, new Size(300, 240)))
        {
          box.BorderStyle = BorderStyle.None;
          box.AllowOverscroll = true;
          box.InnerImageBox.Image = bmp;

          Rectangle inside = box.InnerImageBox.GetInsideViewPort(true);
          OverscrollAxisMetrics mx = OverscrollCalculator.ComputeAxis(inside.Left, inside.Width, 0, 800, 32);

          box.TestHost.CallScrollToAxis(ScrollOrientation.HorizontalScroll, int.MaxValue);
          Assert.Equal(mx.MinOrigin, box.GetImageOrigin().X);
          Assert.Equal(mx.MaxScroll, box.InnerImageBox.HorizontalScroll.Value);

          // Simulate Win32 WM_HSCROLL SB_BOTTOM which writes maxScroll + 1 into Win32 SCROLLINFO.nPos before OnScroll
          box.TestHost.SendScrollMessage(WM_HSCROLL, SB_BOTTOM);
          Assert.Equal(mx.MinOrigin, box.GetImageOrigin().X);
          Assert.Equal(mx.MaxScroll, box.InnerImageBox.HorizontalScroll.Value);

          box.TestHost.CallOnScroll(new ScrollEventArgs(ScrollEventType.ThumbTrack, mx.MaxScroll, mx.MaxScroll + 2, ScrollOrientation.HorizontalScroll));
          box.TestHost.CallOnScroll(new ScrollEventArgs(ScrollEventType.EndScroll, 0, 0, ScrollOrientation.HorizontalScroll));
          Assert.Equal(mx.MinOrigin, box.GetImageOrigin().X);
          Assert.Equal(mx.MaxScroll, box.InnerImageBox.HorizontalScroll.Value);

          // Vertical scrollbar overshoot as well
          OverscrollAxisMetrics my = OverscrollCalculator.ComputeAxis(inside.Top, inside.Height, 0, 600, 32);
          box.TestHost.CallScrollToAxis(ScrollOrientation.VerticalScroll, int.MaxValue);
          Assert.Equal(my.MinOrigin, box.GetImageOrigin().Y);
          Assert.Equal(my.MaxScroll, box.InnerImageBox.VerticalScroll.Value);

          box.TestHost.SendScrollMessage(WM_VSCROLL, SB_BOTTOM);
          Assert.Equal(my.MinOrigin, box.GetImageOrigin().Y);
          Assert.Equal(my.MaxScroll, box.InnerImageBox.VerticalScroll.Value);
        }
      });
    }

    [Fact]
    public void ZoomAnchoring_CoversWheelBlankAreaCenterDirectShortcutsFitStretchAndNonPreserving()
    {
      RunOnStaThread(() =>
      {
        using (Bitmap bmp = new Bitmap(800, 600))
        using (OverscrollTestImageBox box = new OverscrollTestImageBox())
        using (Form form = CreateHiddenHostForm(box, new Size(320, 260)))
        {
          box.BorderStyle = BorderStyle.None;
          box.AllowOverscroll = true;
          box.InnerImageBox.Image = bmp;

          // 1. Wheel zoom anchored in top-left blank area (negative image coords)
          box.SetImageOrigin(new Point(180, 140));
          Point blankCursor = new Point(40, 30);
          double beforeZoom = box.InnerImageBox.ZoomFactor;
          double blankImgX = (blankCursor.X - 180.0) / beforeZoom;
          double blankImgY = (blankCursor.Y - 140.0) / beforeZoom;
          Assert.True(blankImgX < 0 && blankImgY < 0);

          // Use a mild zoom where unclamped result stays in bounds
          box.InnerImageBox.Zoom = 200;
          box.SetImageOrigin(new Point(120, 90));
          blankCursor = new Point(100, 75);
          blankImgX = (blankCursor.X - 120.0) / 2.0;
          blankImgY = (blankCursor.Y - 90.0) / 2.0;
          box.TestHost.CallMouseWheel(new MouseEventArgs(MouseButtons.None, 0, blankCursor.X, blankCursor.Y, SystemInformation.MouseWheelScrollDelta));
          double afterZoom = box.InnerImageBox.ZoomFactor;
          Point afterOrigin = box.GetImageOrigin();
          Assert.True(Math.Abs((afterOrigin.X + (blankImgX * afterZoom)) - blankCursor.X) <= 1.0);
          Assert.True(Math.Abs((afterOrigin.Y + (blankImgY * afterZoom)) - blankCursor.Y) <= 1.0);

          // 2. Multi-spin wheel zoom preserves original anchor
          box.InnerImageBox.Zoom = 100;
          box.SetImageOrigin(new Point(-100, -80));
          Point cursor = new Point(120, 90);
          double imgX = (cursor.X - (-100.0)) / 1.0;
          double imgY = (cursor.Y - (-80.0)) / 1.0;
          box.TestHost.CallMouseWheel(new MouseEventArgs(MouseButtons.None, 0, cursor.X, cursor.Y, SystemInformation.MouseWheelScrollDelta * 3));
          afterZoom = box.InnerImageBox.ZoomFactor;
          afterOrigin = box.GetImageOrigin();
          Assert.True(afterZoom > 1.0);
          Assert.True(Math.Abs((afterOrigin.X + (imgX * afterZoom)) - cursor.X) <= 1.0);
          Assert.True(Math.Abs((afterOrigin.Y + (imgY * afterZoom)) - cursor.Y) <= 1.0);

          // 3. ZoomIn(true) / ZoomOut(true) anchor viewport center
          box.InnerImageBox.Zoom = 100;
          box.SetImageOrigin(new Point(-200, -150));
          Rectangle inside = box.InnerImageBox.GetInsideViewPort(true);
          Point center = new Point(inside.Left + (inside.Width / 2), inside.Top + (inside.Height / 2));
          double cImgX = (center.X - (-200.0)) / 1.0;
          double cImgY = (center.Y - (-150.0)) / 1.0;
          box.InnerImageBox.ZoomIn(true);
          afterZoom = box.InnerImageBox.ZoomFactor;
          afterOrigin = box.GetImageOrigin();
          Assert.True(Math.Abs((afterOrigin.X + (cImgX * afterZoom)) - center.X) <= 1.0);
          Assert.True(Math.Abs((afterOrigin.Y + (cImgY * afterZoom)) - center.Y) <= 1.0);

          // 4. Direct Zoom assignment anchors viewport center
          box.InnerImageBox.Zoom = 300;
          afterZoom = box.InnerImageBox.ZoomFactor;
          afterOrigin = box.GetImageOrigin();
          Assert.True(Math.Abs((afterOrigin.X + (cImgX * afterZoom)) - center.X) <= 1.5);
          Assert.True(Math.Abs((afterOrigin.Y + (cImgY * afterZoom)) - center.Y) <= 1.5);

          // 5. Keyboard shortcut Oemplus / OemMinus anchors viewport center
          box.InnerImageBox.Zoom = 100;
          box.SetImageOrigin(new Point(-150, -120));
          inside = box.InnerImageBox.GetInsideViewPort(true);
          center = new Point(inside.Left + (inside.Width / 2), inside.Top + (inside.Height / 2));
          cImgX = center.X - (-150.0);
          cImgY = center.Y - (-120.0);
          box.TestHost.CallKeyDown(new KeyEventArgs(Keys.Oemplus));
          afterZoom = box.InnerImageBox.ZoomFactor;
          afterOrigin = box.GetImageOrigin();
          Assert.True(afterZoom > 1.0);
          Assert.True(Math.Abs((afterOrigin.X + (cImgX * afterZoom)) - center.X) <= 1.0);
          Assert.True(Math.Abs((afterOrigin.Y + (cImgY * afterZoom)) - center.Y) <= 1.0);

          // 6. ZoomIn(false) / ZoomOut(false) keep logical origin without recentering
          box.InnerImageBox.Zoom = 100;
          Point fixedOrigin = new Point(-123, -87);
          box.SetImageOrigin(fixedOrigin);
          box.InnerImageBox.ZoomIn(false);
          Assert.Equal(fixedOrigin, box.GetImageOrigin());
          box.InnerImageBox.ZoomOut(false);
          Assert.Equal(fixedOrigin, box.GetImageOrigin());

          // 7. From SizeMode.Fit / Stretch -> ProcessMouseZoom transitions smoothly with anchor
          box.InnerImageBox.SizeMode = ImageBoxSizeMode.Fit;
          Rectangle fitVp = box.InnerImageBox.GetImageViewPort();
          double fitZoom = box.InnerImageBox.ZoomFactor;
          Point fitAnchor = new Point(fitVp.Left + (fitVp.Width / 3), fitVp.Top + (fitVp.Height / 3));
          double fitImgX = (fitAnchor.X - fitVp.Left) / fitZoom;
          double fitImgY = (fitAnchor.Y - fitVp.Top) / fitZoom;
          box.TestHost.CallProcessMouseZoom(true, fitAnchor);
          Assert.Equal(ImageBoxSizeMode.Normal, box.InnerImageBox.SizeMode);
          afterZoom = box.InnerImageBox.ZoomFactor;
          afterOrigin = box.GetImageOrigin();
          Assert.True(Math.Abs((afterOrigin.X + (fitImgX * afterZoom)) - fitAnchor.X) <= 1.0);
          Assert.True(Math.Abs((afterOrigin.Y + (fitImgY * afterZoom)) - fitAnchor.Y) <= 1.0);

          box.InnerImageBox.SizeMode = ImageBoxSizeMode.Stretch;
          Rectangle stretchVp = box.InnerImageBox.GetImageViewPort();
          double sx = stretchVp.Width / 800.0;
          double sy = stretchVp.Height / 600.0;
          Point stretchAnchor = new Point(stretchVp.Left + (stretchVp.Width / 2), stretchVp.Top + (stretchVp.Height / 2));
          double stImgX = (stretchAnchor.X - stretchVp.Left) / sx;
          double stImgY = (stretchAnchor.Y - stretchVp.Top) / sy;
          box.InnerImageBox.ZoomIn(true);
          Assert.Equal(ImageBoxSizeMode.Normal, box.InnerImageBox.SizeMode);
          afterZoom = box.InnerImageBox.ZoomFactor;
          afterOrigin = box.GetImageOrigin();
          Assert.True(Math.Abs((afterOrigin.X + (stImgX * afterZoom)) - stretchAnchor.X) <= 1.0);
          Assert.True(Math.Abs((afterOrigin.Y + (stImgY * afterZoom)) - stretchAnchor.Y) <= 1.0);
        }
      });
    }

    [Fact]
    public void ResizeTinyViewportAndMinimize_PreservesOriginWithoutCrashing()
    {
      RunOnStaThread(() =>
      {
        using (Bitmap bmp = new Bitmap(800, 600))
        using (OverscrollTestImageBox box = new OverscrollTestImageBox())
        using (Form form = CreateHiddenHostForm(box, new Size(300, 240)))
        {
          box.BorderStyle = BorderStyle.None;
          box.AllowOverscroll = true;
          box.InnerImageBox.Image = bmp;

          Point savedOrigin = new Point(120, 95);
          box.SetImageOrigin(savedOrigin);
          Assert.Equal(savedOrigin, box.GetImageOrigin());

          // Enlarge keeps screen origin fixed
          box.Size = new Size(420, 360);
          Assert.Equal(savedOrigin, box.GetImageOrigin());

          // Toggle rulers keeps screen origin fixed
          box.ShowHorizontalRuler = true;
          box.ShowVerticalRuler = true;
          Assert.Equal(savedOrigin, box.GetImageOrigin());
          box.ShowHorizontalRuler = false;
          box.ShowVerticalRuler = false;
          Assert.Equal(savedOrigin, box.GetImageOrigin());

          // Shrink clamps to minVisible
          box.Size = new Size(120, 100);
          Rectangle smallInside = box.InnerImageBox.GetInsideViewPort(true);
          Point clampedOrigin = box.GetImageOrigin();
          Assert.Equal(smallInside.Left + smallInside.Width - 32, clampedOrigin.X);
          Assert.Equal(smallInside.Top + smallInside.Height - 32, clampedOrigin.Y);

          // 16x16 & 17x17 starting with no pre-existing scrollbars (inside shrinks to <= 0 on round 1 -> cleaned on round 2)
          box.AllowOverscroll = false;
          box.InnerImageBox.AutoScroll = false;
          box.InnerImageBox.AutoScrollMinSize = Size.Empty;
          box.Size = new Size(17, 17);
          box.InnerImageBox.AutoScroll = true;
          box.AllowOverscroll = true;
          Assert.Equal(Size.Empty, box.InnerImageBox.AutoScrollMinSize);

          // Restore and verify 120x100 -> 17x17 -> 16x16 -> 0x0 -> 300x240 preserves origin
          box.Size = new Size(300, 240);
          box.SetImageOrigin(clampedOrigin);
          Assert.Equal(clampedOrigin, box.GetImageOrigin());

          box.Size = new Size(17, 17);
          Assert.Equal(Size.Empty, box.InnerImageBox.AutoScrollMinSize);

          box.Size = new Size(16, 16);
          Assert.Equal(Size.Empty, box.InnerImageBox.AutoScrollMinSize);

          // Minimize (0x0) preserves tracked origin
          box.Size = Size.Empty;

          // Restore recovers origin
          box.Size = new Size(300, 240);
          Assert.Equal(clampedOrigin, box.GetImageOrigin());
        }
      });
    }

    [Fact]
    public void ImageChangeVirtualModeAndBeginEndUpdate_FollowAutoCenter()
    {
      RunOnStaThread(() =>
      {
        using (Bitmap bmp1 = new Bitmap(400, 300))
        using (Bitmap bmp2 = new Bitmap(200, 100))
        using (OverscrollTestImageBox box = new OverscrollTestImageBox())
        using (Form form = CreateHiddenHostForm(box, new Size(300, 240)))
        {
          box.BorderStyle = BorderStyle.None;
          box.AllowOverscroll = true;
          box.InnerImageBox.AutoCenter = true;
          box.InnerImageBox.Image = bmp1;
          box.SetImageOrigin(new Point(150, 120));

          // Replacing image resets per AutoCenter = true
          box.InnerImageBox.Image = bmp2;
          Rectangle inside = box.InnerImageBox.GetInsideViewPort(true);
          Assert.Equal(new Point(inside.Left + ((inside.Width - 200) / 2), inside.Top + ((inside.Height - 100) / 2)), box.GetImageOrigin());

          // VirtualMode with AutoCenter = false pins to inside.Location
          box.InnerImageBox.AutoCenter = false;
          box.InnerImageBox.BeginUpdate();
          box.InnerImageBox.VirtualSize = new Size(500, 400);
          box.InnerImageBox.VirtualMode = true;
          box.InnerImageBox.EndUpdate();

          inside = box.InnerImageBox.GetInsideViewPort(true);
          Assert.Equal(inside.Location, box.GetImageOrigin());
        }
      });
    }

    [Fact]
    public void SelectionCoordinatesPixelGridAndRulers_AlignInOverscroll()
    {
      RunOnStaThread(() =>
      {
        using (Bitmap bmp = new Bitmap(200, 150))
        using (OverscrollTestImageBox box = new OverscrollTestImageBox())
        using (Form form = CreateHiddenHostForm(box, new Size(400, 320)))
        {
          box.BorderStyle = BorderStyle.None;
          box.ShowHorizontalRuler = true;
          box.ShowVerticalRuler = true;
          box.AllowOverscroll = true;
          box.InnerImageBox.Image = bmp;
          box.SetImageOrigin(new Point(180, 120));

          // Ruler negative coordinate mapping
          Assert.Equal(box.HorizontalRuler.ActiveTrackStart + 180.0, box.HorizontalRuler.OriginInRuler, 6);
          Assert.Equal(box.VerticalRuler.ActiveTrackStart + 120.0, box.VerticalRuler.OriginInRuler, 6);
          Assert.Equal(-100.0, box.InnerClientToImage(Orientation.Horizontal, 80), 6);
          Assert.Equal(180.0, box.ImageToInnerClient(Orientation.Horizontal, 0), 6);

          // GetOffsetPoint / GetOffsetRectangle
          box.InnerImageBox.Zoom = 200;
          box.SetImageOrigin(new Point(100, 80));
          Assert.Equal(new PointF(120F, 110F), box.InnerImageBox.GetOffsetPoint(new PointF(10F, 15F)));
          Assert.Equal(new RectangleF(120F, 110F, 40F, 20F), box.InnerImageBox.GetOffsetRectangle(new RectangleF(10F, 15F, 20F, 10F)));
          Assert.Equal(new Rectangle(120, 110, 40, 20), box.InnerImageBox.GetOffsetRectangle(new Rectangle(10, 15, 20, 10)));

          // PointToImage uses Math.Floor in negative area
          Assert.Equal(new Point(-1, -1), box.InnerImageBox.PointToImage(new Point(99, 79), false));
          Assert.Equal(Point.Empty, box.InnerImageBox.PointToImage(new Point(99, 79), true));

          // Selection entirely in blank top-left area clips to RectangleF.Empty
          box.InnerImageBox.SelectionMode = ImageBoxSelectionMode.Rectangle;
          box.InnerImageBox.LimitSelectionToImage = true;
          box.InnerImageBox.UsePixelAlignedSelection = false;
          box.TestHost.CallMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0));
          box.TestHost.CallMouseMove(new MouseEventArgs(MouseButtons.Left, 0, 50, 50, 0));
          box.TestHost.CallMouseUp(new MouseEventArgs(MouseButtons.Left, 1, 50, 50, 0));
          Assert.Equal(RectangleF.Empty, box.InnerImageBox.SelectionRegion);

          // Sub-pixel selection crossing left/top border clips to true intersection
          box.TestHost.CallMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 80, 60, 0));
          box.TestHost.CallMouseMove(new MouseEventArgs(MouseButtons.Left, 0, 120, 100, 0));
          box.TestHost.CallMouseUp(new MouseEventArgs(MouseButtons.Left, 1, 120, 100, 0));
          Assert.Equal(new RectangleF(0F, 0F, 10F, 10F), box.InnerImageBox.SelectionRegion);

          // Pixel-aligned selection inside image
          box.InnerImageBox.UsePixelAlignedSelection = true;
          box.TestHost.CallMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 102, 82, 0));
          box.TestHost.CallMouseMove(new MouseEventArgs(MouseButtons.Left, 0, 107, 87, 0));
          box.TestHost.CallMouseUp(new MouseEventArgs(MouseButtons.Left, 1, 107, 87, 0));
          Assert.Equal(new RectangleF(1F, 1F, 3F, 3F), box.InnerImageBox.SelectionRegion);

          // Pixel grid painting at 1600% with origin inside viewport throws no exceptions
          box.InnerImageBox.Zoom = 1600;
          box.InnerImageBox.ShowPixelGrid = true;
          box.SetImageOrigin(new Point(150, 120));
          using (Bitmap render = new Bitmap(box.Width, box.Height))
          {
            box.DrawToBitmap(render, new Rectangle(Point.Empty, render.Size));
          }
        }
      });
    }

    [Fact]
    public void PaddingAndPreShowOrigin_AreRespected()
    {
      RunOnStaThread(() =>
      {
        using (Bitmap bmp = new Bitmap(500, 400))
        using (OverscrollTestImageBox box = new OverscrollTestImageBox())
        {
          box.BorderStyle = BorderStyle.None;
          box.InnerImageBox.Padding = new Padding(10, 12, 14, 16);
          box.AllowOverscroll = true;
          box.InnerImageBox.Image = bmp;
          box.SetImageOrigin(new Point(85, 70));

          using (Form form = CreateHiddenHostForm(box, new Size(340, 280)))
          {
            Assert.Equal(new Point(85, 70), box.GetImageOrigin());

            Rectangle inside = box.InnerImageBox.GetInsideViewPort(true);
            box.SetImageOrigin(new Point(-10000, -10000));
            Assert.Equal(new Point(inside.Left - (500 - 32), inside.Top - (400 - 32)), box.GetImageOrigin());

            box.SetImageOrigin(new Point(10000, 10000));
            Assert.Equal(new Point(inside.Left + inside.Width - 32, inside.Top + inside.Height - 32), box.GetImageOrigin());
          }
        }
      });
    }
  }
}
