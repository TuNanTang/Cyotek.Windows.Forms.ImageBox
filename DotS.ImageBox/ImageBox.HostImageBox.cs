using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Cyotek.Windows.Forms;
using CyotekImageBox = Cyotek.Windows.Forms.ImageBox;

namespace DotS
{
  public partial class ImageBox
  {
    /// <summary>
    /// Thin subclass of <see cref="Cyotek.Windows.Forms.ImageBox" /> created by default via <see cref="CreateInnerImageBox" /> to forward interceptable input hooks, custom cursor transitions, and ruler-area wheel blocking.
    /// </summary>
    protected class HostImageBox : CyotekImageBox
    {
      private readonly ImageBox _owner;

      private bool _suppressMouseUp;

      private bool _hasCustomCursor;

      private bool _allowOverscroll;

      private int _minimumVisible;

      private OverscrollAxisMetrics _metricsX;

      private OverscrollAxisMetrics _metricsY;

      private bool _isOverscrollConfigured;

      private bool _hasTrackedOrigin;

      private Point _trackedOrigin;

      private double _trackedZoomFactor;

      private bool _isAdjustingOverscroll;

      private bool _pendingResetOrigin;

      private bool _pendingLayoutOnEndUpdate;

      private ImageBoxSizeMode _lastSizeMode;

      private bool _wasViewSizeEmpty;

      private int _zoomAnchorDepth;

      private bool _hasExplicitZoomAnchor;

      private Point _zoomAnchorScreen;

      private double _zoomAnchorImageX;

      private double _zoomAnchorImageY;

      private bool _suppressBaseScrollTo;

      private int _suppressImplicitZoomAnchor;

      private bool _isClampingScrollThumb;

      private Point _selectionStartClient;

      /// <summary>
      /// Initializes a new instance of the <see cref="HostImageBox" /> class.
      /// </summary>
      /// <param name="owner">The owning <see cref="ImageBox" /> container control.</param>
      /// <exception cref="ArgumentNullException"><paramref name="owner" /> is <c>null</c>.</exception>
      public HostImageBox(ImageBox owner)
      {
        if (owner == null)
        {
          throw new ArgumentNullException("owner");
        }

        _owner = owner;
        _minimumVisible = OverscrollCalculator.DefaultMinimumVisible;
        _trackedZoomFactor = this.ZoomFactor;
        _lastSizeMode = this.SizeMode;
        _wasViewSizeEmpty = true;
      }

      internal bool IsOverscrollActive
      {
        get
        {
          return _allowOverscroll
            && _isOverscrollConfigured
            && _metricsX.IsValid
            && _metricsY.IsValid
            && this.SizeMode == ImageBoxSizeMode.Normal
            && this.AutoScroll
            && !this.ViewSize.IsEmpty;
        }
      }

      internal void SetOverscrollOptions(bool allowOverscroll, int minimumVisible)
      {
        if (minimumVisible < 1)
        {
          throw new ArgumentOutOfRangeException("minimumVisible", minimumVisible, "minimumVisible must be at least 1.");
        }

        bool allowChanged = _allowOverscroll != allowOverscroll;
        bool minVisibleChanged = _minimumVisible != minimumVisible;
        _minimumVisible = minimumVisible;

        if (!allowChanged && !minVisibleChanged)
        {
          return;
        }

        if (allowChanged && allowOverscroll)
        {
          Size viewSize = this.ViewSize;
          if (!viewSize.IsEmpty && this.SizeMode == ImageBoxSizeMode.Normal && this.AutoScroll)
          {
            Rectangle baseViewport = base.GetImageViewPort();
            Point scrollPos = this.AutoScrollPosition;
            _trackedOrigin = new Point(baseViewport.Left + scrollPos.X, baseViewport.Top + scrollPos.Y);
            _trackedZoomFactor = this.ZoomFactor;
            _hasTrackedOrigin = true;
            _pendingResetOrigin = false;
          }
          else
          {
            _hasTrackedOrigin = false;
            _pendingResetOrigin = true;
            _trackedZoomFactor = this.ZoomFactor;
          }

          _allowOverscroll = true;
          this.RequestOverscrollLayout();
          return;
        }

        if (allowChanged && !allowOverscroll)
        {
          bool wasConfigured = _isOverscrollConfigured;
          Point currentOrigin = wasConfigured ? this.ComputeCurrentLogicalOrigin() : Point.Empty;

          _allowOverscroll = false;
          _isOverscrollConfigured = false;
          _metricsX = default(OverscrollAxisMetrics);
          _metricsY = default(OverscrollAxisMetrics);
          _hasTrackedOrigin = false;
          _pendingResetOrigin = false;

          if (this.ViewSize.IsEmpty || !this.AutoScroll)
          {
            this.ClearOverscrollScrollbars();
          }

          if (this.AllowPainting)
          {
            this.AdjustLayout();
          }
          else
          {
            _pendingLayoutOnEndUpdate = true;
          }

          if (wasConfigured && !this.ViewSize.IsEmpty && this.SizeMode == ImageBoxSizeMode.Normal && this.AutoScroll)
          {
            Rectangle inside = this.GetInsideViewPort(true);
            Point nativeScroll = new Point(
              Math.Max(0, inside.Left - currentOrigin.X),
              Math.Max(0, inside.Top - currentOrigin.Y));
            this.AutoScrollPosition = nativeScroll;
          }

          this.NotifyOwnerOverscrollChanged();
          this.Invalidate();
          return;
        }

        if (_allowOverscroll)
        {
          this.RequestOverscrollLayout();
        }
      }

      internal bool TryGetOverscrollOrigin(out Point origin)
      {
        if (this.IsOverscrollActive)
        {
          if (_isAdjustingOverscroll && _hasTrackedOrigin)
          {
            origin = _trackedOrigin;
          }
          else
          {
            origin = this.ComputeCurrentLogicalOrigin();
          }

          return true;
        }

        origin = Point.Empty;
        return false;
      }

      internal void SetImageOrigin(Point innerClientOrigin)
      {
        if (this.IsOverscrollActive)
        {
          this.SetImageOriginCore(innerClientOrigin);
          return;
        }

        if (_allowOverscroll)
        {
          _trackedOrigin = innerClientOrigin;
          _trackedZoomFactor = this.ZoomFactor;
          _hasTrackedOrigin = true;
          _pendingResetOrigin = false;
        }
      }

      /// <summary>
      /// Gets or sets which control borders are docked to its parent control. Hidden because layout is managed by <see cref="ImageBox" />.
      /// </summary>
      /// <value>One of the <see cref="DockStyle" /> values.</value>
      [Browsable(false)]
      [EditorBrowsable(EditorBrowsableState.Never)]
      [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
      public override DockStyle Dock
      {
        get { return base.Dock; }
        set { base.Dock = value; }
      }

      /// <summary>
      /// Gets or sets a value indicating whether the control automatically resizes to fit its contents. Hidden because layout is managed by <see cref="ImageBox" />.
      /// </summary>
      /// <value><c>true</c> if auto-sizing is enabled; otherwise, <c>false</c>.</value>
      [Browsable(false)]
      [EditorBrowsable(EditorBrowsableState.Never)]
      [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
      public override bool AutoSize
      {
        get { return base.AutoSize; }
        set { base.AutoSize = value; }
      }

      /// <summary>
      /// Gets a cursor suitable for the current state of the control, allowing the owning <see cref="ImageBox" /> to override it.
      /// </summary>
      /// <param name="location">The mouse cursor position in client coordinates.</param>
      /// <returns>The <see cref="Cursor" /> to display.</returns>
      protected override Cursor GetCursor(Point location)
      {
        Cursor customCursor = _owner.InvokeGetInnerCursor(location);
        if (customCursor != null)
        {
          _hasCustomCursor = true;
          if (this.Cursor != customCursor)
          {
            this.Cursor = customCursor;
          }

          return customCursor;
        }

        if (_hasCustomCursor)
        {
          _hasCustomCursor = false;
          this.Cursor = Cursors.Default;
        }

        return base.GetCursor(location);
      }

      /// <summary>
      /// Raises the <see cref="Control.MouseDown" /> event unless intercepted by <see cref="ImageBox.OnInnerMouseDown" />.
      /// </summary>
      /// <param name="e">A <see cref="MouseEventArgs" /> that contains the event data.</param>
      protected override void OnMouseDown(MouseEventArgs e)
      {
        if (_owner.InvokeInnerMouseDown(e))
        {
          _suppressMouseUp = true;
          return;
        }

        base.OnMouseDown(e);
      }

      /// <summary>
      /// Updates ruler cursor indicators directly and raises <see cref="Control.MouseMove" /> unless intercepted by <see cref="ImageBox.OnInnerMouseMove" />.
      /// </summary>
      /// <param name="e">A <see cref="MouseEventArgs" /> that contains the event data.</param>
      protected override void OnMouseMove(MouseEventArgs e)
      {
        _owner.UpdateCursorIndicatorsFromInner(e.Location);

        if (_owner.InvokeInnerMouseMove(e))
        {
          Cursor customCursor = _owner.InvokeGetInnerCursor(e.Location);
          if (customCursor != null)
          {
            _hasCustomCursor = true;
            if (this.Cursor != customCursor)
            {
              this.Cursor = customCursor;
            }
          }
          else if (_hasCustomCursor)
          {
            _hasCustomCursor = false;
            this.Cursor = Cursors.Default;
          }

          return;
        }

        if (_hasCustomCursor && _owner.InvokeGetInnerCursor(e.Location) == null)
        {
          _hasCustomCursor = false;
          this.Cursor = Cursors.Default;
        }

        base.OnMouseMove(e);
      }

      /// <summary>
      /// Raises the <see cref="Control.MouseUp" /> event unless suppressed or intercepted by <see cref="ImageBox.OnInnerMouseUp" />.
      /// </summary>
      /// <param name="e">A <see cref="MouseEventArgs" /> that contains the event data.</param>
      protected override void OnMouseUp(MouseEventArgs e)
      {
        if (_suppressMouseUp)
        {
          _suppressMouseUp = false;
          _owner.InvokeInnerMouseUp(e);
          return;
        }

        if (_owner.InvokeInnerMouseUp(e))
        {
          return;
        }

        base.OnMouseUp(e);
      }

      /// <summary>
      /// Raises the <see cref="Control.MouseCaptureChanged" /> event after resetting transient suppression and custom cursor state.
      /// </summary>
      /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
      protected override void OnMouseCaptureChanged(EventArgs e)
      {
        _suppressMouseUp = false;
        if (_hasCustomCursor)
        {
          _hasCustomCursor = false;
          this.Cursor = Cursors.Default;
        }

        _owner.InvokeInnerMouseCaptureChanged(e);
        base.OnMouseCaptureChanged(e);
      }

      /// <summary>
      /// Raises the <see cref="Control.MouseLeave" /> event after resetting any active custom cursor state.
      /// </summary>
      /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
      protected override void OnMouseLeave(EventArgs e)
      {
        if (_hasCustomCursor)
        {
          _hasCustomCursor = false;
          this.Cursor = Cursors.Default;
        }

        base.OnMouseLeave(e);
      }

      /// <summary>
      /// Raises the <see cref="Control.KeyDown" /> event unless intercepted by <see cref="ImageBox.OnInnerKeyDown" />.
      /// </summary>
      /// <param name="e">A <see cref="KeyEventArgs" /> that contains the event data.</param>
      protected override void OnKeyDown(KeyEventArgs e)
      {
        if (_owner.InvokeInnerKeyDown(e))
        {
          e.Handled = true;
          return;
        }

        base.OnKeyDown(e);
      }

      /// <summary>
      /// Blocks mouse wheel scrolling and zooming when the pointer lies over a visible ruler or corner region, and anchors overscroll wheel zoom at the cursor in floating-point image coordinates.
      /// </summary>
      /// <param name="e">A <see cref="MouseEventArgs" /> that contains the event data.</param>
      protected override void OnMouseWheel(MouseEventArgs e)
      {
        if (this.IsHandleCreated && _owner != null && _owner.IsHandleCreated)
        {
          Point hostPoint = _owner.PointToClient(this.PointToScreen(e.Location));
          if (_owner.HitTestRuler(hostPoint) != RulerRegion.None)
          {
            HandledMouseEventArgs handledArgs = e as HandledMouseEventArgs;
            if (handledArgs != null)
            {
              handledArgs.Handled = true;
            }

            return;
          }
        }

        int wheelDelta = SystemInformation.MouseWheelScrollDelta;
        int spins = wheelDelta != 0 ? Math.Abs(e.Delta / wheelDelta) : 0;
        bool isWheelZoom = this.AllowZoom
          && this.SizeMode == ImageBoxSizeMode.Normal
          && spins > 0
          && (this.MouseWheelMode == ImageBoxMouseWheelMode.Zoom
            || (this.MouseWheelMode == ImageBoxMouseWheelMode.ScrollAndZoom && Control.ModifierKeys == Keys.Control));

        if (isWheelZoom && this.ShouldCaptureZoomAnchor())
        {
          bool batchUpdate = spins > 1;
          this.EnterZoomAnchorScope(e.Location);
          try
          {
            if (batchUpdate)
            {
              this.BeginUpdate();
              try
              {
                base.OnMouseWheel(e);
              }
              finally
              {
                this.EndUpdate();
              }
            }
            else
            {
              base.OnMouseWheel(e);
            }
          }
          finally
          {
            this.ExitZoomAnchorScope();
          }

          return;
        }

        base.OnMouseWheel(e);
      }

      /// <summary>
      /// Resets the viewport to show the center of the image, accounting for symmetric overscroll padding when active.
      /// </summary>
      public override void CenterToImage()
      {
        if (this.IsOverscrollActive)
        {
          this.SetImageOriginCore(new Point(_metricsX.CenteredOrigin, _metricsY.CenteredOrigin));
          return;
        }

        base.CenterToImage();
      }

      /// <summary>
      /// Enables redrawing of the image box and reconciles overscroll layout when leaving a batched update block.
      /// </summary>
      public override void EndUpdate()
      {
        bool wasBlocked = !this.AllowPainting;
        base.EndUpdate();

        if (wasBlocked && this.AllowPainting && (_allowOverscroll || _isOverscrollConfigured || _pendingLayoutOnEndUpdate))
        {
          _pendingLayoutOnEndUpdate = false;
          this.AdjustLayout();
        }
      }

      /// <summary>
      /// Gets the visible image viewport rectangle in client coordinates, clipped to the inside viewport when overscroll is active.
      /// </summary>
      /// <returns>The visible image rectangle, or <see cref="Rectangle.Empty" /> when no image area is visible.</returns>
      public override Rectangle GetImageViewPort()
      {
        if (!this.IsOverscrollActive)
        {
          return base.GetImageViewPort();
        }

        Rectangle inside = this.GetInsideViewPort(true);
        Point origin = this.ComputeCurrentLogicalOrigin();
        Size scaledSize = new Size(this.ScaledImageWidth, this.ScaledImageHeight);
        return OverscrollCalculator.ComputeVisibleViewport(inside, origin, scaledSize);
      }

      /// <summary>
      /// Gets the source image region corresponding to the visible viewport, clamped to non-negative bounds inside <see cref="Cyotek.Windows.Forms.ImageBox.ViewSize" /> when overscroll is active.
      /// </summary>
      /// <returns>The source image rectangle in image pixels.</returns>
      public override RectangleF GetSourceImageRegion()
      {
        if (!this.IsOverscrollActive)
        {
          return base.GetSourceImageRegion();
        }

        Rectangle viewport = this.GetImageViewPort();
        Point origin = this.ComputeCurrentLogicalOrigin();
        return OverscrollCalculator.ComputeSourceRegion(viewport, origin, this.ViewSize, this.ZoomFactor);
      }

      /// <summary>
      /// Returns the source point scaled by the current zoom level and offset by the logical image origin when overscroll is active.
      /// </summary>
      /// <param name="source">The source point in image coordinates.</param>
      /// <returns>The offset and scaled point in client coordinates.</returns>
      public override PointF GetOffsetPoint(PointF source)
      {
        if (!this.IsOverscrollActive)
        {
          return base.GetOffsetPoint(source);
        }

        Point origin = this.ComputeCurrentLogicalOrigin();
        PointF scaled = this.GetScaledPoint(source);
        return new PointF(scaled.X + origin.X, scaled.Y + origin.Y);
      }

      /// <summary>
      /// Returns the source rectangle scaled by the current zoom level and offset by the logical image origin when overscroll is active.
      /// </summary>
      /// <param name="source">The source rectangle in image coordinates.</param>
      /// <returns>The offset and scaled rectangle in client coordinates.</returns>
      public override Rectangle GetOffsetRectangle(Rectangle source)
      {
        if (!this.IsOverscrollActive)
        {
          return base.GetOffsetRectangle(source);
        }

        Point origin = this.ComputeCurrentLogicalOrigin();
        Rectangle scaled = this.GetScaledRectangle(source);
        return new Rectangle(new Point(scaled.Left + origin.X, scaled.Top + origin.Y), scaled.Size);
      }

      /// <summary>
      /// Returns the source rectangle scaled by the current zoom level and offset by the logical image origin when overscroll is active.
      /// </summary>
      /// <param name="source">The source rectangle in image coordinates.</param>
      /// <returns>The offset and scaled rectangle in client coordinates.</returns>
      public override RectangleF GetOffsetRectangle(RectangleF source)
      {
        if (!this.IsOverscrollActive)
        {
          return base.GetOffsetRectangle(source);
        }

        Point origin = this.ComputeCurrentLogicalOrigin();
        RectangleF scaled = this.GetScaledRectangle(source);
        return new RectangleF(new PointF(scaled.Left + origin.X, scaled.Top + origin.Y), scaled.Size);
      }

      /// <summary>
      /// Converts a client coordinate point to an image pixel coordinate, using <see cref="Math.Floor(double)" /> when overscroll is active.
      /// Preserves the upstream contract of returning <see cref="Point.Empty" /> when <paramref name="fitToBounds" /> is <c>true</c> and <paramref name="point" /> lies outside <see cref="GetImageViewPort" />.
      /// </summary>
      /// <param name="point">The point in client coordinates.</param>
      /// <param name="fitToBounds"><c>true</c> to require containment inside the visible viewport and clamp within image bounds; otherwise, <c>false</c>.</param>
      /// <returns>The translated image coordinate, or <see cref="Point.Empty" /> when unmatched.</returns>
      public override Point PointToImage(Point point, bool fitToBounds)
      {
        if (!this.IsOverscrollActive)
        {
          return base.PointToImage(point, fitToBounds);
        }

        Rectangle viewport = this.GetImageViewPort();
        if (!fitToBounds || viewport.Contains(point))
        {
          double zoomFactor = this.ZoomFactor;
          if (!RulerCalculator.IsFinite(zoomFactor) || zoomFactor <= 0.0)
          {
            return Point.Empty;
          }

          Point origin = this.ComputeCurrentLogicalOrigin();
          int x = OverscrollCalculator.ClampDoubleToInt(Math.Floor((point.X - (double)origin.X) / zoomFactor));
          int y = OverscrollCalculator.ClampDoubleToInt(Math.Floor((point.Y - (double)origin.Y) / zoomFactor));

          if (fitToBounds)
          {
            Size viewSize = this.ViewSize;
            if (x < 0)
            {
              x = 0;
            }
            else if (x > viewSize.Width)
            {
              x = viewSize.Width;
            }

            if (y < 0)
            {
              y = 0;
            }
            else if (y > viewSize.Height)
            {
              y = viewSize.Height;
            }
          }

          return new Point(x, y);
        }

        return Point.Empty;
      }

      /// <summary>
      /// Scrolls the control so the specified image point aligns with the given client display point.
      /// </summary>
      /// <param name="imageLocation">The point in image coordinates.</param>
      /// <param name="relativeDisplayPoint">The target point in client coordinates.</param>
      public override void ScrollTo(Point imageLocation, Point relativeDisplayPoint)
      {
        if (_suppressBaseScrollTo)
        {
          return;
        }

        if (this.IsOverscrollActive)
        {
          double zoomFactor = this.ZoomFactor;
          int originX = relativeDisplayPoint.X - OverscrollCalculator.ClampDoubleToInt(Math.Round(imageLocation.X * zoomFactor, MidpointRounding.AwayFromZero));
          int originY = relativeDisplayPoint.Y - OverscrollCalculator.ClampDoubleToInt(Math.Round(imageLocation.Y * zoomFactor, MidpointRounding.AwayFromZero));
          this.SetImageOriginCore(new Point(originX, originY));
          return;
        }

        base.ScrollTo(imageLocation, relativeDisplayPoint);
      }

      /// <summary>
      /// Zooms into the image using floating-point center anchoring when <paramref name="preservePosition" /> is <c>true</c>, or keeping the current logical origin when <c>false</c>.
      /// </summary>
      /// <param name="preservePosition"><c>true</c> to keep the viewport center anchored; <c>false</c> to retain the current logical origin without recentering.</param>
      public override void ZoomIn(bool preservePosition)
      {
        if (preservePosition)
        {
          if (this.ShouldCaptureZoomAnchor())
          {
            this.EnterZoomAnchorScope(this.GetInsideCenter());
            try
            {
              base.ZoomIn(true);
            }
            finally
            {
              this.ExitZoomAnchorScope();
            }

            return;
          }

          base.ZoomIn(true);
          return;
        }

        if (_allowOverscroll)
        {
          _suppressImplicitZoomAnchor++;
          try
          {
            base.ZoomIn(false);
          }
          finally
          {
            _suppressImplicitZoomAnchor--;
          }

          return;
        }

        base.ZoomIn(false);
      }

      /// <summary>
      /// Zooms out of the image using floating-point center anchoring when <paramref name="preservePosition" /> is <c>true</c>, or keeping the current logical origin when <c>false</c>.
      /// </summary>
      /// <param name="preservePosition"><c>true</c> to keep the viewport center anchored; <c>false</c> to retain the current logical origin without recentering.</param>
      public override void ZoomOut(bool preservePosition)
      {
        if (preservePosition)
        {
          if (this.ShouldCaptureZoomAnchor())
          {
            this.EnterZoomAnchorScope(this.GetInsideCenter());
            try
            {
              base.ZoomOut(true);
            }
            finally
            {
              this.ExitZoomAnchorScope();
            }

            return;
          }

          base.ZoomOut(true);
          return;
        }

        if (_allowOverscroll)
        {
          _suppressImplicitZoomAnchor++;
          try
          {
            base.ZoomOut(false);
          }
          finally
          {
            _suppressImplicitZoomAnchor--;
          }

          return;
        }

        base.ZoomOut(false);
      }

      /// <summary>
      /// Zooms the image to fit within the available viewport, reserving space for persistent overscroll scrollbars when overscroll is enabled in <see cref="ImageBoxSizeMode.Normal" /> mode.
      /// </summary>
      public override void ZoomToFit()
      {
        Size viewSize = this.ViewSize;
        if (_allowOverscroll && this.SizeMode == ImageBoxSizeMode.Normal && this.AutoScroll && !viewSize.IsEmpty)
        {
          Rectangle inside = this.GetInsideViewPort(true);
          bool hasVScroll = this.IsHandleCreated && this.VScroll;
          bool hasHScroll = this.IsHandleCreated && this.HScroll;
          int availW = hasVScroll ? inside.Width : inside.Width - SystemInformation.VerticalScrollBarWidth;
          int availH = hasHScroll ? inside.Height : inside.Height - SystemInformation.HorizontalScrollBarHeight;

          if (availW <= 0 || availH <= 0)
          {
            base.ZoomToFit();
            return;
          }

          double ratio = Math.Min((double)availW / viewSize.Width, (double)availH / viewSize.Height);
          double rawZoom = Math.Round(Math.Floor(ratio * 100.0));
          int targetZoom = OverscrollCalculator.ClampDoubleToInt(rawZoom);
          if (targetZoom < 1)
          {
            targetZoom = 1;
          }

          _suppressImplicitZoomAnchor++;
          try
          {
            this.Zoom = targetZoom;
          }
          finally
          {
            _suppressImplicitZoomAnchor--;
          }

          this.AdjustLayout();
          this.CenterToImage();
          return;
        }

        base.ZoomToFit();
      }

      /// <summary>
      /// Zooms the viewport to fit the specified region and centers its floating-point midpoint inside the viewport when overscroll is active.
      /// </summary>
      /// <param name="rectangle">The region in image coordinates to fit.</param>
      public override void ZoomToRegion(RectangleF rectangle)
      {
        if (this.IsOverscrollActive && rectangle.Width > 0F && rectangle.Height > 0F)
        {
          Rectangle inside = this.GetInsideViewPort(true);
          if (inside.Width <= 0 || inside.Height <= 0)
          {
            return;
          }

          double ratioX = inside.Width / (double)rectangle.Width;
          double ratioY = inside.Height / (double)rectangle.Height;
          double zoomFactor = Math.Min(ratioX, ratioY);
          int targetZoom = OverscrollCalculator.ClampDoubleToInt(zoomFactor * 100.0);
          if (targetZoom < 1)
          {
            targetZoom = 1;
          }

          double centerX = rectangle.X + (rectangle.Width / 2.0);
          double centerY = rectangle.Y + (rectangle.Height / 2.0);
          Point insideCenter = new Point(inside.Left + (inside.Width / 2), inside.Top + (inside.Height / 2));

          this.EnterExplicitZoomAnchorScope(insideCenter, centerX, centerY);
          try
          {
            this.Zoom = targetZoom;
          }
          finally
          {
            this.ExitZoomAnchorScope();
          }

          if (this.IsOverscrollActive)
          {
            Point finalCenter = this.GetInsideCenter();
            Point targetOrigin = OverscrollCalculator.ComputeAnchoredZoomOrigin(finalCenter, centerX, centerY, this.ZoomFactor);
            this.SetImageOriginCore(targetOrigin);
          }

          return;
        }

        base.ZoomToRegion(rectangle);
      }

      /// <summary>
      /// Adjusts the scrollable viewport, applying fixed-point symmetric overscroll layout convergence when enabled.
      /// </summary>
      protected override void AdjustViewPort()
      {
        this.ReconcileOverscrollLayout();
      }

      /// <summary>
      /// Draws the zoomed pixel grid aligned to the logical image origin when overscroll is active.
      /// </summary>
      /// <param name="g">The <see cref="Graphics" /> surface to draw onto.</param>
      protected override void DrawPixelGrid(Graphics g)
      {
        if (!this.IsOverscrollActive)
        {
          base.DrawPixelGrid(g);
          return;
        }

        double zoomFactor = this.ZoomFactor;
        if (zoomFactor > this.PixelGridThreshold)
        {
          Rectangle viewport = this.GetImageViewPort();
          if (viewport.IsEmpty || viewport.Width <= 0 || viewport.Height <= 0)
          {
            return;
          }

          Point origin = this.ComputeCurrentLogicalOrigin();
          double startCol = Math.Ceiling((viewport.Left - (double)origin.X) / zoomFactor);
          double startRow = Math.Ceiling((viewport.Top - (double)origin.Y) / zoomFactor);

          using (Pen pen = new Pen(this.PixelGridColor))
          {
            pen.DashStyle = DashStyle.Dot;

            for (double col = startCol; ; col += 1.0)
            {
              float x = (float)(origin.X + (col * zoomFactor));
              if (x >= viewport.Right)
              {
                break;
              }

              if (x > viewport.Left)
              {
                g.DrawLine(pen, x, viewport.Top, x, viewport.Bottom);
              }
            }

            for (double row = startRow; ; row += 1.0)
            {
              float y = (float)(origin.Y + (row * zoomFactor));
              if (y >= viewport.Bottom)
              {
                break;
              }

              if (y > viewport.Top)
              {
                g.DrawLine(pen, viewport.Left, y, viewport.Right, y);
              }
            }

            g.DrawRectangle(pen, viewport);
          }
        }
      }

      /// <summary>
      /// Raises the <see cref="Control.HandleCreated" /> event and reconciles overscroll state with the Win32 scrollbars.
      /// </summary>
      /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
      protected override void OnHandleCreated(EventArgs e)
      {
        base.OnHandleCreated(e);

        if (_allowOverscroll)
        {
          this.AdjustLayout();
        }
      }

      /// <summary>
      /// Raises the <see cref="VirtualScrollableControl.AutoScrollChanged" /> event and pauses or resumes overscroll layout accordingly.
      /// </summary>
      /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
      protected override void OnAutoScrollChanged(EventArgs e)
      {
        base.OnAutoScrollChanged(e);

        if (!this.AutoScroll && _isOverscrollConfigured)
        {
          _isOverscrollConfigured = false;
          _metricsX = default(OverscrollAxisMetrics);
          _metricsY = default(OverscrollAxisMetrics);
          _hasTrackedOrigin = false;
          this.ClearOverscrollScrollbars();
          this.Invalidate();
          this.NotifyOwnerOverscrollChanged();
        }
        else if (this.AutoScroll && _allowOverscroll && this.SizeMode == ImageBoxSizeMode.Normal && !this.ViewSize.IsEmpty)
        {
          Rectangle baseViewport = base.GetImageViewPort();
          Point scrollPos = this.AutoScrollPosition;
          _trackedOrigin = new Point(baseViewport.Left + scrollPos.X, baseViewport.Top + scrollPos.Y);
          _trackedZoomFactor = this.ZoomFactor;
          _hasTrackedOrigin = true;
          _pendingResetOrigin = false;
          this.RequestOverscrollLayout();
        }
      }

      /// <summary>
      /// Raises the <see cref="VirtualScrollableControl.AutoScrollPositionChanged" /> event and refreshes the tracked overscroll origin when idle.
      /// </summary>
      /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
      protected override void OnAutoScrollPositionChanged(EventArgs e)
      {
        base.OnAutoScrollPositionChanged(e);

        if (this.IsOverscrollActive && !_isAdjustingOverscroll)
        {
          this.RefreshTrackedOrigin();
          this.NotifyOwnerOverscrollChanged();
        }
      }

      /// <summary>
      /// Raises the <see cref="Cyotek.Windows.Forms.ImageBox.ImageChanged" /> event and requests an origin reset on the next layout pass.
      /// </summary>
      /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
      protected override void OnImageChanged(EventArgs e)
      {
        _pendingResetOrigin = true;
        base.OnImageChanged(e);
        _wasViewSizeEmpty = this.ViewSize.IsEmpty;
      }

      /// <summary>
      /// Raises the <see cref="Control.Resize" /> event and synchronizes the tracked overscroll origin after base scroll adjustments.
      /// </summary>
      /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
      protected override void OnResize(EventArgs e)
      {
        base.OnResize(e);

        if (this.IsOverscrollActive && !_isAdjustingOverscroll && this.AllowPainting)
        {
          this.RefreshTrackedOrigin();
          this.NotifyOwnerOverscrollChanged();
        }
      }

      /// <summary>
      /// Raises the <see cref="ScrollControl.Scroll" /> event, clamping scroll values to the active overscroll range and writing back any out-of-range Win32 thumb position.
      /// </summary>
      /// <param name="se">A <see cref="ScrollEventArgs" /> that contains the event data.</param>
      protected override void OnScroll(ScrollEventArgs se)
      {
        bool active = this.IsOverscrollActive;
        int originalValue = se != null ? se.NewValue : 0;
        int clampedValue = originalValue;

        if (active && se != null && se.Type != ScrollEventType.EndScroll)
        {
          OverscrollAxisMetrics metrics = se.ScrollOrientation == ScrollOrientation.HorizontalScroll ? _metricsX : _metricsY;
          clampedValue = metrics.ClampScrollValue(originalValue);
          se.NewValue = clampedValue;
        }

        base.OnScroll(se);

        if (active && se != null && this.IsHandleCreated && !_isClampingScrollThumb)
        {
          if (se.Type != ScrollEventType.EndScroll)
          {
            if (originalValue != clampedValue)
            {
              int currentBarValue = se.ScrollOrientation == ScrollOrientation.HorizontalScroll
                ? this.HorizontalScroll.Value
                : this.VerticalScroll.Value;
              if (currentBarValue != clampedValue)
              {
                this.ForceWriteScrollbarPosition(se.ScrollOrientation, clampedValue);
              }
            }
          }
          else
          {
            int clampedX = _metricsX.ClampScrollValue(this.HorizontalScroll.Value);
            if (this.HorizontalScroll.Value != clampedX)
            {
              this.ForceWriteScrollbarPosition(ScrollOrientation.HorizontalScroll, clampedX);
            }

            int clampedY = _metricsY.ClampScrollValue(this.VerticalScroll.Value);
            if (this.VerticalScroll.Value != clampedY)
            {
              this.ForceWriteScrollbarPosition(ScrollOrientation.VerticalScroll, clampedY);
            }
          }
        }

        if (active && !_isAdjustingOverscroll)
        {
          this.RefreshTrackedOrigin();
          this.NotifyOwnerOverscrollChanged();
        }
      }

      /// <summary>
      /// Raises the <see cref="Cyotek.Windows.Forms.ImageBox.SizeModeChanged" /> event, pausing overscroll outside <see cref="ImageBoxSizeMode.Normal" /> and requesting origin reset when returning to it.
      /// </summary>
      /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
      protected override void OnSizeModeChanged(EventArgs e)
      {
        ImageBoxSizeMode previous = _lastSizeMode;
        _lastSizeMode = this.SizeMode;

        if (this.SizeMode == ImageBoxSizeMode.Normal)
        {
          if (previous != ImageBoxSizeMode.Normal)
          {
            _pendingResetOrigin = true;
          }
        }
        else if (_isOverscrollConfigured)
        {
          _isOverscrollConfigured = false;
          _metricsX = default(OverscrollAxisMetrics);
          _metricsY = default(OverscrollAxisMetrics);
          _hasTrackedOrigin = false;
          if (this.ViewSize.IsEmpty)
          {
            this.ClearOverscrollScrollbars();
          }
        }
        else
        {
          _hasTrackedOrigin = false;
        }

        base.OnSizeModeChanged(e);
        _wasViewSizeEmpty = this.ViewSize.IsEmpty;
      }

      /// <summary>
      /// Raises the <see cref="Cyotek.Windows.Forms.ImageBox.VirtualModeChanged" /> event and requests an origin reset on the next layout pass.
      /// </summary>
      /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
      protected override void OnVirtualModeChanged(EventArgs e)
      {
        _pendingResetOrigin = true;
        base.OnVirtualModeChanged(e);
        _wasViewSizeEmpty = this.ViewSize.IsEmpty;
      }

      /// <summary>
      /// Raises the <see cref="Cyotek.Windows.Forms.ImageBox.VirtualSizeChanged" /> event, preserving the tracked origin unless the previous view size was empty.
      /// </summary>
      /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
      protected override void OnVirtualSizeChanged(EventArgs e)
      {
        if (_wasViewSizeEmpty)
        {
          _pendingResetOrigin = true;
        }

        base.OnVirtualSizeChanged(e);
        _wasViewSizeEmpty = this.ViewSize.IsEmpty;
      }

      /// <summary>
      /// Processes keyboard zoom shortcuts using floating-point viewport-center anchoring when overscroll is enabled.
      /// </summary>
      /// <param name="e">A <see cref="KeyEventArgs" /> that contains the event data.</param>
      protected override void ProcessImageShortcuts(KeyEventArgs e)
      {
        if (this.AllowZoom
          && (e.KeyCode == Keys.Home || e.KeyCode == Keys.PageDown || e.KeyCode == Keys.Oemplus || e.KeyCode == Keys.PageUp || e.KeyCode == Keys.OemMinus)
          && this.ShouldCaptureZoomAnchor())
        {
          this.EnterZoomAnchorScope(this.GetInsideCenter());
          try
          {
            base.ProcessImageShortcuts(e);
          }
          finally
          {
            this.ExitZoomAnchorScope();
          }

          return;
        }

        base.ProcessImageShortcuts(e);
      }

      /// <summary>
      /// Processes mouse-initiated zooming using floating-point anchoring at <paramref name="cursorPosition" /> when overscroll is enabled.
      /// </summary>
      /// <param name="isZoomIn"><c>true</c> to zoom in; <c>false</c> to zoom out.</param>
      /// <param name="cursorPosition">The cursor position in client coordinates.</param>
      protected override void ProcessMouseZoom(bool isZoomIn, Point cursorPosition)
      {
        if (this.ShouldCaptureZoomAnchor())
        {
          this.EnterZoomAnchorScope(cursorPosition);
          try
          {
            base.ProcessMouseZoom(isZoomIn, cursorPosition);
          }
          finally
          {
            this.ExitZoomAnchorScope();
          }

          return;
        }

        base.ProcessMouseZoom(isZoomIn, cursorPosition);
      }

      /// <summary>
      /// Updates the active selection rectangle from the logical image origin and clips using true rectangle intersection when <see cref="Cyotek.Windows.Forms.ImageBox.LimitSelectionToImage" /> is <c>true</c>.
      /// </summary>
      /// <param name="e">A <see cref="MouseEventArgs" /> that contains the event data.</param>
      protected override void ProcessSelection(MouseEventArgs e)
      {
        if (!this.IsOverscrollActive)
        {
          base.ProcessSelection(e);
          return;
        }

        if (!this.IsSelecting)
        {
          return;
        }

        RectangleF selection;
        if (this.UsePixelAlignedSelection)
        {
          Point startPixel = this.PointToImage(_selectionStartClient);
          Point cursorPixel = this.PointToImage(e.Location);
          int x = Math.Min(startPixel.X, cursorPixel.X);
          int y = Math.Min(startPixel.Y, cursorPixel.Y);
          int right = Math.Max(startPixel.X, cursorPixel.X);
          int bottom = Math.Max(startPixel.Y, cursorPixel.Y);
          int width = right - x + 1;
          int height = bottom - y + 1;
          selection = (width <= 0 || height <= 0) ? RectangleF.Empty : new RectangleF(x, y, width, height);
        }
        else
        {
          int left = Math.Min(_selectionStartClient.X, e.X);
          int top = Math.Min(_selectionStartClient.Y, e.Y);
          int width = Math.Abs(e.X - _selectionStartClient.X);
          int height = Math.Abs(e.Y - _selectionStartClient.Y);
          double zoomFactor = this.ZoomFactor;

          if (width == 0 || height == 0 || !RulerCalculator.IsFinite(zoomFactor) || zoomFactor <= 0.0)
          {
            selection = RectangleF.Empty;
          }
          else
          {
            Point origin = this.ComputeCurrentLogicalOrigin();
            selection = new RectangleF(
              (float)((left - (double)origin.X) / zoomFactor),
              (float)((top - (double)origin.Y) / zoomFactor),
              (float)(width / zoomFactor),
              (float)(height / zoomFactor));
          }
        }

        if (this.LimitSelectionToImage)
        {
          Size viewSize = this.ViewSize;
          selection = RectangleF.Intersect(selection, new RectangleF(0F, 0F, viewSize.Width, viewSize.Height));
          if (selection.Width <= 0F || selection.Height <= 0F)
          {
            selection = RectangleF.Empty;
          }
        }

        this.SelectionRegion = selection;
      }

      /// <summary>
      /// Sets the specified scrollbar tracking position, clamping to the active overscroll range to avoid the upstream 1-pixel overshoot.
      /// </summary>
      /// <param name="scrollbar">The scrollbar orientation to update.</param>
      /// <param name="value">The requested scroll position.</param>
      protected override void ScrollTo(ScrollOrientation scrollbar, int value)
      {
        if (this.IsOverscrollActive)
        {
          OverscrollAxisMetrics metrics = scrollbar == ScrollOrientation.HorizontalScroll ? _metricsX : _metricsY;
          value = metrics.ClampScrollValue(value);
        }

        base.ScrollTo(scrollbar, value);
      }

      /// <summary>
      /// Starts a selection drag operation and records its client-space origin for overscroll selection calculations.
      /// </summary>
      /// <param name="e">A <see cref="MouseEventArgs" /> that contains the event data.</param>
      protected override void StartDrag(MouseEventArgs e)
      {
        base.StartDrag(e);

        if (this.IsSelecting)
        {
          _selectionStartClient = e.Location;
        }
      }

      private void RequestOverscrollLayout()
      {
        if (this.AllowPainting)
        {
          this.AdjustLayout();
        }
        else
        {
          _pendingLayoutOnEndUpdate = true;
        }
      }

      private bool ShouldCaptureZoomAnchor()
      {
        return _allowOverscroll && this.AutoScroll && !this.ViewSize.IsEmpty;
      }

      private Point GetInsideCenter()
      {
        Rectangle inside = this.GetInsideViewPort(true);
        return new Point(inside.Left + (inside.Width / 2), inside.Top + (inside.Height / 2));
      }

      private void EnterZoomAnchorScope(Point anchorScreen)
      {
        _zoomAnchorDepth++;
        if (_zoomAnchorDepth > 1)
        {
          return;
        }

        Point origin;
        double scaleX;
        double scaleY;

        if (this.IsOverscrollActive)
        {
          origin = this.ComputeCurrentLogicalOrigin();
          scaleX = this.ZoomFactor;
          scaleY = this.ZoomFactor;
        }
        else if (this.SizeMode == ImageBoxSizeMode.Fit)
        {
          origin = base.GetImageViewPort().Location;
          scaleX = this.ZoomFactor;
          scaleY = this.ZoomFactor;
        }
        else if (this.SizeMode == ImageBoxSizeMode.Stretch)
        {
          Rectangle viewport = base.GetImageViewPort();
          Size viewSize = this.ViewSize;
          if (viewport.Width <= 0 || viewport.Height <= 0 || viewSize.Width <= 0 || viewSize.Height <= 0)
          {
            return;
          }

          origin = viewport.Location;
          scaleX = viewport.Width / (double)viewSize.Width;
          scaleY = viewport.Height / (double)viewSize.Height;
        }
        else
        {
          Rectangle viewport = base.GetImageViewPort();
          Point scrollPos = this.AutoScrollPosition;
          origin = new Point(viewport.Left + scrollPos.X, viewport.Top + scrollPos.Y);
          scaleX = this.ZoomFactor;
          scaleY = this.ZoomFactor;
        }

        if (!RulerCalculator.IsFinite(scaleX) || scaleX <= 0.0 || !RulerCalculator.IsFinite(scaleY) || scaleY <= 0.0)
        {
          return;
        }

        double imageX;
        double imageY;
        OverscrollCalculator.ComputeAnchorImagePoint(anchorScreen, origin, scaleX, scaleY, out imageX, out imageY);
        _zoomAnchorScreen = anchorScreen;
        _zoomAnchorImageX = imageX;
        _zoomAnchorImageY = imageY;
        _hasExplicitZoomAnchor = true;
        _suppressBaseScrollTo = true;
      }

      private void EnterExplicitZoomAnchorScope(Point anchorScreen, double anchorImageX, double anchorImageY)
      {
        _zoomAnchorDepth++;
        if (_zoomAnchorDepth > 1)
        {
          return;
        }

        _zoomAnchorScreen = anchorScreen;
        _zoomAnchorImageX = anchorImageX;
        _zoomAnchorImageY = anchorImageY;
        _hasExplicitZoomAnchor = true;
        _suppressBaseScrollTo = true;
      }

      private void ExitZoomAnchorScope()
      {
        if (_zoomAnchorDepth <= 0)
        {
          return;
        }

        _zoomAnchorDepth--;
        if (_zoomAnchorDepth == 0)
        {
          _hasExplicitZoomAnchor = false;
          _suppressBaseScrollTo = false;
        }
      }

      private void ReconcileOverscrollLayout()
      {
        Size viewSize = this.ViewSize;
        if (!_allowOverscroll || this.SizeMode != ImageBoxSizeMode.Normal || !this.AutoScroll || viewSize.IsEmpty)
        {
          if (_isOverscrollConfigured)
          {
            _isOverscrollConfigured = false;
            _metricsX = default(OverscrollAxisMetrics);
            _metricsY = default(OverscrollAxisMetrics);
            if (viewSize.IsEmpty || !this.AutoScroll)
            {
              this.ClearOverscrollScrollbars();
            }
          }

          base.AdjustViewPort();
          _trackedZoomFactor = this.ZoomFactor;
          if (viewSize.IsEmpty)
          {
            _hasTrackedOrigin = false;
          }

          _wasViewSizeEmpty = viewSize.IsEmpty;
          return;
        }

        if (_isAdjustingOverscroll)
        {
          return;
        }

        Rectangle initialInside = this.GetInsideViewPort(true);
        if (initialInside.Width <= 0 || initialInside.Height <= 0)
        {
          if (_isOverscrollConfigured)
          {
            _isAdjustingOverscroll = true;
            try
            {
              this.ClearOverscrollScrollbars();
              _isOverscrollConfigured = false;
              _metricsX = default(OverscrollAxisMetrics);
              _metricsY = default(OverscrollAxisMetrics);
            }
            finally
            {
              _isAdjustingOverscroll = false;
              this.NotifyOwnerOverscrollChanged();
            }
          }

          return;
        }

        double currentZoomFactor = this.ZoomFactor;
        Point targetOrigin;
        bool isResetOrigin = false;

        if (_hasExplicitZoomAnchor)
        {
          targetOrigin = OverscrollCalculator.ComputeAnchoredZoomOrigin(
            _zoomAnchorScreen,
            _zoomAnchorImageX,
            _zoomAnchorImageY,
            currentZoomFactor);
        }
        else if (_pendingResetOrigin || !_hasTrackedOrigin)
        {
          isResetOrigin = true;
          targetOrigin = initialInside.Location;
        }
        else if (_trackedZoomFactor != currentZoomFactor && _suppressImplicitZoomAnchor == 0)
        {
          Point insideCenter = new Point(initialInside.Left + (initialInside.Width / 2), initialInside.Top + (initialInside.Height / 2));
          targetOrigin = OverscrollCalculator.ComputeAnchoredZoomOrigin(
            insideCenter,
            _trackedOrigin,
            _trackedZoomFactor,
            currentZoomFactor);
        }
        else
        {
          targetOrigin = _trackedOrigin;
        }

        _isAdjustingOverscroll = true;
        try
        {
          OverscrollAxisMetrics metricsX = default(OverscrollAxisMetrics);
          OverscrollAxisMetrics metricsY = default(OverscrollAxisMetrics);
          Rectangle convergedInside = initialInside;
          int scaledWidth = this.ScaledImageWidth;
          int scaledHeight = this.ScaledImageHeight;
          Padding padding = this.Padding;

          bool converged = false;
          for (int iteration = 0; iteration < 3; iteration++)
          {
            Rectangle inside = this.GetInsideViewPort(true);
            metricsX = OverscrollCalculator.ComputeAxis(inside.Left, inside.Width, padding.Horizontal, scaledWidth, _minimumVisible);
            metricsY = OverscrollCalculator.ComputeAxis(inside.Top, inside.Height, padding.Vertical, scaledHeight, _minimumVisible);

            if (!metricsX.IsValid
              || !metricsY.IsValid
              || !this.CanFitRequiredScrollbars(inside, metricsX.MaxScroll > 0, metricsY.MaxScroll > 0))
            {
              this.ClearOverscrollScrollbars();
              _isOverscrollConfigured = false;
              _metricsX = default(OverscrollAxisMetrics);
              _metricsY = default(OverscrollAxisMetrics);
              return;
            }

            Size targetMinSize = new Size(metricsX.MinScrollSize, metricsY.MinScrollSize);
            if (this.AutoScrollMinSize != targetMinSize)
            {
              this.AutoScrollMinSize = targetMinSize;
            }

            convergedInside = this.GetInsideViewPort(true);
            if (convergedInside == inside)
            {
              converged = true;
              break;
            }
          }

          if (!converged || !metricsX.IsValid || !metricsY.IsValid || convergedInside.Width <= 0 || convergedInside.Height <= 0)
          {
            this.ClearOverscrollScrollbars();
            _isOverscrollConfigured = false;
            _metricsX = default(OverscrollAxisMetrics);
            _metricsY = default(OverscrollAxisMetrics);
            return;
          }

          if (convergedInside.Left != metricsX.InsideStart || convergedInside.Width != metricsX.InsideLength)
          {
            metricsX = OverscrollCalculator.ComputeAxis(convergedInside.Left, convergedInside.Width, padding.Horizontal, scaledWidth, _minimumVisible);
          }

          if (convergedInside.Top != metricsY.InsideStart || convergedInside.Height != metricsY.InsideLength)
          {
            metricsY = OverscrollCalculator.ComputeAxis(convergedInside.Top, convergedInside.Height, padding.Vertical, scaledHeight, _minimumVisible);
          }

          if (!metricsX.IsValid || !metricsY.IsValid)
          {
            this.ClearOverscrollScrollbars();
            _isOverscrollConfigured = false;
            _metricsX = default(OverscrollAxisMetrics);
            _metricsY = default(OverscrollAxisMetrics);
            return;
          }

          _metricsX = metricsX;
          _metricsY = metricsY;
          _isOverscrollConfigured = true;
          _pendingResetOrigin = false;
          _wasViewSizeEmpty = false;

          if (isResetOrigin)
          {
            targetOrigin = this.AutoCenter
              ? new Point(_metricsX.CenteredOrigin, _metricsY.CenteredOrigin)
              : new Point(convergedInside.Left, convergedInside.Top);
          }

          this.ApplyOriginToScrollPosition(targetOrigin);
        }
        finally
        {
          _isAdjustingOverscroll = false;
          this.NotifyOwnerOverscrollChanged();
          this.Invalidate();
        }
      }

      private void SetImageOriginCore(Point targetOrigin)
      {
        if (!this.IsOverscrollActive)
        {
          return;
        }

        bool previousAdjusting = _isAdjustingOverscroll;
        _isAdjustingOverscroll = true;
        try
        {
          this.ApplyOriginToScrollPosition(targetOrigin);
        }
        finally
        {
          _isAdjustingOverscroll = previousAdjusting;
        }

        if (!previousAdjusting)
        {
          this.NotifyOwnerOverscrollChanged();
          this.Invalidate();
        }
      }

      private void ApplyOriginToScrollPosition(Point targetOrigin)
      {
        int scrollX = _metricsX.OriginToScrollValue(targetOrigin.X);
        int scrollY = _metricsY.OriginToScrollValue(targetOrigin.Y);
        Point previousPosition = this.AutoScrollPosition;

        _trackedOrigin = new Point(_metricsX.ScrollValueToOrigin(scrollX), _metricsY.ScrollValueToOrigin(scrollY));
        _trackedZoomFactor = this.ZoomFactor;
        _hasTrackedOrigin = true;

        this.AutoScrollPosition = new Point(scrollX, scrollY);

        if (this.IsHandleCreated && this.AutoScrollPosition == previousPosition && !_isClampingScrollThumb)
        {
          this.ForceWriteScrollbarPosition(ScrollOrientation.HorizontalScroll, scrollX);
          this.ForceWriteScrollbarPosition(ScrollOrientation.VerticalScroll, scrollY);
        }

        this.RefreshTrackedOrigin();
      }

      private void ForceWriteScrollbarPosition(ScrollOrientation scrollbar, int value)
      {
        bool previousClamping = _isClampingScrollThumb;
        _isClampingScrollThumb = true;
        try
        {
          base.ScrollTo(scrollbar, value);
        }
        finally
        {
          _isClampingScrollThumb = previousClamping;
        }
      }

      private Point ComputeCurrentLogicalOrigin()
      {
        Point scrollPos = this.AutoScrollPosition;
        return new Point(
          _metricsX.AutoScrollPositionToOrigin(scrollPos.X),
          _metricsY.AutoScrollPositionToOrigin(scrollPos.Y));
      }

      private void RefreshTrackedOrigin()
      {
        _trackedOrigin = this.ComputeCurrentLogicalOrigin();
        _trackedZoomFactor = this.ZoomFactor;
        _hasTrackedOrigin = true;
      }

      private bool CanFitRequiredScrollbars(Rectangle inside, bool needHScroll, bool needVScroll)
      {
        if (!needHScroll && !needVScroll)
        {
          return true;
        }

        Size clientSize = this.ClientSize;
        int scrollBarWidth = SystemInformation.VerticalScrollBarWidth;
        int scrollBarHeight = SystemInformation.HorizontalScrollBarHeight;
        bool hasVScroll = this.IsHandleCreated && this.VScroll;
        bool hasHScroll = this.IsHandleCreated && this.HScroll;
        bool vDeducted = hasVScroll && (this.Width - clientSize.Width >= scrollBarWidth);
        bool hDeducted = hasHScroll && (this.Height - clientSize.Height >= scrollBarHeight);

        int projectedWidth = (needVScroll && !vDeducted) ? (inside.Width - scrollBarWidth) : inside.Width;
        int projectedHeight = (needHScroll && !hDeducted) ? (inside.Height - scrollBarHeight) : inside.Height;
        return projectedWidth > 0 && projectedHeight > 0;
      }

      private void ClearOverscrollScrollbars()
      {
        if (this.AutoScrollMinSize != Size.Empty)
        {
          this.AutoScrollMinSize = Size.Empty;
        }

        if (this.ScrollSize != Size.Empty)
        {
          this.ScrollSize = Size.Empty;
        }

        if (this.PageSize != Size.Empty)
        {
          this.PageSize = Size.Empty;
        }
      }

      private void NotifyOwnerOverscrollChanged()
      {
        if (_owner != null)
        {
          _owner.NotifyInnerOverscrollChanged();
        }
      }

      /// <summary>
      /// Processes Windows messages and blocks horizontal wheel scrolling when the pointer lies over a visible ruler or corner region.
      /// </summary>
      /// <param name="msg">The Windows <see cref="Message" /> to process.</param>
      protected override void WndProc(ref Message msg)
      {
        if (msg.Msg == NativeMethods.WM_MOUSEHWHEEL && this.IsHandleCreated && _owner.IsHandleCreated)
        {
          long lParam = msg.LParam.ToInt64();
          int screenX = (short)(lParam & 0xFFFFL);
          int screenY = (short)((lParam >> 16) & 0xFFFFL);
          Point hostPoint = _owner.PointToClient(new Point(screenX, screenY));
          if (_owner.HitTestRuler(hostPoint) != RulerRegion.None)
          {
            msg.Result = IntPtr.Zero;
            return;
          }
        }

        base.WndProc(ref msg);
      }
    }
  }
}
