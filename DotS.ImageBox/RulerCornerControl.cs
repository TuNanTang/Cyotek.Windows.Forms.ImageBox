using System;
using System.Drawing;
using System.Drawing.Text;
using System.Windows.Forms;

namespace DotS
{
  /// <summary>
  /// Internal top-left intersection square control displaying the active ruler unit abbreviation.
  /// </summary>
  internal sealed class RulerCornerControl : Control
  {
    private string _unitText;

    private Color _borderColor;

    private SolidBrush _backBrush;

    private SolidBrush _foreBrush;

    private Pen _borderPen;

    private StringFormat _textFormat;

    public RulerCornerControl()
    {
      _unitText = "px";
      _borderColor = SystemColors.ControlDark;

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

    public event EventHandler CornerClicked;

    public string UnitText
    {
      get { return _unitText; }
      set
      {
        string normalized = value ?? string.Empty;
        if (!string.Equals(_unitText, normalized, StringComparison.Ordinal))
        {
          _unitText = normalized;
          this.Invalidate();
        }
      }
    }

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

    protected override void Dispose(bool disposing)
    {
      if (disposing)
      {
        DisposeObject(ref _backBrush);
        DisposeObject(ref _foreBrush);
        DisposeObject(ref _borderPen);
        DisposeObject(ref _textFormat);
      }

      base.Dispose(disposing);
    }

    protected override void OnBackColorChanged(EventArgs e)
    {
      DisposeObject(ref _backBrush);
      base.OnBackColorChanged(e);
    }

    protected override void OnForeColorChanged(EventArgs e)
    {
      DisposeObject(ref _foreBrush);
      base.OnForeColorChanged(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
      if (e.Button == MouseButtons.Left)
      {
        EventHandler handler = this.CornerClicked;
        if (handler != null)
        {
          handler(this, EventArgs.Empty);
        }
      }

      base.OnMouseDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
      Size clientSize = this.ClientSize;
      if (clientSize.Width <= 0 || clientSize.Height <= 0)
      {
        return;
      }

      Graphics g = e.Graphics;
      g.FillRectangle(this.GetBackBrush(), new Rectangle(Point.Empty, clientSize));

      Pen borderPen = this.GetBorderPen();
      int right = clientSize.Width - 1;
      int bottom = clientSize.Height - 1;
      g.DrawLine(borderPen, right, 0, right, bottom);
      g.DrawLine(borderPen, 0, bottom, right, bottom);

      if (!string.IsNullOrEmpty(_unitText) && right > 0 && bottom > 0)
      {
        TextRenderingHint previousHint = g.TextRenderingHint;
        try
        {
          g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
          Font font = this.Font ?? Control.DefaultFont;
          g.DrawString(_unitText, font, this.GetForeBrush(), new RectangleF(0F, 0F, right, bottom), this.GetTextFormat());
        }
        finally
        {
          g.TextRenderingHint = previousHint;
        }
      }

      base.OnPaint(e);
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

    private Pen GetBorderPen()
    {
      if (_borderPen == null)
      {
        _borderPen = new Pen(_borderColor, 1F);
      }

      return _borderPen;
    }

    private StringFormat GetTextFormat()
    {
      if (_textFormat == null)
      {
        _textFormat = (StringFormat)StringFormat.GenericTypographic.Clone();
        _textFormat.Alignment = StringAlignment.Center;
        _textFormat.LineAlignment = StringAlignment.Center;
        _textFormat.FormatFlags = StringFormatFlags.NoWrap;
        _textFormat.Trimming = StringTrimming.None;
      }

      return _textFormat;
    }
  }
}
