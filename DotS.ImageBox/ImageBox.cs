using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Cyotek.Windows.Forms;
using CyotekImageBox = Cyotek.Windows.Forms.ImageBox;

namespace DotS
{
  /// <summary>
  /// Container wrapper around <see cref="Cyotek.Windows.Forms.ImageBox" /> providing isolated horizontal and vertical rulers, unit selection, and extensibility hooks.
  /// </summary>
  [DefaultProperty("InnerImageBox")]
  [ToolboxItem(true)]
  public partial class ImageBox : ContainerControl
  {
    private const int MinRulerSize = 12;

    private const int MaxRulerSize = 128;

    private const int DefaultRulerSize = 22;

    private static readonly object _eventAllowOverscrollChanged = new object();

    private static readonly object _eventOverscrollMinimumVisibleChanged = new object();

    private static readonly object _eventBorderStyleChanged = new object();

    private static readonly object _eventShowHorizontalRulerChanged = new object();

    private static readonly object _eventShowVerticalRulerChanged = new object();

    private static readonly object _eventShowRulerCursorChanged = new object();

    private static readonly object _eventAllowRulerUnitMenuChanged = new object();

    private static readonly object _eventRulerUnitChanged = new object();

    private static readonly object _eventRulerSizeChanged = new object();

    private static readonly object _eventRulerDpiXChanged = new object();

    private static readonly object _eventRulerDpiYChanged = new object();

    private static readonly object _eventRulerBackColorChanged = new object();

    private static readonly object _eventRulerForeColorChanged = new object();

    private static readonly object _eventRulerTickColorChanged = new object();

    private static readonly object _eventRulerBorderColorChanged = new object();

    private static readonly object _eventRulerCursorColorChanged = new object();

    private static readonly object _eventRulerFontChanged = new object();

    private static readonly object _eventRulerDragStarting = new object();

    private static readonly object _eventRulerDragging = new object();

    private static readonly object _eventRulerDragCompleted = new object();

    private static readonly object _eventRulerCornerClicked = new object();

    private static readonly object _eventOverlayPaint = new object();

    private readonly CyotekImageBox _innerImageBox;

    private readonly ImageBoxRuler _horizontalRuler;

    private readonly ImageBoxRuler _verticalRuler;

    private readonly RulerCornerControl _cornerControl;

    private readonly bool _usesFallbackInnerMouseMove;

    private BorderStyle _borderStyle;

    private bool _allowOverscroll;

    private int _overscrollMinimumVisible;

    private bool _showHorizontalRuler;

    private bool _showVerticalRuler;

    private bool _showRulerCursor;

    private bool _allowRulerUnitMenu;

    private RulerUnit _rulerUnit;

    private int _rulerSize;

    private float _rulerDpiX;

    private float _rulerDpiY;

    private Color _rulerBackColor;

    private Color _rulerForeColor;

    private Color _rulerTickColor;

    private Color _rulerBorderColor;

    private Color _rulerCursorColor;

    private Font _rulerFont;

    private Font _defaultRulerFont;

    private ContextMenuStrip _rulerUnitMenu;

    private bool _isLayingOut;

    private bool _eventsBound;

    private bool _hasLastSyncSnapshot;

    private RulerSyncSnapshot _lastSyncSnapshot;

    /// <summary>
    /// Initializes a new instance of the <see cref="ImageBox" /> class.
    /// </summary>
    /// <exception cref="InvalidOperationException"><see cref="CreateInnerImageBox" /> or <see cref="CreateRuler" /> returned <c>null</c>.</exception>
    public ImageBox()
    {
      _borderStyle = BorderStyle.Fixed3D;
      _allowOverscroll = false;
      _overscrollMinimumVisible = OverscrollCalculator.DefaultMinimumVisible;
      _showHorizontalRuler = false;
      _showVerticalRuler = false;
      _showRulerCursor = true;
      _allowRulerUnitMenu = true;
      _rulerUnit = RulerUnit.Pixel;
      _rulerSize = DefaultRulerSize;
      _rulerDpiX = 0F;
      _rulerDpiY = 0F;
      _rulerBackColor = SystemColors.Control;
      _rulerForeColor = SystemColors.ControlText;
      _rulerTickColor = SystemColors.ControlDarkDark;
      _rulerBorderColor = SystemColors.ControlDark;
      _rulerCursorColor = SystemColors.Highlight;

      this.SuspendLayout();
      base.AutoScroll = false;

      _innerImageBox = this.CreateInnerImageBox();
      if (_innerImageBox == null)
      {
        throw new InvalidOperationException("CreateInnerImageBox must return a non-null instance.");
      }

      _horizontalRuler = this.CreateRuler(Orientation.Horizontal);
      if (_horizontalRuler == null)
      {
        throw new InvalidOperationException("CreateRuler(Orientation.Horizontal) must return a non-null instance.");
      }

      _verticalRuler = this.CreateRuler(Orientation.Vertical);
      if (_verticalRuler == null)
      {
        throw new InvalidOperationException("CreateRuler(Orientation.Vertical) must return a non-null instance.");
      }

      _cornerControl = new RulerCornerControl();

      _innerImageBox.Name = "innerImageBox";
      _innerImageBox.BorderStyle = BorderStyle.None;
      _innerImageBox.Dock = DockStyle.None;
      _innerImageBox.Anchor = AnchorStyles.Top | AnchorStyles.Left;
      _innerImageBox.AutoSize = false;

      _horizontalRuler.Name = "horizontalRuler";
      _horizontalRuler.Owner = this;
      _horizontalRuler.Visible = false;
      _horizontalRuler.TabStop = false;

      _verticalRuler.Name = "verticalRuler";
      _verticalRuler.Owner = this;
      _verticalRuler.Visible = false;
      _verticalRuler.TabStop = false;

      _cornerControl.Name = "rulerCorner";
      _cornerControl.Visible = false;
      _cornerControl.TabStop = false;

      this.ApplyRulerAppearance();
      _cornerControl.UnitText = RulerCalculator.GetUnitAbbreviation(_rulerUnit);

      this.Controls.Add(_cornerControl);
      this.Controls.Add(_horizontalRuler);
      this.Controls.Add(_verticalRuler);
      this.Controls.Add(_innerImageBox);

      _usesFallbackInnerMouseMove = !(_innerImageBox is HostImageBox);
      this.BindEvents();

      this.ResumeLayout(false);
      this.LayoutChildren();
    }

    #region Events

    /// <summary>
    /// Occurs when the <see cref="AllowOverscroll" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler AllowOverscrollChanged
    {
      add { this.Events.AddHandler(_eventAllowOverscrollChanged, value); }
      remove { this.Events.RemoveHandler(_eventAllowOverscrollChanged, value); }
    }

    /// <summary>
    /// Occurs when the <see cref="OverscrollMinimumVisible" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler OverscrollMinimumVisibleChanged
    {
      add { this.Events.AddHandler(_eventOverscrollMinimumVisibleChanged, value); }
      remove { this.Events.RemoveHandler(_eventOverscrollMinimumVisibleChanged, value); }
    }

    /// <summary>
    /// Occurs when the <see cref="BorderStyle" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler BorderStyleChanged
    {
      add { this.Events.AddHandler(_eventBorderStyleChanged, value); }
      remove { this.Events.RemoveHandler(_eventBorderStyleChanged, value); }
    }

    /// <summary>
    /// Occurs when the <see cref="ShowHorizontalRuler" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler ShowHorizontalRulerChanged
    {
      add { this.Events.AddHandler(_eventShowHorizontalRulerChanged, value); }
      remove { this.Events.RemoveHandler(_eventShowHorizontalRulerChanged, value); }
    }

    /// <summary>
    /// Occurs when the <see cref="ShowVerticalRuler" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler ShowVerticalRulerChanged
    {
      add { this.Events.AddHandler(_eventShowVerticalRulerChanged, value); }
      remove { this.Events.RemoveHandler(_eventShowVerticalRulerChanged, value); }
    }

    /// <summary>
    /// Occurs when the <see cref="ShowRulerCursor" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler ShowRulerCursorChanged
    {
      add { this.Events.AddHandler(_eventShowRulerCursorChanged, value); }
      remove { this.Events.RemoveHandler(_eventShowRulerCursorChanged, value); }
    }

    /// <summary>
    /// Occurs when the <see cref="AllowRulerUnitMenu" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler AllowRulerUnitMenuChanged
    {
      add { this.Events.AddHandler(_eventAllowRulerUnitMenuChanged, value); }
      remove { this.Events.RemoveHandler(_eventAllowRulerUnitMenuChanged, value); }
    }

    /// <summary>
    /// Occurs when the <see cref="RulerUnit" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler RulerUnitChanged
    {
      add { this.Events.AddHandler(_eventRulerUnitChanged, value); }
      remove { this.Events.RemoveHandler(_eventRulerUnitChanged, value); }
    }

    /// <summary>
    /// Occurs when the <see cref="RulerSize" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler RulerSizeChanged
    {
      add { this.Events.AddHandler(_eventRulerSizeChanged, value); }
      remove { this.Events.RemoveHandler(_eventRulerSizeChanged, value); }
    }

    /// <summary>
    /// Occurs when the <see cref="RulerDpiX" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler RulerDpiXChanged
    {
      add { this.Events.AddHandler(_eventRulerDpiXChanged, value); }
      remove { this.Events.RemoveHandler(_eventRulerDpiXChanged, value); }
    }

    /// <summary>
    /// Occurs when the <see cref="RulerDpiY" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler RulerDpiYChanged
    {
      add { this.Events.AddHandler(_eventRulerDpiYChanged, value); }
      remove { this.Events.RemoveHandler(_eventRulerDpiYChanged, value); }
    }

    /// <summary>
    /// Occurs when the <see cref="RulerBackColor" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler RulerBackColorChanged
    {
      add { this.Events.AddHandler(_eventRulerBackColorChanged, value); }
      remove { this.Events.RemoveHandler(_eventRulerBackColorChanged, value); }
    }

    /// <summary>
    /// Occurs when the <see cref="RulerForeColor" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler RulerForeColorChanged
    {
      add { this.Events.AddHandler(_eventRulerForeColorChanged, value); }
      remove { this.Events.RemoveHandler(_eventRulerForeColorChanged, value); }
    }

    /// <summary>
    /// Occurs when the <see cref="RulerTickColor" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler RulerTickColorChanged
    {
      add { this.Events.AddHandler(_eventRulerTickColorChanged, value); }
      remove { this.Events.RemoveHandler(_eventRulerTickColorChanged, value); }
    }

    /// <summary>
    /// Occurs when the <see cref="RulerBorderColor" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler RulerBorderColorChanged
    {
      add { this.Events.AddHandler(_eventRulerBorderColorChanged, value); }
      remove { this.Events.RemoveHandler(_eventRulerBorderColorChanged, value); }
    }

    /// <summary>
    /// Occurs when the <see cref="RulerCursorColor" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler RulerCursorColorChanged
    {
      add { this.Events.AddHandler(_eventRulerCursorColorChanged, value); }
      remove { this.Events.RemoveHandler(_eventRulerCursorColorChanged, value); }
    }

    /// <summary>
    /// Occurs when the <see cref="RulerFont" /> property value changes.
    /// </summary>
    [Category("Property Changed")]
    public event EventHandler RulerFontChanged
    {
      add { this.Events.AddHandler(_eventRulerFontChanged, value); }
      remove { this.Events.RemoveHandler(_eventRulerFontChanged, value); }
    }

    /// <summary>
    /// Occurs when a left-button drag gesture crosses the system drag threshold on a ruler. Set <see cref="RulerDragEventArgs.Handled" /> to <c>true</c> to claim the drag.
    /// </summary>
    [Category("Action")]
    public event EventHandler<RulerDragEventArgs> RulerDragStarting
    {
      add { this.Events.AddHandler(_eventRulerDragStarting, value); }
      remove { this.Events.RemoveHandler(_eventRulerDragStarting, value); }
    }

    /// <summary>
    /// Occurs repeatedly while a claimed ruler drag gesture is in progress.
    /// </summary>
    [Category("Action")]
    public event EventHandler<RulerDragEventArgs> RulerDragging
    {
      add { this.Events.AddHandler(_eventRulerDragging, value); }
      remove { this.Events.RemoveHandler(_eventRulerDragging, value); }
    }

    /// <summary>
    /// Occurs when a claimed ruler drag gesture finishes or is cancelled.
    /// </summary>
    [Category("Action")]
    public event EventHandler<RulerDragEventArgs> RulerDragCompleted
    {
      add { this.Events.AddHandler(_eventRulerDragCompleted, value); }
      remove { this.Events.RemoveHandler(_eventRulerDragCompleted, value); }
    }

    /// <summary>
    /// Occurs when the top-left ruler intersection corner is left-clicked. Set <see cref="CancelEventArgs.Cancel" /> to <c>true</c> to suppress the built-in unit menu.
    /// </summary>
    [Category("Action")]
    public event CancelEventHandler RulerCornerClicked
    {
      add { this.Events.AddHandler(_eventRulerCornerClicked, value); }
      remove { this.Events.RemoveHandler(_eventRulerCornerClicked, value); }
    }

    /// <summary>
    /// Occurs during <see cref="InnerImageBox" /> painting after all built-in image layers are drawn, inside the same double buffer.
    /// </summary>
    [Category("Appearance")]
    public event PaintEventHandler OverlayPaint
    {
      add { this.Events.AddHandler(_eventOverlayPaint, value); }
      remove { this.Events.RemoveHandler(_eventOverlayPaint, value); }
    }

    #endregion

    #region Properties

    /// <summary>
    /// Gets or sets a value indicating whether container auto-scrolling is enabled. Always <c>false</c> because scrolling is owned by <see cref="InnerImageBox" />.
    /// </summary>
    /// <value>Always <c>false</c>.</value>
    [Browsable(false)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public override bool AutoScroll
    {
      get { return false; }
      set { base.AutoScroll = false; }
    }

    /// <summary>
    /// Gets the inner <see cref="Cyotek.Windows.Forms.ImageBox" /> control responsible for image rendering, zooming, and scrolling.
    /// </summary>
    /// <value>The hosted <see cref="Cyotek.Windows.Forms.ImageBox" /> instance.</value>
    [Category("Behavior")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
    public CyotekImageBox InnerImageBox
    {
      get { return _innerImageBox; }
    }

    /// <summary>
    /// Gets the horizontal ruler child control.
    /// </summary>
    /// <value>The horizontal <see cref="ImageBoxRuler" /> instance.</value>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ImageBoxRuler HorizontalRuler
    {
      get { return _horizontalRuler; }
    }

    /// <summary>
    /// Gets the vertical ruler child control.
    /// </summary>
    /// <value>The vertical <see cref="ImageBoxRuler" /> instance.</value>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ImageBoxRuler VerticalRuler
    {
      get { return _verticalRuler; }
    }

    /// <summary>
    /// Gets or sets a value indicating whether four-way symmetric overscroll panning is enabled in <see cref="ImageBoxSizeMode.Normal" /> mode.
    /// </summary>
    /// <value><c>true</c> to enable overscroll panning; otherwise, <c>false</c>. Default is <c>false</c>.</value>
    [Category("Behavior")]
    [DefaultValue(false)]
    public bool AllowOverscroll
    {
      get { return _allowOverscroll; }
      set
      {
        if (_allowOverscroll != value)
        {
          _allowOverscroll = value;
          HostImageBox host = _innerImageBox as HostImageBox;
          if (host != null)
          {
            host.SetOverscrollOptions(_allowOverscroll, _overscrollMinimumVisible);
          }

          this.SyncRulersIfChanged(false);
          this.OnAllowOverscrollChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets or sets the minimum number of image pixels kept visible inside the viewport along each edge during overscroll panning.
    /// </summary>
    /// <value>A positive integer greater than or equal to 1. Default is 32.</value>
    /// <exception cref="ArgumentOutOfRangeException">The assigned value is less than 1.</exception>
    [Category("Behavior")]
    [DefaultValue(OverscrollCalculator.DefaultMinimumVisible)]
    public int OverscrollMinimumVisible
    {
      get { return _overscrollMinimumVisible; }
      set
      {
        if (value < 1)
        {
          throw new ArgumentOutOfRangeException("value", value, "OverscrollMinimumVisible must be at least 1.");
        }

        if (_overscrollMinimumVisible != value)
        {
          _overscrollMinimumVisible = value;
          HostImageBox host = _innerImageBox as HostImageBox;
          if (host != null)
          {
            host.SetOverscrollOptions(_allowOverscroll, _overscrollMinimumVisible);
          }

          this.SyncRulersIfChanged(false);
          this.OnOverscrollMinimumVisibleChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets or sets the outer border style of the <see cref="ImageBox" /> wrapper control.
    /// </summary>
    /// <value>One of the <see cref="System.Windows.Forms.BorderStyle" /> values. Default is <see cref="System.Windows.Forms.BorderStyle.Fixed3D" />.</value>
    /// <exception cref="InvalidEnumArgumentException">The assigned value is not a defined <see cref="System.Windows.Forms.BorderStyle" />.</exception>
    [Category("Appearance")]
    [DefaultValue(BorderStyle.Fixed3D)]
    public BorderStyle BorderStyle
    {
      get { return _borderStyle; }
      set
      {
        if (!Enum.IsDefined(typeof(BorderStyle), value))
        {
          throw new InvalidEnumArgumentException("value", (int)value, typeof(BorderStyle));
        }

        if (_borderStyle != value)
        {
          _borderStyle = value;
          this.UpdateStyles();
          this.PerformLayout();
          this.LayoutChildren();
          this.SyncRulersIfChanged(true);
          this.OnBorderStyleChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the horizontal ruler is displayed.
    /// </summary>
    /// <value><c>true</c> to display the horizontal ruler; otherwise, <c>false</c>. Default is <c>false</c>.</value>
    [Category("Appearance")]
    [DefaultValue(false)]
    public bool ShowHorizontalRuler
    {
      get { return _showHorizontalRuler; }
      set
      {
        if (_showHorizontalRuler != value)
        {
          _showHorizontalRuler = value;
          if (!value)
          {
            _horizontalRuler.CancelDrag();
            _horizontalRuler.SetCursorPosition(null);
          }

          this.SyncRulerUnitMenu();
          this.LayoutChildren();
          this.SyncRulersIfChanged(true);
          this.OnShowHorizontalRulerChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the vertical ruler is displayed.
    /// </summary>
    /// <value><c>true</c> to display the vertical ruler; otherwise, <c>false</c>. Default is <c>false</c>.</value>
    [Category("Appearance")]
    [DefaultValue(false)]
    public bool ShowVerticalRuler
    {
      get { return _showVerticalRuler; }
      set
      {
        if (_showVerticalRuler != value)
        {
          _showVerticalRuler = value;
          if (!value)
          {
            _verticalRuler.CancelDrag();
            _verticalRuler.SetCursorPosition(null);
          }

          this.SyncRulerUnitMenu();
          this.LayoutChildren();
          this.SyncRulersIfChanged(true);
          this.OnShowVerticalRulerChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the live pointer tracking indicator line is drawn on visible rulers.
    /// </summary>
    /// <value><c>true</c> to show the tracking line; otherwise, <c>false</c>. Default is <c>true</c>.</value>
    [Category("Appearance")]
    [DefaultValue(true)]
    public bool ShowRulerCursor
    {
      get { return _showRulerCursor; }
      set
      {
        if (_showRulerCursor != value)
        {
          _showRulerCursor = value;
          if (!value)
          {
            this.ClearCursorIndicators();
          }

          this.OnShowRulerCursorChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the built-in unit selection context menu is enabled on ruler regions and the corner square.
    /// </summary>
    /// <value><c>true</c> to allow the built-in menu; otherwise, <c>false</c>. Default is <c>true</c>.</value>
    [Category("Behavior")]
    [DefaultValue(true)]
    public bool AllowRulerUnitMenu
    {
      get { return _allowRulerUnitMenu; }
      set
      {
        if (_allowRulerUnitMenu != value)
        {
          _allowRulerUnitMenu = value;
          this.SyncRulerUnitMenu();
          this.OnAllowRulerUnitMenuChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets or sets the measurement unit displayed on the rulers and corner indicator.
    /// </summary>
    /// <value>One of the <see cref="DotS.RulerUnit" /> values. Default is <see cref="DotS.RulerUnit.Pixel" />.</value>
    /// <exception cref="InvalidEnumArgumentException">The assigned value is not a defined <see cref="DotS.RulerUnit" />.</exception>
    [Category("Appearance")]
    [DefaultValue(RulerUnit.Pixel)]
    public RulerUnit RulerUnit
    {
      get { return _rulerUnit; }
      set
      {
        if (!Enum.IsDefined(typeof(RulerUnit), value))
        {
          throw new InvalidEnumArgumentException("value", (int)value, typeof(RulerUnit));
        }

        if (_rulerUnit != value)
        {
          _rulerUnit = value;
          _cornerControl.UnitText = RulerCalculator.GetUnitAbbreviation(value);
          this.UpdateRulerUnitMenuChecks();
          this.SyncRulersIfChanged(true);
          this.OnRulerUnitChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets or sets the thickness of the horizontal and vertical rulers in pixels.
    /// </summary>
    /// <value>The ruler thickness between 12 and 128 pixels. Default is 22.</value>
    /// <exception cref="ArgumentOutOfRangeException">The assigned value is less than 12 or greater than 128.</exception>
    [Category("Appearance")]
    [DefaultValue(DefaultRulerSize)]
    public int RulerSize
    {
      get { return _rulerSize; }
      set
      {
        if (value < MinRulerSize || value > MaxRulerSize)
        {
          throw new ArgumentOutOfRangeException("value", value, "RulerSize must be between 12 and 128 pixels.");
        }

        if (_rulerSize != value)
        {
          _rulerSize = value;
          this.LayoutChildren();
          this.SyncRulersIfChanged(true);
          this.OnRulerSizeChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets or sets the explicit horizontal DPI override used for physical unit calculations, or <c>0</c> to read automatically from the image.
    /// </summary>
    /// <value>A non-negative finite DPI value. Default is <c>0</c>.</value>
    /// <exception cref="ArgumentOutOfRangeException">The assigned value is negative, <see cref="float.NaN" />, or infinite.</exception>
    [Category("Behavior")]
    [DefaultValue(0F)]
    public float RulerDpiX
    {
      get { return _rulerDpiX; }
      set
      {
        if (!RulerCalculator.IsFinite(value) || value < 0F)
        {
          throw new ArgumentOutOfRangeException("value", value, "RulerDpiX must be a finite value greater than or equal to 0.");
        }

        if (_rulerDpiX != value)
        {
          _rulerDpiX = value;
          this.SyncRulersIfChanged(true);
          this.OnRulerDpiXChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets or sets the explicit vertical DPI override used for physical unit calculations, or <c>0</c> to read automatically from the image.
    /// </summary>
    /// <value>A non-negative finite DPI value. Default is <c>0</c>.</value>
    /// <exception cref="ArgumentOutOfRangeException">The assigned value is negative, <see cref="float.NaN" />, or infinite.</exception>
    [Category("Behavior")]
    [DefaultValue(0F)]
    public float RulerDpiY
    {
      get { return _rulerDpiY; }
      set
      {
        if (!RulerCalculator.IsFinite(value) || value < 0F)
        {
          throw new ArgumentOutOfRangeException("value", value, "RulerDpiY must be a finite value greater than or equal to 0.");
        }

        if (_rulerDpiY != value)
        {
          _rulerDpiY = value;
          this.SyncRulersIfChanged(true);
          this.OnRulerDpiYChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets or sets the background color of the rulers and corner square.
    /// </summary>
    /// <value>The ruler background <see cref="Color" />. Default is <see cref="SystemColors.Control" />.</value>
    [Category("Appearance")]
    [DefaultValue(typeof(Color), "Control")]
    public Color RulerBackColor
    {
      get { return _rulerBackColor; }
      set
      {
        if (_rulerBackColor != value)
        {
          _rulerBackColor = value;
          _horizontalRuler.BackColor = value;
          _verticalRuler.BackColor = value;
          _cornerControl.BackColor = value;
          this.OnRulerBackColorChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets or sets the foreground text color of the rulers and corner square.
    /// </summary>
    /// <value>The ruler foreground <see cref="Color" />. Default is <see cref="SystemColors.ControlText" />.</value>
    [Category("Appearance")]
    [DefaultValue(typeof(Color), "ControlText")]
    public Color RulerForeColor
    {
      get { return _rulerForeColor; }
      set
      {
        if (_rulerForeColor != value)
        {
          _rulerForeColor = value;
          _horizontalRuler.ForeColor = value;
          _verticalRuler.ForeColor = value;
          _cornerControl.ForeColor = value;
          this.OnRulerForeColorChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets or sets the tick mark color of the rulers.
    /// </summary>
    /// <value>The tick mark <see cref="Color" />. Default is <see cref="SystemColors.ControlDarkDark" />.</value>
    [Category("Appearance")]
    [DefaultValue(typeof(Color), "ControlDarkDark")]
    public Color RulerTickColor
    {
      get { return _rulerTickColor; }
      set
      {
        if (_rulerTickColor != value)
        {
          _rulerTickColor = value;
          _horizontalRuler.TickColor = value;
          _verticalRuler.TickColor = value;
          this.OnRulerTickColorChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets or sets the separator border color of the rulers and corner square.
    /// </summary>
    /// <value>The separator border <see cref="Color" />. Default is <see cref="SystemColors.ControlDark" />.</value>
    [Category("Appearance")]
    [DefaultValue(typeof(Color), "ControlDark")]
    public Color RulerBorderColor
    {
      get { return _rulerBorderColor; }
      set
      {
        if (_rulerBorderColor != value)
        {
          _rulerBorderColor = value;
          _horizontalRuler.BorderColor = value;
          _verticalRuler.BorderColor = value;
          _cornerControl.BorderColor = value;
          this.OnRulerBorderColorChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets or sets the color of the mouse tracking indicator line on the rulers.
    /// </summary>
    /// <value>The tracking indicator <see cref="Color" />. Default is <see cref="SystemColors.Highlight" />.</value>
    [Category("Appearance")]
    [DefaultValue(typeof(Color), "Highlight")]
    public Color RulerCursorColor
    {
      get { return _rulerCursorColor; }
      set
      {
        if (_rulerCursorColor != value)
        {
          _rulerCursorColor = value;
          _horizontalRuler.CursorColor = value;
          _verticalRuler.CursorColor = value;
          this.OnRulerCursorColorChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets or sets the font used for ruler tick labels and the corner unit indicator. When <c>null</c>, a cached 7.5pt font derived from <see cref="Control.Font" /> is used. Externally supplied fonts are never disposed by this control.
    /// </summary>
    /// <value>A custom <see cref="Font" />, or <c>null</c> to use the default cached ruler font.</value>
    [Category("Appearance")]
    public Font RulerFont
    {
      get { return _rulerFont; }
      set
      {
        if (!object.ReferenceEquals(_rulerFont, value))
        {
          _rulerFont = value;
          Font effectiveFont = this.GetEffectiveRulerFont();
          this.ApplyRulerFont(effectiveFont);

          if (_rulerFont != null && _defaultRulerFont != null)
          {
            _defaultRulerFont.Dispose();
            _defaultRulerFont = null;
          }

          this.OnRulerFontChanged(EventArgs.Empty);
        }
      }
    }

    /// <summary>
    /// Gets the default size of the control.
    /// </summary>
    /// <value>A <see cref="Size" /> of 200 by 200 pixels.</value>
    protected override Size DefaultSize
    {
      get { return new Size(200, 200); }
    }

    /// <summary>
    /// Gets the required creation parameters when the control handle is created.
    /// </summary>
    /// <value>A <see cref="System.Windows.Forms.CreateParams" /> configured with the outer <see cref="BorderStyle" />.</value>
    protected override CreateParams CreateParams
    {
      get
      {
        CreateParams createParams = base.CreateParams;
        createParams.Style &= ~NativeMethods.WS_BORDER;
        createParams.ExStyle &= ~NativeMethods.WS_EX_CLIENTEDGE;

        switch (_borderStyle)
        {
          case BorderStyle.FixedSingle:
            createParams.Style |= NativeMethods.WS_BORDER;
            break;
          case BorderStyle.Fixed3D:
            createParams.ExStyle |= NativeMethods.WS_EX_CLIENTEDGE;
            break;
        }

        return createParams;
      }
    }

    internal Control CornerControl
    {
      get { return _cornerControl; }
    }

    #endregion

    #region Public Methods

    /// <summary>
    /// Determines whether the <see cref="RulerFont" /> property should be serialized by the designer.
    /// </summary>
    /// <returns><c>true</c> if a custom <see cref="RulerFont" /> is set; otherwise, <c>false</c>.</returns>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool ShouldSerializeRulerFont()
    {
      return _rulerFont != null;
    }

    /// <summary>
    /// Resets the <see cref="RulerFont" /> property to its default <c>null</c> value.
    /// </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void ResetRulerFont()
    {
      this.RulerFont = null;
    }

    /// <summary>
    /// Returns the effective horizontal DPI currently used for ruler calculations.
    /// </summary>
    /// <returns>The resolved horizontal DPI, falling back to <c>96</c> when unavailable.</returns>
    public float GetEffectiveRulerDpiX()
    {
      if (RulerCalculator.IsFinite(_rulerDpiX) && _rulerDpiX > 0F)
      {
        return _rulerDpiX;
      }

      float imageDpi = 0F;
      bool hasImage = false;

      if (!_innerImageBox.VirtualMode && _innerImageBox.Image != null)
      {
        try
        {
          imageDpi = _innerImageBox.Image.HorizontalResolution;
          hasImage = true;
        }
        catch (ArgumentException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (ExternalException)
        {
        }
      }

      return RulerCalculator.ResolveEffectiveDpi(_rulerDpiX, imageDpi, hasImage);
    }

    /// <summary>
    /// Returns the effective vertical DPI currently used for ruler calculations.
    /// </summary>
    /// <returns>The resolved vertical DPI, falling back to <c>96</c> when unavailable.</returns>
    public float GetEffectiveRulerDpiY()
    {
      if (RulerCalculator.IsFinite(_rulerDpiY) && _rulerDpiY > 0F)
      {
        return _rulerDpiY;
      }

      float imageDpi = 0F;
      bool hasImage = false;

      if (!_innerImageBox.VirtualMode && _innerImageBox.Image != null)
      {
        try
        {
          imageDpi = _innerImageBox.Image.VerticalResolution;
          hasImage = true;
        }
        catch (ArgumentException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (ExternalException)
        {
        }
      }

      return RulerCalculator.ResolveEffectiveDpi(_rulerDpiY, imageDpi, hasImage);
    }

    /// <summary>
    /// Determines which visible ruler region contains the specified point in this control's client coordinates.
    /// </summary>
    /// <param name="clientLocation">The point relative to <see cref="ImageBox" /> client coordinates.</param>
    /// <returns>One of the <see cref="RulerRegion" /> values.</returns>
    public RulerRegion HitTestRuler(Point clientLocation)
    {
      if (_showHorizontalRuler && _showVerticalRuler && _cornerControl.Bounds.Contains(clientLocation))
      {
        return RulerRegion.Corner;
      }

      if (_showHorizontalRuler && _horizontalRuler.Bounds.Contains(clientLocation))
      {
        return RulerRegion.Horizontal;
      }

      if (_showVerticalRuler && _verticalRuler.Bounds.Contains(clientLocation))
      {
        return RulerRegion.Vertical;
      }

      return RulerRegion.None;
    }

    /// <summary>
    /// Converts a coordinate in <see cref="InnerImageBox" /> client pixels to image pixel coordinates along the specified axis.
    /// </summary>
    /// <param name="orientation"><see cref="Orientation.Horizontal" /> for the X axis, or <see cref="Orientation.Vertical" /> for the Y axis.</param>
    /// <param name="clientCoordinate">The coordinate in <see cref="InnerImageBox" /> client pixels.</param>
    /// <returns>The corresponding image pixel coordinate, or <see cref="double.NaN" /> if the mapping is invalid.</returns>
    /// <exception cref="InvalidEnumArgumentException"><paramref name="orientation" /> is not a defined <see cref="Orientation" /> value.</exception>
    public double InnerClientToImage(Orientation orientation, double clientCoordinate)
    {
      ValidateOrientation(orientation);
      RulerAxisMapping axis = this.GetCurrentAxisMapping(orientation);
      return RulerCalculator.InnerClientToImage(axis, clientCoordinate);
    }

    /// <summary>
    /// Converts an image pixel coordinate to <see cref="InnerImageBox" /> client pixels along the specified axis.
    /// </summary>
    /// <param name="orientation"><see cref="Orientation.Horizontal" /> for the X axis, or <see cref="Orientation.Vertical" /> for the Y axis.</param>
    /// <param name="imageCoordinate">The coordinate in image pixels.</param>
    /// <returns>The corresponding <see cref="InnerImageBox" /> client coordinate, or <see cref="double.NaN" /> if the mapping is invalid.</returns>
    /// <exception cref="InvalidEnumArgumentException"><paramref name="orientation" /> is not a defined <see cref="Orientation" /> value.</exception>
    public double ImageToInnerClient(Orientation orientation, double imageCoordinate)
    {
      ValidateOrientation(orientation);
      RulerAxisMapping axis = this.GetCurrentAxisMapping(orientation);
      return RulerCalculator.ImageToInnerClient(axis, imageCoordinate);
    }

    /// <summary>
    /// Converts a value in image pixels to the active <see cref="RulerUnit" /> along the specified axis.
    /// </summary>
    /// <param name="orientation"><see cref="Orientation.Horizontal" /> for the X axis, or <see cref="Orientation.Vertical" /> for the Y axis.</param>
    /// <param name="imagePixels">The value in image pixels.</param>
    /// <returns>The equivalent value in the active <see cref="RulerUnit" />, or <see cref="double.NaN" /> if the input is not finite.</returns>
    /// <exception cref="InvalidEnumArgumentException"><paramref name="orientation" /> is not a defined <see cref="Orientation" /> value.</exception>
    public double ImageToUnit(Orientation orientation, double imagePixels)
    {
      ValidateOrientation(orientation);
      float dpi = orientation == Orientation.Horizontal ? this.GetEffectiveRulerDpiX() : this.GetEffectiveRulerDpiY();
      return RulerCalculator.ImageToUnit(_rulerUnit, dpi, imagePixels);
    }

    /// <summary>
    /// Converts a value in the active <see cref="RulerUnit" /> to image pixels along the specified axis.
    /// </summary>
    /// <param name="orientation"><see cref="Orientation.Horizontal" /> for the X axis, or <see cref="Orientation.Vertical" /> for the Y axis.</param>
    /// <param name="unitValue">The value in the active <see cref="RulerUnit" />.</param>
    /// <returns>The equivalent value in image pixels, or <see cref="double.NaN" /> if the input is not finite.</returns>
    /// <exception cref="InvalidEnumArgumentException"><paramref name="orientation" /> is not a defined <see cref="Orientation" /> value.</exception>
    public double UnitToImage(Orientation orientation, double unitValue)
    {
      ValidateOrientation(orientation);
      float dpi = orientation == Orientation.Horizontal ? this.GetEffectiveRulerDpiX() : this.GetEffectiveRulerDpiY();
      return RulerCalculator.UnitToImage(_rulerUnit, dpi, unitValue);
    }

    /// <summary>
    /// Returns the current location of image coordinate <c>(0, 0)</c> in <see cref="InnerImageBox" /> client pixels.
    /// </summary>
    /// <returns>The image origin in <see cref="InnerImageBox" /> client coordinates, or <see cref="Point.Empty" /> when no image or virtual view is active.</returns>
    public Point GetImageOrigin()
    {
      HostImageBox host = _innerImageBox as HostImageBox;
      Point origin;
      if (host != null && host.TryGetOverscrollOrigin(out origin))
      {
        return origin;
      }

      Size viewSize = this.GetCurrentViewSize();
      if (viewSize.IsEmpty)
      {
        return Point.Empty;
      }

      Rectangle viewport = _innerImageBox.GetImageViewPort();
      if (_innerImageBox.SizeMode == ImageBoxSizeMode.Stretch && viewport.Width > 0 && viewport.Height > 0)
      {
        return viewport.Location;
      }

      Point autoScrollPosition = _innerImageBox.AutoScrollPosition;
      return new Point(viewport.Left + autoScrollPosition.X, viewport.Top + autoScrollPosition.Y);
    }

    /// <summary>
    /// Moves image coordinate <c>(0, 0)</c> to the specified location in <see cref="InnerImageBox" /> client pixels, clamping to the active scrollable bounds.
    /// </summary>
    /// <param name="innerClientLocation">The desired location of image coordinate <c>(0, 0)</c> in <see cref="InnerImageBox" /> client coordinates.</param>
    public void SetImageOrigin(Point innerClientLocation)
    {
      Size viewSize = this.GetCurrentViewSize();
      bool canScroll = !viewSize.IsEmpty && _innerImageBox.SizeMode == ImageBoxSizeMode.Normal && _innerImageBox.AutoScroll;
      HostImageBox host = _innerImageBox as HostImageBox;

      if (host != null && (host.IsOverscrollActive || (_allowOverscroll && canScroll)))
      {
        host.SetImageOrigin(innerClientLocation);
      }
      else if (canScroll)
      {
        _innerImageBox.ScrollTo(Point.Empty, innerClientLocation);
      }

      this.SyncRulersIfChanged(false);
    }

    /// <summary>
    /// Synchronizes ruler mappings and forces a repaint of all currently visible ruler controls and the corner square.
    /// </summary>
    public void InvalidateRulers()
    {
      this.SyncRulersIfChanged(true);

      if (_showHorizontalRuler)
      {
        _horizontalRuler.Invalidate();
      }

      if (_showVerticalRuler)
      {
        _verticalRuler.Invalidate();
      }

      if (_showHorizontalRuler && _showVerticalRuler)
      {
        _cornerControl.Invalidate();
      }
    }

    /// <summary>
    /// Invalidates a narrow horizontal or vertical strip on <see cref="InnerImageBox" /> for efficient overlay updates such as guide previews.
    /// </summary>
    /// <param name="orientation"><see cref="Orientation.Horizontal" /> for a horizontal strip centered on Y, or <see cref="Orientation.Vertical" /> for a vertical strip centered on X.</param>
    /// <param name="innerClientCoordinate">The center coordinate in <see cref="InnerImageBox" /> client pixels.</param>
    /// <param name="thickness">The thickness of the strip in pixels. Must be at least 1.</param>
    /// <exception cref="InvalidEnumArgumentException"><paramref name="orientation" /> is not a defined <see cref="Orientation" /> value.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="thickness" /> is less than 1.</exception>
    public void InvalidateInnerStrip(Orientation orientation, int innerClientCoordinate, int thickness)
    {
      ValidateOrientation(orientation);
      if (thickness < 1)
      {
        throw new ArgumentOutOfRangeException("thickness", thickness, "thickness must be at least 1.");
      }

      if (_innerImageBox.IsDisposed)
      {
        return;
      }

      Size clientSize = _innerImageBox.ClientSize;
      if (clientSize.Width <= 0 || clientSize.Height <= 0)
      {
        return;
      }

      int half = thickness / 2;
      Rectangle strip = orientation == Orientation.Horizontal
        ? new Rectangle(0, innerClientCoordinate - half, clientSize.Width, thickness)
        : new Rectangle(innerClientCoordinate - half, 0, thickness, clientSize.Height);

      strip.Intersect(new Rectangle(Point.Empty, clientSize));
      if (!strip.IsEmpty)
      {
        _innerImageBox.Invalidate(strip);
      }
    }

    /// <summary>
    /// Invalidates the client region corresponding to the specified logical image rectangle on <see cref="InnerImageBox" />.
    /// </summary>
    /// <param name="imageRect">The rectangle in logical image pixel coordinates.</param>
    public void InvalidateImageRect(RectangleF imageRect)
    {
      if (imageRect.Width <= 0F || imageRect.Height <= 0F
        || _innerImageBox == null || _innerImageBox.IsDisposed)
      {
        return;
      }

      Size clientSize = _innerImageBox.ClientSize;
      if (clientSize.Width <= 0 || clientSize.Height <= 0)
      {
        return;
      }

      RulerAxisMapping axisX;
      RulerAxisMapping axisY;
      this.GetCurrentAxisMappings(out axisX, out axisY);
      if (!axisX.IsValid || !axisY.IsValid)
      {
        return;
      }

      double cLeft = RulerCalculator.ImageToInnerClient(axisX, imageRect.Left);
      double cRight = RulerCalculator.ImageToInnerClient(axisX, imageRect.Right);
      double cTop = RulerCalculator.ImageToInnerClient(axisY, imageRect.Top);
      double cBottom = RulerCalculator.ImageToInnerClient(axisY, imageRect.Bottom);

      if (!RulerCalculator.IsFinite(cLeft) || !RulerCalculator.IsFinite(cRight)
        || !RulerCalculator.IsFinite(cTop) || !RulerCalculator.IsFinite(cBottom))
      {
        return;
      }

      double minX = Math.Floor(Math.Min(cLeft, cRight)) - 2.0;
      double maxX = Math.Ceiling(Math.Max(cLeft, cRight)) + 2.0;
      double minY = Math.Floor(Math.Min(cTop, cBottom)) - 2.0;
      double maxY = Math.Ceiling(Math.Max(cTop, cBottom)) + 2.0;

      if (maxX <= 0.0 || minX >= clientSize.Width || maxY <= 0.0 || minY >= clientSize.Height)
      {
        return;
      }

      int left = (int)Math.Max(0.0, minX);
      int top = (int)Math.Max(0.0, minY);
      int right = (int)Math.Min(clientSize.Width, maxX);
      int bottom = (int)Math.Min(clientSize.Height, maxY);

      if (right > left && bottom > top)
      {
        _innerImageBox.Invalidate(Rectangle.FromLTRB(left, top, right, bottom));
      }
    }

    #endregion

    #region Protected Factory & Extension Hooks

    /// <summary>
    /// Creates the inner <see cref="Cyotek.Windows.Forms.ImageBox" /> control instance.
    /// </summary>
    /// <returns>A new <see cref="HostImageBox" /> by default.</returns>
    protected virtual CyotekImageBox CreateInnerImageBox()
    {
      return new HostImageBox(this);
    }

    /// <summary>
    /// Creates a ruler child control for the specified orientation.
    /// </summary>
    /// <param name="orientation">The orientation of the ruler to create.</param>
    /// <returns>A new <see cref="ImageBoxRuler" /> instance by default.</returns>
    protected virtual ImageBoxRuler CreateRuler(Orientation orientation)
    {
      return new ImageBoxRuler(orientation);
    }

    /// <summary>
    /// Raises the <see cref="AllowOverscrollChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnAllowOverscrollChanged(EventArgs e)
    {
      this.RaiseEvent(_eventAllowOverscrollChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="OverscrollMinimumVisibleChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnOverscrollMinimumVisibleChanged(EventArgs e)
    {
      this.RaiseEvent(_eventOverscrollMinimumVisibleChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="BorderStyleChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnBorderStyleChanged(EventArgs e)
    {
      this.RaiseEvent(_eventBorderStyleChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="ShowHorizontalRulerChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnShowHorizontalRulerChanged(EventArgs e)
    {
      this.RaiseEvent(_eventShowHorizontalRulerChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="ShowVerticalRulerChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnShowVerticalRulerChanged(EventArgs e)
    {
      this.RaiseEvent(_eventShowVerticalRulerChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="ShowRulerCursorChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnShowRulerCursorChanged(EventArgs e)
    {
      this.RaiseEvent(_eventShowRulerCursorChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="AllowRulerUnitMenuChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnAllowRulerUnitMenuChanged(EventArgs e)
    {
      this.RaiseEvent(_eventAllowRulerUnitMenuChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="RulerUnitChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnRulerUnitChanged(EventArgs e)
    {
      this.RaiseEvent(_eventRulerUnitChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="RulerSizeChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnRulerSizeChanged(EventArgs e)
    {
      this.RaiseEvent(_eventRulerSizeChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="RulerDpiXChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnRulerDpiXChanged(EventArgs e)
    {
      this.RaiseEvent(_eventRulerDpiXChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="RulerDpiYChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnRulerDpiYChanged(EventArgs e)
    {
      this.RaiseEvent(_eventRulerDpiYChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="RulerBackColorChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnRulerBackColorChanged(EventArgs e)
    {
      this.RaiseEvent(_eventRulerBackColorChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="RulerForeColorChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnRulerForeColorChanged(EventArgs e)
    {
      this.RaiseEvent(_eventRulerForeColorChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="RulerTickColorChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnRulerTickColorChanged(EventArgs e)
    {
      this.RaiseEvent(_eventRulerTickColorChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="RulerBorderColorChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnRulerBorderColorChanged(EventArgs e)
    {
      this.RaiseEvent(_eventRulerBorderColorChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="RulerCursorColorChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnRulerCursorColorChanged(EventArgs e)
    {
      this.RaiseEvent(_eventRulerCursorColorChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="RulerFontChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnRulerFontChanged(EventArgs e)
    {
      this.RaiseEvent(_eventRulerFontChanged, e);
    }

    /// <summary>
    /// Raises the <see cref="RulerDragStarting" /> event.
    /// </summary>
    /// <param name="e">A <see cref="RulerDragEventArgs" /> that contains the drag start data.</param>
    protected virtual void OnRulerDragStarting(RulerDragEventArgs e)
    {
      EventHandler<RulerDragEventArgs> handler = (EventHandler<RulerDragEventArgs>)this.Events[_eventRulerDragStarting];
      if (handler != null)
      {
        handler(this, e);
      }
    }

    /// <summary>
    /// Raises the <see cref="RulerDragging" /> event.
    /// </summary>
    /// <param name="e">A <see cref="RulerDragEventArgs" /> that contains the drag progress data.</param>
    protected virtual void OnRulerDragging(RulerDragEventArgs e)
    {
      EventHandler<RulerDragEventArgs> handler = (EventHandler<RulerDragEventArgs>)this.Events[_eventRulerDragging];
      if (handler != null)
      {
        handler(this, e);
      }
    }

    /// <summary>
    /// Raises the <see cref="RulerDragCompleted" /> event.
    /// </summary>
    /// <param name="e">A <see cref="RulerDragEventArgs" /> that contains the drag completion data.</param>
    protected virtual void OnRulerDragCompleted(RulerDragEventArgs e)
    {
      EventHandler<RulerDragEventArgs> handler = (EventHandler<RulerDragEventArgs>)this.Events[_eventRulerDragCompleted];
      if (handler != null)
      {
        handler(this, e);
      }
    }

    /// <summary>
    /// Raises the <see cref="RulerCornerClicked" /> event.
    /// </summary>
    /// <param name="e">A <see cref="CancelEventArgs" /> that allows cancelling the built-in unit menu.</param>
    protected virtual void OnRulerCornerClicked(CancelEventArgs e)
    {
      CancelEventHandler handler = (CancelEventHandler)this.Events[_eventRulerCornerClicked];
      if (handler != null)
      {
        handler(this, e);
      }
    }

    /// <summary>
    /// Raises the <see cref="OverlayPaint" /> event during <see cref="InnerImageBox" /> painting.
    /// </summary>
    /// <param name="e">A <see cref="PaintEventArgs" /> that contains the paint data.</param>
    protected virtual void OnPaintOverlay(PaintEventArgs e)
    {
      PaintEventHandler handler = (PaintEventHandler)this.Events[_eventOverlayPaint];
      if (handler != null)
      {
        handler(this, e);
      }
    }

    /// <summary>
    /// Intercepts mouse-down events on <see cref="HostImageBox" /> before built-in panning, selection, click-zoom, or focus acquisition occurs.
    /// </summary>
    /// <param name="e">A <see cref="MouseEventArgs" /> that contains the event data.</param>
    /// <returns><c>true</c> to suppress default <see cref="Cyotek.Windows.Forms.ImageBox" /> handling and its matching mouse-up; otherwise, <c>false</c>.</returns>
    protected virtual bool OnInnerMouseDown(MouseEventArgs e)
    {
      return false;
    }

    /// <summary>
    /// Intercepts mouse-move events on <see cref="HostImageBox" /> after ruler cursor indicators have already been updated.
    /// </summary>
    /// <param name="e">A <see cref="MouseEventArgs" /> that contains the event data.</param>
    /// <returns><c>true</c> to suppress default <see cref="Cyotek.Windows.Forms.ImageBox" /> handling; otherwise, <c>false</c>.</returns>
    protected virtual bool OnInnerMouseMove(MouseEventArgs e)
    {
      return false;
    }

    /// <summary>
    /// Intercepts mouse-up events on <see cref="HostImageBox" />.
    /// </summary>
    /// <param name="e">A <see cref="MouseEventArgs" /> that contains the event data.</param>
    /// <returns><c>true</c> to suppress default <see cref="Cyotek.Windows.Forms.ImageBox" /> handling; otherwise, <c>false</c>.</returns>
    protected virtual bool OnInnerMouseUp(MouseEventArgs e)
    {
      return false;
    }

    /// <summary>
    /// Called when <see cref="HostImageBox" /> loses mouse capture.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected virtual void OnInnerMouseCaptureChanged(EventArgs e)
    {
    }

    /// <summary>
    /// Allows derived classes to supply a custom cursor for a client location inside <see cref="HostImageBox" />.
    /// </summary>
    /// <param name="clientLocation">The pointer location in <see cref="InnerImageBox" /> client coordinates.</param>
    /// <returns>A custom <see cref="Cursor" />, or <c>null</c> to fall back to default cursor behavior.</returns>
    protected virtual Cursor GetInnerCursor(Point clientLocation)
    {
      return null;
    }

    /// <summary>
    /// Intercepts key-down events on <see cref="HostImageBox" />.
    /// </summary>
    /// <param name="e">A <see cref="KeyEventArgs" /> that contains the event data.</param>
    /// <returns><c>true</c> to mark <see cref="KeyEventArgs.Handled" /> and suppress default shortcut handling; otherwise, <c>false</c>.</returns>
    protected virtual bool OnInnerKeyDown(KeyEventArgs e)
    {
      return false;
    }

    #endregion

    #region Protected Overrides

    /// <summary>
    /// Releases managed and unmanaged resources used by the <see cref="ImageBox" /> control without disposing any externally assigned <see cref="RulerFont" />.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release both managed and unmanaged resources; <c>false</c> to release only unmanaged resources.</param>
    protected override void Dispose(bool disposing)
    {
      if (disposing)
      {
        this.UnbindEvents();

        if (_rulerUnitMenu != null)
        {
          this.DetachBuiltInMenu();
          _rulerUnitMenu.Opening -= this.RulerUnitMenu_Opening;
          _rulerUnitMenu.Dispose();
          _rulerUnitMenu = null;
        }
      }

      base.Dispose(disposing);

      if (disposing && _defaultRulerFont != null)
      {
        _defaultRulerFont.Dispose();
        _defaultRulerFont = null;
      }
    }

    /// <summary>
    /// Raises the <see cref="Control.HandleCreated" /> event and aligns child rulers with the created window.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected override void OnHandleCreated(EventArgs e)
    {
      base.OnHandleCreated(e);
      this.LayoutChildren();
      this.SyncRulersIfChanged(true);
    }

    /// <summary>
    /// Raises the <see cref="Control.FontChanged" /> event and refreshes the cached default ruler font when <see cref="RulerFont" /> is <c>null</c>.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected override void OnFontChanged(EventArgs e)
    {
      base.OnFontChanged(e);

      if (_rulerFont == null && _horizontalRuler != null)
      {
        Font oldFont = _defaultRulerFont;
        _defaultRulerFont = this.CreateDefaultRulerFont();
        this.ApplyRulerFont(_defaultRulerFont);

        if (oldFont != null)
        {
          oldFont.Dispose();
        }
      }
    }

    /// <summary>
    /// Raises the <see cref="Control.Layout" /> event and lays out the inner image box, rulers, and corner square.
    /// </summary>
    /// <param name="e">A <see cref="LayoutEventArgs" /> that contains the event data.</param>
    protected override void OnLayout(LayoutEventArgs e)
    {
      base.OnLayout(e);
      this.LayoutChildren();
    }

    /// <summary>
    /// Raises the <see cref="Control.Resize" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected override void OnResize(EventArgs e)
    {
      base.OnResize(e);
      this.LayoutChildren();
      this.SyncRulersIfChanged(false);
    }

    /// <summary>
    /// Raises the <see cref="Control.ClientSizeChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected override void OnClientSizeChanged(EventArgs e)
    {
      base.OnClientSizeChanged(e);
      this.LayoutChildren();
      this.SyncRulersIfChanged(false);
    }

    /// <summary>
    /// Raises the <see cref="Control.PaddingChanged" /> event.
    /// </summary>
    /// <param name="e">An <see cref="EventArgs" /> that contains the event data.</param>
    protected override void OnPaddingChanged(EventArgs e)
    {
      base.OnPaddingChanged(e);
      this.LayoutChildren();
      this.SyncRulersIfChanged(false);
    }

    #endregion

    #region Internal Dispatch Helpers

    internal void NotifyInnerOverscrollChanged()
    {
      this.SyncRulersIfChanged(false);
    }

    internal bool InvokeInnerMouseDown(MouseEventArgs e)
    {
      return this.OnInnerMouseDown(e);
    }

    internal bool InvokeInnerMouseMove(MouseEventArgs e)
    {
      return this.OnInnerMouseMove(e);
    }

    internal bool InvokeInnerMouseUp(MouseEventArgs e)
    {
      return this.OnInnerMouseUp(e);
    }

    internal void InvokeInnerMouseCaptureChanged(EventArgs e)
    {
      this.OnInnerMouseCaptureChanged(e);
    }

    internal Cursor InvokeGetInnerCursor(Point clientLocation)
    {
      return this.GetInnerCursor(clientLocation);
    }

    internal bool InvokeInnerKeyDown(KeyEventArgs e)
    {
      return this.OnInnerKeyDown(e);
    }

    internal void UpdateCursorIndicatorsFromInner(Point innerClientLocation)
    {
      if (!_showRulerCursor)
      {
        return;
      }

      if (_showHorizontalRuler)
      {
        _horizontalRuler.SetCursorPosition(_horizontalRuler.ActiveTrackStart + innerClientLocation.X);
      }

      if (_showVerticalRuler)
      {
        _verticalRuler.SetCursorPosition(_verticalRuler.ActiveTrackStart + innerClientLocation.Y);
      }
    }

    internal void HandleRulerHover(ImageBoxRuler ruler, Point rulerLocation)
    {
      if (!_showRulerCursor)
      {
        return;
      }

      if (ruler.Orientation == Orientation.Horizontal)
      {
        _horizontalRuler.SetCursorPosition(rulerLocation.X);
        _verticalRuler.SetCursorPosition(null);
      }
      else
      {
        _verticalRuler.SetCursorPosition(rulerLocation.Y);
        _horizontalRuler.SetCursorPosition(null);
      }
    }

    internal void HandleRulerMouseLeave(ImageBoxRuler ruler)
    {
      if (!_showRulerCursor)
      {
        return;
      }

      ruler.SetCursorPosition(null);
    }

    internal bool HandleRulerDragStarting(ImageBoxRuler ruler, Point rulerLocation)
    {
      RulerDragEventArgs args = this.CreateRulerDragEventArgs(ruler, rulerLocation, false);
      this.OnRulerDragStarting(args);
      if (args.Handled)
      {
        this.UpdateCursorIndicatorsFromInner(args.InnerClientLocation);
      }

      return args.Handled;
    }

    internal void HandleRulerDragging(ImageBoxRuler ruler, Point rulerLocation)
    {
      RulerDragEventArgs args = this.CreateRulerDragEventArgs(ruler, rulerLocation, false);
      this.UpdateCursorIndicatorsFromInner(args.InnerClientLocation);
      this.OnRulerDragging(args);
    }

    internal void HandleRulerDragCompleted(ImageBoxRuler ruler, Point rulerLocation, bool cancelled)
    {
      RulerDragEventArgs args = this.CreateRulerDragEventArgs(ruler, rulerLocation, cancelled);
      this.OnRulerDragCompleted(args);
    }

    internal void TriggerCornerClick()
    {
      this.CornerControl_CornerClicked(_cornerControl, EventArgs.Empty);
    }

    #endregion

    #region Layout & Synchronization

    private static void ValidateOrientation(Orientation orientation)
    {
      if (!Enum.IsDefined(typeof(Orientation), orientation))
      {
        throw new InvalidEnumArgumentException("orientation", (int)orientation, typeof(Orientation));
      }
    }

    private static Size SafeGetImageSize(Image image)
    {
      if (image == null)
      {
        return Size.Empty;
      }

      try
      {
        return image.Size;
      }
      catch (ArgumentException)
      {
        return Size.Empty;
      }
      catch (ObjectDisposedException)
      {
        return Size.Empty;
      }
      catch (ExternalException)
      {
        return Size.Empty;
      }
    }

    private void RaiseEvent(object key, EventArgs e)
    {
      EventHandler handler = (EventHandler)this.Events[key];
      if (handler != null)
      {
        handler(this, e);
      }
    }

    private void LayoutChildren()
    {
      if (_isLayingOut || this.IsDisposed || _innerImageBox == null)
      {
        return;
      }

      _isLayingOut = true;
      try
      {
        Rectangle client = this.ClientRectangle;
        int clientWidth = Math.Max(0, client.Width);
        int clientHeight = Math.Max(0, client.Height);

        int rulerW = _showVerticalRuler ? Math.Min(_rulerSize, clientWidth) : 0;
        int rulerH = _showHorizontalRuler ? Math.Min(_rulerSize, clientHeight) : 0;
        int innerWidth = Math.Max(0, clientWidth - rulerW);
        int innerHeight = Math.Max(0, clientHeight - rulerH);

        if (_innerImageBox.Dock != DockStyle.None)
        {
          _innerImageBox.Dock = DockStyle.None;
        }

        if (_innerImageBox.Anchor != (AnchorStyles.Top | AnchorStyles.Left))
        {
          _innerImageBox.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        }

        if (_innerImageBox.AutoSize)
        {
          _innerImageBox.AutoSize = false;
        }

        Rectangle innerBounds = new Rectangle(rulerW, rulerH, innerWidth, innerHeight);
        if (_innerImageBox.Bounds != innerBounds)
        {
          _innerImageBox.Bounds = innerBounds;
        }

        bool showCorner = _showHorizontalRuler && _showVerticalRuler;
        _cornerControl.Visible = showCorner;

        Rectangle cornerBounds = new Rectangle(0, 0, rulerW, rulerH);
        if (_cornerControl.Bounds != cornerBounds)
        {
          _cornerControl.Bounds = cornerBounds;
        }

        _horizontalRuler.Visible = _showHorizontalRuler;

        Rectangle horizontalBounds = new Rectangle(rulerW, 0, innerWidth, rulerH);
        if (_horizontalRuler.Bounds != horizontalBounds)
        {
          _horizontalRuler.Bounds = horizontalBounds;
        }

        _verticalRuler.Visible = _showVerticalRuler;

        Rectangle verticalBounds = new Rectangle(0, rulerH, rulerW, innerHeight);
        if (_verticalRuler.Bounds != verticalBounds)
        {
          _verticalRuler.Bounds = verticalBounds;
        }
      }
      finally
      {
        _isLayingOut = false;
      }
    }

    private Size GetCurrentViewSize()
    {
      if (_innerImageBox.VirtualMode)
      {
        return _innerImageBox.VirtualSize;
      }

      return SafeGetImageSize(_innerImageBox.Image);
    }

    private Point GetInnerClientOriginInHost()
    {
      if (this.IsHandleCreated && _innerImageBox.IsHandleCreated)
      {
        return this.PointToClient(_innerImageBox.PointToScreen(Point.Empty));
      }

      return _innerImageBox.Location;
    }

    private void ComputeCurrentAxisMappings(
      Rectangle viewport,
      Point autoScrollPosition,
      Size viewSize,
      ImageBoxSizeMode sizeMode,
      double zoomFactor,
      float dpiX,
      float dpiY,
      out RulerAxisMapping axisX,
      out RulerAxisMapping axisY)
    {
      Point overscrollOrigin;
      HostImageBox host = _innerImageBox as HostImageBox;
      if (host != null && host.TryGetOverscrollOrigin(out overscrollOrigin))
      {
        axisX = RulerCalculator.CreateAxisMapping(overscrollOrigin.X, zoomFactor, _rulerUnit, dpiX);
        axisY = RulerCalculator.CreateAxisMapping(overscrollOrigin.Y, zoomFactor, _rulerUnit, dpiY);
        return;
      }

      RulerCalculator.ComputeAxisMappings(viewport, autoScrollPosition, viewSize, sizeMode, zoomFactor, _rulerUnit, dpiX, dpiY, out axisX, out axisY);
    }

    internal void GetCurrentAxisMappings(out RulerAxisMapping axisX, out RulerAxisMapping axisY)
    {
      Rectangle viewport = _innerImageBox.GetImageViewPort();
      Point autoScrollPosition = _innerImageBox.AutoScrollPosition;
      Size viewSize = this.GetCurrentViewSize();
      ImageBoxSizeMode sizeMode = _innerImageBox.SizeMode;
      double zoomFactor = _innerImageBox.ZoomFactor;
      float dpiX = this.GetEffectiveRulerDpiX();
      float dpiY = this.GetEffectiveRulerDpiY();

      this.ComputeCurrentAxisMappings(viewport, autoScrollPosition, viewSize, sizeMode, zoomFactor, dpiX, dpiY, out axisX, out axisY);
    }

    private RulerAxisMapping GetCurrentAxisMapping(Orientation orientation)
    {
      RulerAxisMapping axisX;
      RulerAxisMapping axisY;
      this.GetCurrentAxisMappings(out axisX, out axisY);

      return orientation == Orientation.Horizontal ? axisX : axisY;
    }

    private void SyncRulersIfChanged(bool force)
    {
      if (this.IsDisposed || _innerImageBox == null || _innerImageBox.IsDisposed)
      {
        return;
      }

      if (!_showHorizontalRuler && !_showVerticalRuler)
      {
        _hasLastSyncSnapshot = false;
        return;
      }

      Rectangle viewport = _innerImageBox.GetImageViewPort();
      Point autoScrollPosition = _innerImageBox.AutoScrollPosition;
      Size innerClientSize = _innerImageBox.ClientSize;
      Point innerOriginInHost = this.GetInnerClientOriginInHost();
      Size viewSize = this.GetCurrentViewSize();
      ImageBoxSizeMode sizeMode = _innerImageBox.SizeMode;
      int zoom = _innerImageBox.Zoom;
      float dpiX = this.GetEffectiveRulerDpiX();
      float dpiY = this.GetEffectiveRulerDpiY();
      Point overscrollOrigin = Point.Empty;
      HostImageBox host = _innerImageBox as HostImageBox;
      bool hasOverscrollOrigin = host != null && host.TryGetOverscrollOrigin(out overscrollOrigin);

      RulerSyncSnapshot snapshot = new RulerSyncSnapshot(
        viewport,
        autoScrollPosition,
        innerClientSize,
        innerOriginInHost,
        viewSize,
        sizeMode,
        zoom,
        dpiX,
        dpiY,
        _rulerUnit,
        _showHorizontalRuler,
        _showVerticalRuler,
        _horizontalRuler.Left,
        _verticalRuler.Top,
        hasOverscrollOrigin,
        overscrollOrigin);

      if (!force && _hasLastSyncSnapshot && _lastSyncSnapshot.Equals(snapshot))
      {
        return;
      }

      _lastSyncSnapshot = snapshot;
      _hasLastSyncSnapshot = true;

      RulerAxisMapping axisX;
      RulerAxisMapping axisY;
      this.ComputeCurrentAxisMappings(
        viewport,
        autoScrollPosition,
        viewSize,
        sizeMode,
        _innerImageBox.ZoomFactor,
        dpiX,
        dpiY,
        out axisX,
        out axisY);

      if (_showHorizontalRuler)
      {
        int activeStartX = innerOriginInHost.X - _horizontalRuler.Left;
        int activeLengthX = Math.Max(0, innerClientSize.Width);
        double originInRulerX = activeStartX + axisX.OriginInClient;
        _horizontalRuler.UpdateMapping(activeStartX, activeLengthX, originInRulerX, axisX.ScreenPixelsPerUnit, axisX.IsValid, _rulerUnit);
      }

      if (_showVerticalRuler)
      {
        int activeStartY = innerOriginInHost.Y - _verticalRuler.Top;
        int activeLengthY = Math.Max(0, innerClientSize.Height);
        double originInRulerY = activeStartY + axisY.OriginInClient;
        _verticalRuler.UpdateMapping(activeStartY, activeLengthY, originInRulerY, axisY.ScreenPixelsPerUnit, axisY.IsValid, _rulerUnit);
      }
    }

    private void ClearCursorIndicators()
    {
      _horizontalRuler.SetCursorPosition(null);
      _verticalRuler.SetCursorPosition(null);
    }

    private RulerDragEventArgs CreateRulerDragEventArgs(ImageBoxRuler ruler, Point rulerLocation, bool cancelled)
    {
      Point innerClientLocation;
      if (ruler.IsHandleCreated && _innerImageBox.IsHandleCreated)
      {
        Point screenPoint = ruler.PointToScreen(rulerLocation);
        innerClientLocation = _innerImageBox.PointToClient(screenPoint);
      }
      else
      {
        Point hostPoint = new Point(ruler.Left + rulerLocation.X, ruler.Top + rulerLocation.Y);
        Point innerOrigin = this.GetInnerClientOriginInHost();
        innerClientLocation = new Point(hostPoint.X - innerOrigin.X, hostPoint.Y - innerOrigin.Y);
      }

      bool isInsideInnerClient = _innerImageBox.ClientRectangle.Contains(innerClientLocation);
      Orientation dragAxis = ruler.Orientation == Orientation.Horizontal ? Orientation.Vertical : Orientation.Horizontal;
      double dragClientCoordinate = dragAxis == Orientation.Horizontal ? innerClientLocation.X : innerClientLocation.Y;
      double imageCoordinate = this.InnerClientToImage(dragAxis, dragClientCoordinate);
      double unitCoordinate = double.IsNaN(imageCoordinate) ? double.NaN : this.ImageToUnit(dragAxis, imageCoordinate);

      return new RulerDragEventArgs(
        ruler.Orientation,
        rulerLocation,
        innerClientLocation,
        isInsideInnerClient,
        imageCoordinate,
        unitCoordinate,
        cancelled);
    }

    #endregion

    #region Appearance, Font & Context Menu

    private void ApplyRulerAppearance()
    {
      _horizontalRuler.BackColor = _rulerBackColor;
      _verticalRuler.BackColor = _rulerBackColor;
      _cornerControl.BackColor = _rulerBackColor;

      _horizontalRuler.ForeColor = _rulerForeColor;
      _verticalRuler.ForeColor = _rulerForeColor;
      _cornerControl.ForeColor = _rulerForeColor;

      _horizontalRuler.TickColor = _rulerTickColor;
      _verticalRuler.TickColor = _rulerTickColor;

      _horizontalRuler.BorderColor = _rulerBorderColor;
      _verticalRuler.BorderColor = _rulerBorderColor;
      _cornerControl.BorderColor = _rulerBorderColor;

      _horizontalRuler.CursorColor = _rulerCursorColor;
      _verticalRuler.CursorColor = _rulerCursorColor;

      this.ApplyRulerFont(this.GetEffectiveRulerFont());
    }

    private void ApplyRulerFont(Font font)
    {
      _horizontalRuler.Font = font;
      _verticalRuler.Font = font;
      _cornerControl.Font = font;
    }

    private Font GetEffectiveRulerFont()
    {
      if (_rulerFont != null)
      {
        return _rulerFont;
      }

      if (_defaultRulerFont == null)
      {
        _defaultRulerFont = this.CreateDefaultRulerFont();
      }

      return _defaultRulerFont;
    }

    private Font CreateDefaultRulerFont()
    {
      Font baseFont = this.Font ?? Control.DefaultFont;
      FontFamily family = baseFont.FontFamily;
      FontStyle style = FontStyle.Regular;

      if (!family.IsStyleAvailable(style))
      {
        if (family.IsStyleAvailable(baseFont.Style))
        {
          style = baseFont.Style;
        }
        else
        {
          family = Control.DefaultFont.FontFamily;
        }
      }

      return new Font(family, 7.5F, style, GraphicsUnit.Point);
    }

    private ContextMenuStrip GetOrCreateRulerUnitMenu()
    {
      if (_rulerUnitMenu == null)
      {
        _rulerUnitMenu = new ContextMenuStrip();
        _rulerUnitMenu.Opening += this.RulerUnitMenu_Opening;

        RulerUnit[] units = new RulerUnit[]
        {
          RulerUnit.Pixel,
          RulerUnit.Millimeter,
          RulerUnit.Centimeter,
          RulerUnit.Inch,
          RulerUnit.Point
        };

        for (int i = 0; i < units.Length; i++)
        {
          RulerUnit unit = units[i];
          ToolStripMenuItem item = new ToolStripMenuItem(RulerCalculator.GetUnitAbbreviation(unit));
          item.Tag = unit;
          item.Click += this.RulerUnitMenuItem_Click;
          _rulerUnitMenu.Items.Add(item);
        }

        this.UpdateRulerUnitMenuChecks();
      }

      return _rulerUnitMenu;
    }

    private void SyncRulerUnitMenu()
    {
      if (!_allowRulerUnitMenu)
      {
        if (_rulerUnitMenu != null)
        {
          if (_rulerUnitMenu.Visible)
          {
            _rulerUnitMenu.Close();
          }

          this.DetachBuiltInMenu();
        }

        return;
      }

      if (_showHorizontalRuler || _showVerticalRuler || _rulerUnitMenu != null)
      {
        ContextMenuStrip menu = this.GetOrCreateRulerUnitMenu();
        if (_horizontalRuler.ContextMenuStrip == null)
        {
          _horizontalRuler.ContextMenuStrip = menu;
        }

        if (_verticalRuler.ContextMenuStrip == null)
        {
          _verticalRuler.ContextMenuStrip = menu;
        }

        if (_cornerControl.ContextMenuStrip == null)
        {
          _cornerControl.ContextMenuStrip = menu;
        }
      }
    }

    private void DetachBuiltInMenu()
    {
      if (_rulerUnitMenu == null)
      {
        return;
      }

      if (object.ReferenceEquals(_horizontalRuler.ContextMenuStrip, _rulerUnitMenu))
      {
        _horizontalRuler.ContextMenuStrip = null;
      }

      if (object.ReferenceEquals(_verticalRuler.ContextMenuStrip, _rulerUnitMenu))
      {
        _verticalRuler.ContextMenuStrip = null;
      }

      if (object.ReferenceEquals(_cornerControl.ContextMenuStrip, _rulerUnitMenu))
      {
        _cornerControl.ContextMenuStrip = null;
      }
    }

    private void UpdateRulerUnitMenuChecks()
    {
      if (_rulerUnitMenu == null)
      {
        return;
      }

      for (int i = 0; i < _rulerUnitMenu.Items.Count; i++)
      {
        ToolStripMenuItem item = _rulerUnitMenu.Items[i] as ToolStripMenuItem;
        if (item != null && item.Tag is RulerUnit)
        {
          item.Checked = (RulerUnit)item.Tag == _rulerUnit;
        }
      }
    }

    private void RulerUnitMenu_Opening(object sender, CancelEventArgs e)
    {
      if (!_allowRulerUnitMenu)
      {
        e.Cancel = true;
        return;
      }

      this.UpdateRulerUnitMenuChecks();
    }

    private void RulerUnitMenuItem_Click(object sender, EventArgs e)
    {
      ToolStripMenuItem item = sender as ToolStripMenuItem;
      if (item != null && item.Tag is RulerUnit)
      {
        this.RulerUnit = (RulerUnit)item.Tag;
      }
    }

    #endregion

    #region Event Binding

    private void BindEvents()
    {
      if (_eventsBound)
      {
        return;
      }

      _innerImageBox.ZoomChanged += this.InnerImageBox_StateChanged;
      _innerImageBox.Scroll += this.InnerImageBox_Scroll;
      _innerImageBox.AutoScrollPositionChanged += this.InnerImageBox_StateChanged;
      _innerImageBox.AutoScrollMinSizeChanged += this.InnerImageBox_StateChanged;
      _innerImageBox.AutoScrollChanged += this.InnerImageBox_StateChanged;
      _innerImageBox.ImageChanged += this.InnerImageBox_StateChanged;
      _innerImageBox.SizeModeChanged += this.InnerImageBox_StateChanged;
      _innerImageBox.AutoCenterChanged += this.InnerImageBox_StateChanged;
      _innerImageBox.VirtualModeChanged += this.InnerImageBox_StateChanged;
      _innerImageBox.VirtualSizeChanged += this.InnerImageBox_StateChanged;
      _innerImageBox.ImageBorderStyleChanged += this.InnerImageBox_StateChanged;
      _innerImageBox.DropShadowSizeChanged += this.InnerImageBox_StateChanged;
      _innerImageBox.BorderStyleChanged += this.InnerImageBox_ClientSizeOrBorderChanged;
      _innerImageBox.PaddingChanged += this.InnerImageBox_StateChanged;
      _innerImageBox.ClientSizeChanged += this.InnerImageBox_ClientSizeOrBorderChanged;
      _innerImageBox.Resize += this.InnerImageBox_StateChanged;
      _innerImageBox.HandleCreated += this.InnerImageBox_ClientSizeOrBorderChanged;
      _innerImageBox.Paint += this.InnerImageBox_Paint;
      _innerImageBox.MouseLeave += this.InnerImageBox_MouseLeave;

      if (_usesFallbackInnerMouseMove)
      {
        _innerImageBox.MouseMove += this.InnerImageBox_MouseMove;
      }

      _cornerControl.CornerClicked += this.CornerControl_CornerClicked;
      _cornerControl.MouseEnter += this.CornerControl_MouseEnterOrMove;
      _cornerControl.MouseMove += this.CornerControl_MouseEnterOrMove;

      _eventsBound = true;
    }

    private void UnbindEvents()
    {
      if (!_eventsBound)
      {
        return;
      }

      _innerImageBox.ZoomChanged -= this.InnerImageBox_StateChanged;
      _innerImageBox.Scroll -= this.InnerImageBox_Scroll;
      _innerImageBox.AutoScrollPositionChanged -= this.InnerImageBox_StateChanged;
      _innerImageBox.AutoScrollMinSizeChanged -= this.InnerImageBox_StateChanged;
      _innerImageBox.AutoScrollChanged -= this.InnerImageBox_StateChanged;
      _innerImageBox.ImageChanged -= this.InnerImageBox_StateChanged;
      _innerImageBox.SizeModeChanged -= this.InnerImageBox_StateChanged;
      _innerImageBox.AutoCenterChanged -= this.InnerImageBox_StateChanged;
      _innerImageBox.VirtualModeChanged -= this.InnerImageBox_StateChanged;
      _innerImageBox.VirtualSizeChanged -= this.InnerImageBox_StateChanged;
      _innerImageBox.ImageBorderStyleChanged -= this.InnerImageBox_StateChanged;
      _innerImageBox.DropShadowSizeChanged -= this.InnerImageBox_StateChanged;
      _innerImageBox.BorderStyleChanged -= this.InnerImageBox_ClientSizeOrBorderChanged;
      _innerImageBox.PaddingChanged -= this.InnerImageBox_StateChanged;
      _innerImageBox.ClientSizeChanged -= this.InnerImageBox_ClientSizeOrBorderChanged;
      _innerImageBox.Resize -= this.InnerImageBox_StateChanged;
      _innerImageBox.HandleCreated -= this.InnerImageBox_ClientSizeOrBorderChanged;
      _innerImageBox.Paint -= this.InnerImageBox_Paint;
      _innerImageBox.MouseLeave -= this.InnerImageBox_MouseLeave;

      if (_usesFallbackInnerMouseMove)
      {
        _innerImageBox.MouseMove -= this.InnerImageBox_MouseMove;
      }

      _cornerControl.CornerClicked -= this.CornerControl_CornerClicked;
      _cornerControl.MouseEnter -= this.CornerControl_MouseEnterOrMove;
      _cornerControl.MouseMove -= this.CornerControl_MouseEnterOrMove;

      _eventsBound = false;
    }

    private void InnerImageBox_StateChanged(object sender, EventArgs e)
    {
      this.SyncRulersIfChanged(false);
    }

    private void InnerImageBox_Scroll(object sender, ScrollEventArgs e)
    {
      this.SyncRulersIfChanged(false);
    }

    private void InnerImageBox_ClientSizeOrBorderChanged(object sender, EventArgs e)
    {
      this.LayoutChildren();
      this.SyncRulersIfChanged(false);
    }

    private void InnerImageBox_Paint(object sender, PaintEventArgs e)
    {
      this.SyncRulersIfChanged(false);
      this.OnPaintOverlay(e);
    }

    private void InnerImageBox_MouseMove(object sender, MouseEventArgs e)
    {
      this.UpdateCursorIndicatorsFromInner(e.Location);
    }

    private void InnerImageBox_MouseLeave(object sender, EventArgs e)
    {
      this.ClearCursorIndicators();
    }

    private void CornerControl_MouseEnterOrMove(object sender, EventArgs e)
    {
      this.ClearCursorIndicators();
    }

    private void CornerControl_CornerClicked(object sender, EventArgs e)
    {
      CancelEventArgs args = new CancelEventArgs(false);
      this.OnRulerCornerClicked(args);

      if (!args.Cancel && _allowRulerUnitMenu)
      {
        ContextMenuStrip menu = this.GetOrCreateRulerUnitMenu();
        menu.Show(_cornerControl, new Point(0, _cornerControl.Height));
      }
    }

    #endregion

    private struct RulerSyncSnapshot : IEquatable<RulerSyncSnapshot>
    {
      private readonly Rectangle _imageViewPort;

      private readonly Point _autoScrollPosition;

      private readonly Size _innerClientSize;

      private readonly Point _innerClientOriginInHost;

      private readonly Size _viewSize;

      private readonly ImageBoxSizeMode _sizeMode;

      private readonly int _zoom;

      private readonly float _dpiX;

      private readonly float _dpiY;

      private readonly RulerUnit _rulerUnit;

      private readonly bool _showHorizontalRuler;

      private readonly bool _showVerticalRuler;

      private readonly int _horizontalRulerLeft;

      private readonly int _verticalRulerTop;

      private readonly bool _hasOverscrollOrigin;

      private readonly Point _overscrollOrigin;

      public RulerSyncSnapshot(
        Rectangle imageViewPort,
        Point autoScrollPosition,
        Size innerClientSize,
        Point innerClientOriginInHost,
        Size viewSize,
        ImageBoxSizeMode sizeMode,
        int zoom,
        float dpiX,
        float dpiY,
        RulerUnit rulerUnit,
        bool showHorizontalRuler,
        bool showVerticalRuler,
        int horizontalRulerLeft,
        int verticalRulerTop,
        bool hasOverscrollOrigin,
        Point overscrollOrigin)
      {
        _imageViewPort = imageViewPort;
        _autoScrollPosition = autoScrollPosition;
        _innerClientSize = innerClientSize;
        _innerClientOriginInHost = innerClientOriginInHost;
        _viewSize = viewSize;
        _sizeMode = sizeMode;
        _zoom = zoom;
        _dpiX = dpiX;
        _dpiY = dpiY;
        _rulerUnit = rulerUnit;
        _showHorizontalRuler = showHorizontalRuler;
        _showVerticalRuler = showVerticalRuler;
        _horizontalRulerLeft = horizontalRulerLeft;
        _verticalRulerTop = verticalRulerTop;
        _hasOverscrollOrigin = hasOverscrollOrigin;
        _overscrollOrigin = overscrollOrigin;
      }

      public bool Equals(RulerSyncSnapshot other)
      {
        return _imageViewPort == other._imageViewPort
          && _autoScrollPosition == other._autoScrollPosition
          && _innerClientSize == other._innerClientSize
          && _innerClientOriginInHost == other._innerClientOriginInHost
          && _viewSize == other._viewSize
          && _sizeMode == other._sizeMode
          && _zoom == other._zoom
          && _dpiX.Equals(other._dpiX)
          && _dpiY.Equals(other._dpiY)
          && _rulerUnit == other._rulerUnit
          && _showHorizontalRuler == other._showHorizontalRuler
          && _showVerticalRuler == other._showVerticalRuler
          && _horizontalRulerLeft == other._horizontalRulerLeft
          && _verticalRulerTop == other._verticalRulerTop
          && _hasOverscrollOrigin == other._hasOverscrollOrigin
          && _overscrollOrigin == other._overscrollOrigin;
      }

      public override bool Equals(object obj)
      {
        return obj is RulerSyncSnapshot && this.Equals((RulerSyncSnapshot)obj);
      }

      public override int GetHashCode()
      {
        unchecked
        {
          int hash = _imageViewPort.GetHashCode();
          hash = (hash * 397) ^ _autoScrollPosition.GetHashCode();
          hash = (hash * 397) ^ _innerClientSize.GetHashCode();
          hash = (hash * 397) ^ _innerClientOriginInHost.GetHashCode();
          hash = (hash * 397) ^ _viewSize.GetHashCode();
          hash = (hash * 397) ^ (int)_sizeMode;
          hash = (hash * 397) ^ _zoom;
          hash = (hash * 397) ^ _dpiX.GetHashCode();
          hash = (hash * 397) ^ _dpiY.GetHashCode();
          hash = (hash * 397) ^ (int)_rulerUnit;
          hash = (hash * 397) ^ (_showHorizontalRuler ? 1 : 0);
          hash = (hash * 397) ^ (_showVerticalRuler ? 2 : 0);
          hash = (hash * 397) ^ _horizontalRulerLeft;
          hash = (hash * 397) ^ _verticalRulerTop;
          hash = (hash * 397) ^ (_hasOverscrollOrigin ? 4 : 0);
          hash = (hash * 397) ^ _overscrollOrigin.GetHashCode();
          return hash;
        }
      }
    }
  }
}
