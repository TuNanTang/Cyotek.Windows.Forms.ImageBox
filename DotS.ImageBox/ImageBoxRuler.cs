using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace DotS
{
  /// <summary>
  /// Independent double-buffered horizontal or vertical ruler control hosted by <see cref="ImageBox" />.
  /// </summary>
  public class ImageBoxRuler : Control
  {
    private readonly Orientation _orientation;

    private readonly EscapeKeyMessageFilter _escapeFilter;

    private ImageBox _owner;

    private RulerUnit _unit;

    private Color _tickColor;

    private Color _borderColor;

    private Color _cursorColor;

    private int _activeTrackStart;

    private int _activeTrackLength;

    private double _originInRuler;

    private double _screenPixelsPerUnit;

    private bool _isMappingValid;

    private int? _cursorPosition;

    private bool _isPressing;

    private bool _isDragging;

    private bool _isEscapeFilterRegistered;

    private Point _pressPoint;

    private Point _lastDragLocation;

    private SolidBrush _backBrush;

    private SolidBrush _foreBrush;

    private Pen _tickPen;

    private Pen _borderPen;

    private Pen _cursorPen;

    private StringFormat _labelFormat;

    /// <summary>
    /// Initializes a new instance of the <see cref="ImageBoxRuler" /> class with the specified orientation.
    /// </summary>
    /// <param name="orientation">The orientation of the ruler.</param>
    /// <exception cref="InvalidEnumArgumentException"><paramref name="orientation" /> is not a defined <see cref="System.Windows.Forms.Orientation" /> value.</exception>
    public ImageBoxRuler(Orientation orientation)
    {
      if (!Enum.IsDefined(typeof(Orientation), orientation))
      {
        throw new InvalidEnumArgumentException("orientation", (int)orientation, typeof(Orientation));
      }

      _orientation = orientation;
      _escapeFilter = new EscapeKeyMessageFilter(this);
      _unit = RulerUnit.Pixel;
      _tickColor = SystemColors.ControlDarkDark;
      _borderColor = SystemColors.ControlDark;
      _cursorColor = SystemColors.Highlight;

      base.BackColor = SystemColors.Control;
      base.ForeColor = SystemColors.ControlText;
      base.TabStop = false;

      this.SetStyle(
        ControlStyles.OptimizedDoubleBuffer |
        ControlStyles.AllPaintingInWmPaint |
        ControlStyles.UserPaint |
        ControlStyles.ResizeRedraw,
        true);
      this.SetStyle(ControlStyles.Selectable, false);
    }

    /// <summary>
    /// Gets the orientation of this ruler.
    /// </summary>
    /// <value>One of the <see cref="System.Windows.Forms.Orientation" /> values.</value>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Orientation Orientation
    {
      get { return _orientation; }
    }

    /// <summary>
    /// Gets the measurement unit currently displayed by this ruler.
    /// </summary>
    /// <value>One of the <see cref="RulerUnit" /> values.</value>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public RulerUnit Unit
    {
      get { return _unit; }
      internal set
      {
        if (_unit != value)
        {
          _unit = value;
          this.Invalidate();
        }
      }
    }

    /// <summary>
    /// Gets or sets the color used to draw tick marks.
    /// </summary>
    /// <value>The tick mark <see cref="Color" />.</value>
    [Category("Appearance")]
    [DefaultValue(typeof(Color), "ControlDarkDark")]
    public Color TickColor
    {
      get { return _tickColor; }
      set
      {
        if (_tickColor != value)
        {
          _tickColor = value;
          DisposeObject(ref _tickPen);
          this.Invalidate();
        }
      }
    }

    /// <summary>
    /// Gets or sets the color used to draw the separator edge facing the image area.
    /// </summary>
    /// <value>The border <see cref="Color" />.</value>
    [Category("Appearance")]
    [DefaultValue(typeof(Color), "ControlDark")]
    public Color BorderColor
    {
      get { return _borderColor; }
      set
      {
        if (_borderColor != value)
        {
          _borderColor = value;
          DisposeObject(ref _borderPen);
          this.Invalidate();
        }
      }
    }

    /// <summary>
    /// Gets or sets the color used to draw the mouse tracking indicator line.
    /// </summary>
    /// <value>The cursor indicator <see cref="Color" />.</value>
    [Category("Appearance")]
    [DefaultValue(typeof(Color), "Highlight")]
    public Color CursorColor
    {
      get { return _cursorColor; }
      set
      {
        if (_cursorColor != value)
        {
          _cursorColor = value;
          DisposeObject(ref _cursorPen);
          if (_cursorPosition.HasValue)
          {
            this.InvalidateCursorStrip(_cursorPosition.Value);
          }
        }
      }
    }

    /// <summary>
    /// Gets the starting pixel offset of the active image client track within this ruler.
    /// </summary>
    /// <value>The starting pixel offset along the ruler axis.</value>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int ActiveTrackStart
    {
      get { return _activeTrackStart; }
    }

    /// <summary>
    /// Gets the length in pixels of the active image client track within this ruler.
    /// </summary>
    /// <value>The active track length along the ruler axis.</value>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int ActiveTrackLength
    {
      get { return _activeTrackLength; }
    }

    /// <summary>
    /// Gets the coordinate of unit origin <c>0</c> in this ruler's client pixels.
    /// </summary>
    /// <value>The origin position along the ruler axis.</value>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double OriginInRuler
    {
      get { return _originInRuler; }
    }

    /// <summary>
    /// Gets the number of screen pixels per display unit along this ruler.
    /// </summary>
    /// <value>The scale factor in pixels per unit, or <c>0</c> when the mapping is invalid.</value>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double ScreenPixelsPerUnit
    {
      get { return _isMappingValid ? _screenPixelsPerUnit : 0.0; }
    }

    /// <summary>
    /// Gets or sets the owning <see cref="ImageBox" /> host control.
    /// </summary>
    internal ImageBox Owner
    {
      get { return _owner; }
      set { _owner = value; }
    }

    internal int? CursorPosition
    {
      get { return _cursorPosition; }
    }

    internal bool IsDragging
    {
      get { return _isDragging; }
    }

    internal bool IsEscapeFilterRegistered
    {
      get { return _isEscapeFilterRegistered; }
    }

    internal bool IsMappingValid
    {
      get { return _isMappingValid; }
    }

    internal void UpdateMapping(
      int activeTrackStart,
      int activeTrackLength,
      double originInRuler,
      double screenPixelsPerUnit,
      bool isMappingValid,
      RulerUnit unit)
    {
      bool changed;

      if (activeTrackLength < 0)
      {
        activeTrackLength = 0;
      }

      changed = _activeTrackStart != activeTrackStart
        || _activeTrackLength != activeTrackLength
        || _isMappingValid != isMappingValid
        || _unit != unit
        || !DoubleEquals(_originInRuler, originInRuler)
        || !DoubleEquals(_screenPixelsPerUnit, screenPixelsPerUnit);

      if (changed)
      {
        _activeTrackStart = activeTrackStart;
        _activeTrackLength = activeTrackLength;
        _originInRuler = originInRuler;
        _screenPixelsPerUnit = screenPixelsPerUnit;
        _isMappingValid = isMappingValid;
        _unit = unit;
        this.Invalidate();
      }
    }

    internal void SetCursorPosition(int? position)
    {
      if (_cursorPosition == position)
      {
        return;
      }

      int? previous = _cursorPosition;
      _cursorPosition = position;

      if (previous.HasValue)
      {
        this.InvalidateCursorStrip(previous.Value);
      }

      if (position.HasValue)
      {
        this.InvalidateCursorStrip(position.Value);
      }
    }

    internal void CancelDrag()
    {
      if (!_isDragging)
      {
        _isPressing = false;
        this.UnregisterEscapeFilter();
        return;
      }

      Point cancelLocation = _lastDragLocation;

      this.UnregisterEscapeFilter();
      _isDragging = false;
      _isPressing = false;

      if (this.IsHandleCreated && this.Capture)
      {
        this.Capture = false;
      }

      if (_owner != null)
      {
        _owner.HandleRulerDragCompleted(this, cancelLocation, true);
      }
    }

    /// <summary>
    /// Releases the unmanaged resources used by the <see cref="ImageBoxRuler" /> and optionally releases the managed resources.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release both managed and unmanaged resources; <c>false</c> to release only unmanaged resources.</param>
    protected override void Dispose(bool disposing)
    {
      if (disposing)
      {
        this.CancelDrag();
        this.DisposeGdiResources();
      }

      base.Dispose(disposing);
    }

    /// <summary>
    /// Raises the <see cref="Control.BackColorChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected override void OnBackColorChanged(EventArgs e)
    {
      DisposeObject(ref _backBrush);
      base.OnBackColorChanged(e);
    }

    /// <summary>
    /// Raises the <see cref="Control.ForeColorChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected override void OnForeColorChanged(EventArgs e)
    {
      DisposeObject(ref _foreBrush);
      base.OnForeColorChanged(e);
    }

    /// <summary>
    /// Raises the <see cref="Control.MouseDown" /> event.
    /// </summary>
    /// <param name="e">A <see cref="MouseEventArgs" /> that contains the event data.</param>
    protected override void OnMouseDown(MouseEventArgs e)
    {
      if (e.Button == MouseButtons.Left)
      {
        _pressPoint = e.Location;
        _lastDragLocation = e.Location;
        _isPressing = true;
      }

      base.OnMouseDown(e);
    }

    /// <summary>
    /// Raises the <see cref="Control.MouseMove" /> event.
    /// </summary>
    /// <param name="e">A <see cref="MouseEventArgs" /> that contains the event data.</param>
    protected override void OnMouseMove(MouseEventArgs e)
    {
      if (_isDragging)
      {
        _lastDragLocation = e.Location;
        if (_owner != null)
        {
          _owner.HandleRulerDragging(this, e.Location);
        }
      }
      else if (_isPressing)
      {
        Size dragSize = SystemInformation.DragSize;
        int dx = Math.Abs(e.X - _pressPoint.X);
        int dy = Math.Abs(e.Y - _pressPoint.Y);

        if (dx >= dragSize.Width / 2 || dy >= dragSize.Height / 2)
        {
          _lastDragLocation = e.Location;
          bool handled = _owner != null && _owner.HandleRulerDragStarting(this, e.Location);
          if (handled && !this.IsDisposed && _isPressing && this.Capture)
          {
            _isDragging = true;
            this.RegisterEscapeFilter();
          }
          else
          {
            _isPressing = false;
          }
        }
        else if (_owner != null)
        {
          _owner.HandleRulerHover(this, e.Location);
        }
      }
      else if (_owner != null)
      {
        _owner.HandleRulerHover(this, e.Location);
      }

      base.OnMouseMove(e);
    }

    /// <summary>
    /// Raises the <see cref="Control.MouseUp" /> event.
    /// </summary>
    /// <param name="e">A <see cref="MouseEventArgs" /> that contains the event data.</param>
    protected override void OnMouseUp(MouseEventArgs e)
    {
      if (_isDragging && e.Button == MouseButtons.Left)
      {
        this.UnregisterEscapeFilter();
        _isDragging = false;
        _isPressing = false;
        if (_owner != null)
        {
          _owner.HandleRulerDragCompleted(this, e.Location, false);
        }
      }
      else if (e.Button == MouseButtons.Left)
      {
        _isPressing = false;
      }

      base.OnMouseUp(e);
    }

    /// <summary>
    /// Raises the <see cref="Control.MouseLeave" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected override void OnMouseLeave(EventArgs e)
    {
      if (!_isDragging && _owner != null)
      {
        _owner.HandleRulerMouseLeave(this);
      }

      base.OnMouseLeave(e);
    }

    /// <summary>
    /// Raises the <see cref="Control.MouseCaptureChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
      if (_isDragging)
      {
        this.CancelDrag();
      }
      else
      {
        _isPressing = false;
      }

      base.OnMouseCaptureChanged(e);
    }

    /// <summary>
    /// Raises the <see cref="Control.Paint" /> event and renders the ruler background, separator border, ticks, and cursor indicator.
    /// </summary>
    /// <param name="e">A <see cref="PaintEventArgs" /> that contains the event data.</param>
    protected override void OnPaint(PaintEventArgs e)
    {
      Size clientSize = this.ClientSize;
      if (clientSize.Width <= 0 || clientSize.Height <= 0)
      {
        return;
      }

      Graphics g = e.Graphics;
      bool isHorizontal = _orientation == Orientation.Horizontal;

      g.FillRectangle(this.GetBackBrush(), new Rectangle(Point.Empty, clientSize));

      Pen borderPen = this.GetBorderPen();
      Rectangle innerBounds;
      Rectangle trackBounds;

      if (isHorizontal)
      {
        int edgeY = clientSize.Height - 1;
        g.DrawLine(borderPen, 0, edgeY, clientSize.Width - 1, edgeY);
        innerBounds = new Rectangle(0, 0, clientSize.Width, Math.Max(0, edgeY));
        trackBounds = Rectangle.Intersect(innerBounds, new Rectangle(_activeTrackStart, 0, _activeTrackLength, innerBounds.Height));
      }
      else
      {
        int edgeX = clientSize.Width - 1;
        g.DrawLine(borderPen, edgeX, 0, edgeX, clientSize.Height - 1);
        innerBounds = new Rectangle(0, 0, Math.Max(0, edgeX), clientSize.Height);
        trackBounds = Rectangle.Intersect(innerBounds, new Rectangle(0, _activeTrackStart, innerBounds.Width, _activeTrackLength));
      }

      if (trackBounds.Width > 0 && trackBounds.Height > 0)
      {
        TextRenderingHint previousHint = g.TextRenderingHint;
        GraphicsState state = g.Save();
        try
        {
          g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
          g.SetClip(trackBounds, CombineMode.Intersect);

          this.OnPaintTicks(e, trackBounds);
          this.OnPaintAfterTicks(e, trackBounds);
          this.OnPaintCursorIndicator(e);
        }
        finally
        {
          g.Restore(state);
          g.TextRenderingHint = previousHint;
        }
      }

      base.OnPaint(e);
    }

    /// <summary>
    /// Draws the adaptive major, middle, and minor ticks and coordinate labels within the active track bounds.
    /// </summary>
    /// <param name="e">A <see cref="PaintEventArgs" /> that contains the event data.</param>
    /// <param name="trackBounds">The clipped bounds of the active image track in ruler client coordinates.</param>
    protected virtual void OnPaintTicks(PaintEventArgs e, Rectangle trackBounds)
    {
      if (!_isMappingValid || trackBounds.Width <= 0 || trackBounds.Height <= 0)
      {
        return;
      }

      if (!RulerCalculator.IsFinite(_screenPixelsPerUnit) || _screenPixelsPerUnit <= 0.0 || !RulerCalculator.IsFinite(_originInRuler))
      {
        return;
      }

      Rectangle visibleClip = Rectangle.Intersect(e.ClipRectangle, trackBounds);
      if (visibleClip.Width <= 0 || visibleClip.Height <= 0)
      {
        return;
      }

      bool isHorizontal = _orientation == Orientation.Horizontal;
      Graphics g = e.Graphics;
      Font font = this.Font ?? Control.DefaultFont;
      StringFormat format = this.GetLabelFormat();

      int trackStart = isHorizontal ? trackBounds.Left : trackBounds.Top;
      int trackEnd = isHorizontal ? trackBounds.Right : trackBounds.Bottom;
      double minTrackUnit = (trackStart - _originInRuler) / _screenPixelsPerUnit;
      double maxTrackUnit = (trackEnd - _originInRuler) / _screenPixelsPerUnit;
      bool integerOnly = _unit == RulerUnit.Pixel;

      RulerTickLayout layout = RulerCalculator.ComputeTickLayout(_screenPixelsPerUnit, integerOnly, RulerCalculator.MinMajorTickPixels);
      if (!layout.IsValid)
      {
        return;
      }

      double maxLabelExtent = MeasureMaxLabelExtent(g, font, format, minTrackUnit, maxTrackUnit, layout);
      double effectiveMinMajorPx = Math.Max(RulerCalculator.MinMajorTickPixels, maxLabelExtent + RulerCalculator.LabelPaddingPx);

      if (layout.MajorStep * _screenPixelsPerUnit < effectiveMinMajorPx)
      {
        layout = RulerCalculator.ComputeTickLayout(_screenPixelsPerUnit, integerOnly, effectiveMinMajorPx);
        if (!layout.IsValid)
        {
          return;
        }

        double updatedExtent = MeasureMaxLabelExtent(g, font, format, minTrackUnit, maxTrackUnit, layout);
        if (updatedExtent > maxLabelExtent)
        {
          maxLabelExtent = updatedExtent;
        }
      }

      int visibleStart = isHorizontal ? visibleClip.Left : visibleClip.Top;
      int visibleEnd = isHorizontal ? visibleClip.Right : visibleClip.Bottom;
      double expand = maxLabelExtent + 4.0;
      double minClipUnit = (visibleStart - expand - _originInRuler) / _screenPixelsPerUnit;
      double maxClipUnit = (visibleEnd + expand - _originInRuler) / _screenPixelsPerUnit;

      long firstIndex;
      long lastIndex;
      if (!RulerCalculator.TryGetTickIndexRange(minClipUnit, maxClipUnit, layout.MajorStep, out firstIndex, out lastIndex))
      {
        return;
      }

      int thickness = isHorizontal ? this.ClientSize.Height : this.ClientSize.Width;
      int edge = thickness - 1;
      int fontHeight = (int)Math.Ceiling(g.MeasureString("0", font, PointF.Empty, format).Height);
      int maxMidFromFont = Math.Max(3, thickness - fontHeight - 1);
      int desiredMid = (int)Math.Round(thickness * 0.45, MidpointRounding.AwayFromZero);
      int midHeight = Math.Min(desiredMid, maxMidFromFont);
      if (midHeight < 3)
      {
        midHeight = 3;
      }

      if (midHeight > edge)
      {
        midHeight = edge;
      }

      int desiredMinor = (int)Math.Round(thickness * 0.25, MidpointRounding.AwayFromZero);
      int minorHeight = Math.Min(desiredMinor, midHeight > 2 ? midHeight - 1 : 2);
      if (minorHeight < 2)
      {
        minorHeight = 2;
      }

      if (minorHeight > edge)
      {
        minorHeight = edge;
      }

      Pen tickPen = this.GetTickPen();
      SolidBrush foreBrush = this.GetForeBrush();

      for (long majorIndex = firstIndex; majorIndex <= lastIndex; majorIndex++)
      {
        double majorUnit = majorIndex * layout.MajorStep;
        double majorPos = _originInRuler + (majorUnit * _screenPixelsPerUnit);
        if (!RulerCalculator.IsFinite(majorPos) || majorPos < int.MinValue || majorPos > int.MaxValue)
        {
          continue;
        }

        int majorPx = (int)Math.Round(majorPos, MidpointRounding.AwayFromZero);

        if (isHorizontal)
        {
          if (majorPx >= visibleStart - 1 && majorPx <= visibleEnd + 1 && edge > 0)
          {
            g.DrawLine(tickPen, majorPx, 0, majorPx, edge - 1);
          }

          string label = RulerCalculator.FormatTickLabel(majorIndex, layout.Mantissa, layout.Exponent);
          if (!string.IsNullOrEmpty(label))
          {
            g.DrawString(label, font, foreBrush, majorPx + 2F, 1F, format);
          }
        }
        else
        {
          if (majorPx >= visibleStart - 1 && majorPx <= visibleEnd + 1 && edge > 0)
          {
            g.DrawLine(tickPen, 0, majorPx, edge - 1, majorPx);
          }

          string label = RulerCalculator.FormatTickLabel(majorIndex, layout.Mantissa, layout.Exponent);
          if (!string.IsNullOrEmpty(label))
          {
            GraphicsState textState = g.Save();
            try
            {
              g.TranslateTransform(1F, majorPx - 2F);
              g.RotateTransform(-90F);
              g.DrawString(label, font, foreBrush, 0F, 0F, format);
            }
            finally
            {
              g.Restore(textState);
            }
          }
        }

        if (layout.Subdivisions > 1 && edge > 0)
        {
          for (int sub = 1; sub < layout.Subdivisions; sub++)
          {
            double subUnit = (majorIndex + (sub / (double)layout.Subdivisions)) * layout.MajorStep;
            double subPos = _originInRuler + (subUnit * _screenPixelsPerUnit);
            int subPx = (int)Math.Round(subPos, MidpointRounding.AwayFromZero);

            if (subPx < visibleStart - 1 || subPx > visibleEnd + 1)
            {
              continue;
            }

            int tickLen = sub == layout.MidTickIndex ? midHeight : minorHeight;
            if (tickLen <= 0)
            {
              continue;
            }

            if (isHorizontal)
            {
              g.DrawLine(tickPen, subPx, edge - tickLen, subPx, edge - 1);
            }
            else
            {
              g.DrawLine(tickPen, edge - tickLen, subPx, edge - 1, subPx);
            }
          }
        }
      }
    }

    /// <summary>
    /// Extension hook invoked after ticks and labels are painted and before the cursor indicator is painted.
    /// </summary>
    /// <param name="e">A <see cref="PaintEventArgs" /> that contains the event data.</param>
    /// <param name="trackBounds">The clipped bounds of the active image track in ruler client coordinates.</param>
    protected virtual void OnPaintAfterTicks(PaintEventArgs e, Rectangle trackBounds)
    {
    }

    /// <summary>
    /// Draws the mouse tracking cursor indicator line when a cursor position is active.
    /// </summary>
    /// <param name="e">A <see cref="PaintEventArgs" /> that contains the event data.</param>
    protected virtual void OnPaintCursorIndicator(PaintEventArgs e)
    {
      if (!_cursorPosition.HasValue)
      {
        return;
      }

      int pos = _cursorPosition.Value;
      Size clientSize = this.ClientSize;
      Pen cursorPen = this.GetCursorPen();

      if (_orientation == Orientation.Horizontal)
      {
        int edge = clientSize.Height - 1;
        if (edge > 0)
        {
          e.Graphics.DrawLine(cursorPen, pos, 0, pos, edge - 1);
        }
      }
      else
      {
        int edge = clientSize.Width - 1;
        if (edge > 0)
        {
          e.Graphics.DrawLine(cursorPen, 0, pos, edge - 1, pos);
        }
      }
    }

    private static double MeasureMaxLabelExtent(
      Graphics g,
      Font font,
      StringFormat format,
      double minTrackUnit,
      double maxTrackUnit,
      RulerTickLayout layout)
    {
      string[] candidates = RulerCalculator.GetCandidateLabels(minTrackUnit, maxTrackUnit, layout.MajorStep, layout.Mantissa, layout.Exponent);
      double maxExtent = 0.0;

      for (int i = 0; i < candidates.Length; i++)
      {
        SizeF size = g.MeasureString(candidates[i], font, PointF.Empty, format);
        if (size.Width > maxExtent)
        {
          maxExtent = size.Width;
        }
      }

      return Math.Ceiling(maxExtent);
    }

    private static bool DoubleEquals(double left, double right)
    {
      if (double.IsNaN(left) && double.IsNaN(right))
      {
        return true;
      }

      return left == right;
    }

    private static void DisposeObject<T>(ref T resource)
      where T : class, IDisposable
    {
      if (resource != null)
      {
        resource.Dispose();
        resource = null;
      }
    }

    private void InvalidateCursorStrip(int position)
    {
      Size clientSize = this.ClientSize;
      if (clientSize.Width <= 0 || clientSize.Height <= 0)
      {
        return;
      }

      Rectangle strip = _orientation == Orientation.Horizontal
        ? new Rectangle(position - 1, 0, 3, clientSize.Height)
        : new Rectangle(0, position - 1, clientSize.Width, 3);

      strip.Intersect(new Rectangle(Point.Empty, clientSize));
      if (!strip.IsEmpty)
      {
        this.Invalidate(strip);
      }
    }

    private void RegisterEscapeFilter()
    {
      if (!_isEscapeFilterRegistered)
      {
        Application.AddMessageFilter(_escapeFilter);
        _isEscapeFilterRegistered = true;
      }
    }

    private void UnregisterEscapeFilter()
    {
      if (_isEscapeFilterRegistered)
      {
        Application.RemoveMessageFilter(_escapeFilter);
        _isEscapeFilterRegistered = false;
      }
    }

    private SolidBrush GetBackBrush()
    {
      if (_backBrush == null)
      {
        _backBrush = new SolidBrush(this.BackColor);
      }

      return _backBrush;
    }

    private SolidBrush GetForeBrush()
    {
      if (_foreBrush == null)
      {
        _foreBrush = new SolidBrush(this.ForeColor);
      }

      return _foreBrush;
    }

    private Pen GetTickPen()
    {
      if (_tickPen == null)
      {
        _tickPen = new Pen(_tickColor, 1F);
      }

      return _tickPen;
    }

    private Pen GetBorderPen()
    {
      if (_borderPen == null)
      {
        _borderPen = new Pen(_borderColor, 1F);
      }

      return _borderPen;
    }

    private Pen GetCursorPen()
    {
      if (_cursorPen == null)
      {
        _cursorPen = new Pen(_cursorColor, 1F);
      }

      return _cursorPen;
    }

    private StringFormat GetLabelFormat()
    {
      if (_labelFormat == null)
      {
        _labelFormat = (StringFormat)StringFormat.GenericTypographic.Clone();
        _labelFormat.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
        _labelFormat.Trimming = StringTrimming.None;
        _labelFormat.Alignment = StringAlignment.Near;
        _labelFormat.LineAlignment = StringAlignment.Near;
      }

      return _labelFormat;
    }

    private void DisposeGdiResources()
    {
      DisposeObject(ref _backBrush);
      DisposeObject(ref _foreBrush);
      DisposeObject(ref _tickPen);
      DisposeObject(ref _borderPen);
      DisposeObject(ref _cursorPen);
      DisposeObject(ref _labelFormat);
    }

    private sealed class EscapeKeyMessageFilter : IMessageFilter
    {
      private readonly ImageBoxRuler _ruler;

      public EscapeKeyMessageFilter(ImageBoxRuler ruler)
      {
        _ruler = ruler;
      }

      public bool PreFilterMessage(ref Message m)
      {
        if (m.Msg == NativeMethods.WM_KEYDOWN && (Keys)(int)m.WParam.ToInt64() == Keys.Escape && _ruler._isDragging)
        {
          _ruler.CancelDrag();
          return true;
        }

        return false;
      }
    }
  }
}
