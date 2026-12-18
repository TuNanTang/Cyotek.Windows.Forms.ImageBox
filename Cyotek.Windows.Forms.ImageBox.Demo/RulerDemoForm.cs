using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using Cyotek.Windows.Forms.Demo.Properties;

namespace Cyotek.Windows.Forms.Demo
{
  internal partial class RulerDemoForm : BaseForm
  {
    private const string ImageFileFilter = "All Supported Images (*.bmp;*.dib;*.rle;*.gif;*.jpg;*.jpeg;*.png;*.tif;*.tiff)|*.bmp;*.dib;*.rle;*.gif;*.jpg;*.jpeg;*.png;*.tif;*.tiff|Bitmaps (*.bmp;*.dib;*.rle)|*.bmp;*.dib;*.rle|Graphics Interchange Format (*.gif)|*.gif|Joint Photographic Experts (*.jpg;*.jpeg)|*.jpg;*.jpeg|Portable Network Graphics (*.png)|*.png|Tagged Image File Format (*.tif;*.tiff)|*.tif;*.tiff|All Files (*.*)|*.*";

    private bool _isUpdatingControls;

    private bool _hasPreviewGuide;

    private Orientation _previewGuideOrientation;

    private int _previewGuideClientCoord;

    private Image _sampleImage;

    private DotS.TiledImageController _tiledController;

    public RulerDemoForm()
    {
      this.InitializeComponent();
      this.InitializeDemoState();
    }

    private void InitializeDemoState()
    {
      _isUpdatingControls = true;
      try
      {
        this.unitComboBox.DataSource = Enum.GetValues(typeof(DotS.RulerUnit));
        this.sizeModeComboBox.DataSource = Enum.GetValues(typeof(ImageBoxSizeMode));
        this.outerBorderComboBox.DataSource = Enum.GetValues(typeof(BorderStyle));
        this.innerBorderComboBox.DataSource = Enum.GetValues(typeof(BorderStyle));
        this.propertyTargetComboBox.SelectedIndex = 0;

        this.rulerImageBox.ShowHorizontalRuler = true;
        this.rulerImageBox.ShowVerticalRuler = true;
        this.rulerImageBox.RulerUnit = DotS.RulerUnit.Pixel;
        this.rulerImageBox.AllowOverscroll = true;
        this.rulerImageBox.OverscrollMinimumVisible = 32;
        this.rulerImageBox.InnerImageBox.ZoomLevels = DotS.TiledImageController.CreateExtendedZoomLevels();
        _tiledController = new DotS.TiledImageController(this.rulerImageBox);
        _tiledController.BuildProgressChanged += this.TiledController_BuildProgressChanged;
        _tiledController.StateChanged += this.TiledController_StateChanged;
        _sampleImage = Resources.Sample;
        this.rulerImageBox.InnerImageBox.Image = _sampleImage;
        this.rulerImageBox.InnerImageBox.ContextMenuStrip = this.hostImageContextMenu;
      }
      finally
      {
        _isUpdatingControls = false;
      }

      this.rulerImageBox.AllowOverscrollChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.OverscrollMinimumVisibleChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.RulerUnitChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.ShowHorizontalRulerChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.ShowVerticalRulerChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.ShowRulerCursorChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.AllowRulerUnitMenuChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.RulerDpiXChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.RulerDpiYChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.RulerSizeChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.BorderStyleChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.InnerImageBox.ImageChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.InnerImageBox.ZoomChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.InnerImageBox.SizeModeChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.InnerImageBox.AutoCenterChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.InnerImageBox.VirtualModeChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.InnerImageBox.BorderStyleChanged += this.RulerImageBox_StateChanged;
      this.rulerImageBox.InnerImageBox.Scroll += this.InnerImageBox_ScrollOrPositionChanged;
      this.rulerImageBox.InnerImageBox.AutoScrollPositionChanged += this.InnerImageBox_ScrollOrPositionChanged;
      this.rulerImageBox.InnerImageBox.Resize += this.InnerImageBox_ScrollOrPositionChanged;
      this.rulerImageBox.InnerImageBox.MouseMove += this.InnerImageBox_MouseMove;
      this.rulerImageBox.InnerImageBox.MouseLeave += this.InnerImageBox_MouseLeave;
      this.rulerImageBox.InnerImageBox.VirtualDraw += this.InnerImageBox_VirtualDraw;
      this.rulerImageBox.RulerDragStarting += this.RulerImageBox_RulerDragStarting;
      this.rulerImageBox.RulerDragging += this.RulerImageBox_RulerDragging;
      this.rulerImageBox.RulerDragCompleted += this.RulerImageBox_RulerDragCompleted;
      this.rulerImageBox.OverlayPaint += this.RulerImageBox_OverlayPaint;

      this.SyncControlsFromImageBox();
      this.UpdateStatusBar(null);
    }

    private static string GetUnitSuffix(DotS.RulerUnit unit)
    {
      switch (unit)
      {
        case DotS.RulerUnit.Pixel:
          return "px";
        case DotS.RulerUnit.Millimeter:
          return "mm";
        case DotS.RulerUnit.Centimeter:
          return "cm";
        case DotS.RulerUnit.Inch:
          return "in";
        case DotS.RulerUnit.Point:
          return "pt";
        default:
          return string.Empty;
      }
    }

    private void SyncControlsFromImageBox()
    {
      if (_isUpdatingControls)
      {
        return;
      }

      _isUpdatingControls = true;
      try
      {
        this.showHorizontalCheckBox.Checked = this.rulerImageBox.ShowHorizontalRuler;
        this.showVerticalCheckBox.Checked = this.rulerImageBox.ShowVerticalRuler;
        this.showCursorCheckBox.Checked = this.rulerImageBox.ShowRulerCursor;
        this.allowUnitMenuCheckBox.Checked = this.rulerImageBox.AllowRulerUnitMenu;
        this.autoCenterCheckBox.Checked = this.rulerImageBox.InnerImageBox.AutoCenter;
        bool isTiled = _tiledController != null && _tiledController.IsTiledMode;
        this.virtualModeCheckBox.Enabled = !isTiled;
        this.virtualModeCheckBox.Checked = this.rulerImageBox.InnerImageBox.VirtualMode;
        this.allowOverscrollCheckBox.Checked = this.rulerImageBox.AllowOverscroll;
        this.unitComboBox.SelectedItem = this.rulerImageBox.RulerUnit;
        this.sizeModeComboBox.SelectedItem = this.rulerImageBox.InnerImageBox.SizeMode;
        this.outerBorderComboBox.SelectedItem = this.rulerImageBox.BorderStyle;
        this.innerBorderComboBox.SelectedItem = this.rulerImageBox.InnerImageBox.BorderStyle;
        this.dpiXNumericUpDown.Value = ClampDecimal((decimal)this.rulerImageBox.RulerDpiX, this.dpiXNumericUpDown.Minimum, this.dpiXNumericUpDown.Maximum);
        this.dpiYNumericUpDown.Value = ClampDecimal((decimal)this.rulerImageBox.RulerDpiY, this.dpiYNumericUpDown.Minimum, this.dpiYNumericUpDown.Maximum);
        this.rulerSizeNumericUpDown.Value = ClampDecimal(this.rulerImageBox.RulerSize, this.rulerSizeNumericUpDown.Minimum, this.rulerSizeNumericUpDown.Maximum);
        this.overscrollMinVisibleNumericUpDown.Value = ClampDecimal(this.rulerImageBox.OverscrollMinimumVisible, this.overscrollMinVisibleNumericUpDown.Minimum, this.overscrollMinVisibleNumericUpDown.Maximum);
        this.zoomNumericUpDown.Value = ClampDecimal(this.rulerImageBox.InnerImageBox.Zoom, this.zoomNumericUpDown.Minimum, this.zoomNumericUpDown.Maximum);
      }
      finally
      {
        _isUpdatingControls = false;
      }
    }

    private static decimal ClampDecimal(decimal value, decimal min, decimal max)
    {
      if (value < min)
      {
        return min;
      }

      if (value > max)
      {
        return max;
      }

      return value;
    }

    private void UpdateOriginStatus()
    {
      Point origin = this.rulerImageBox.GetImageOrigin();
      this.originStatusLabel.Text = string.Format(CultureInfo.InvariantCulture, "Origin: ({0}, {1})", origin.X, origin.Y);
    }

    private void UpdateStatusBar(Point? innerClientLocation)
    {
      string suffix = GetUnitSuffix(this.rulerImageBox.RulerUnit);
      this.zoomStatusLabel.Text = string.Format(CultureInfo.InvariantCulture, "Zoom: {0}%", this.rulerImageBox.InnerImageBox.Zoom);
      this.dpiStatusLabel.Text = string.Format(CultureInfo.InvariantCulture, "DPI: {0:0.##} x {1:0.##}", this.rulerImageBox.GetEffectiveRulerDpiX(), this.rulerImageBox.GetEffectiveRulerDpiY());
      this.unitStatusLabel.Text = "Unit: " + suffix;
      this.UpdateOriginStatus();

      if (innerClientLocation.HasValue)
      {
        double imgX = this.rulerImageBox.InnerClientToImage(Orientation.Horizontal, innerClientLocation.Value.X);
        double imgY = this.rulerImageBox.InnerClientToImage(Orientation.Vertical, innerClientLocation.Value.Y);
        double unitX = this.rulerImageBox.ImageToUnit(Orientation.Horizontal, imgX);
        double unitY = this.rulerImageBox.ImageToUnit(Orientation.Vertical, imgY);

        if (!double.IsNaN(imgX) && !double.IsNaN(imgY))
        {
          this.positionStatusLabel.Text = string.Format(
            CultureInfo.InvariantCulture,
            "Img: ({0:0.##}, {1:0.##}) px | ({2:0.###}, {3:0.###}) {4}",
            imgX,
            imgY,
            unitX,
            unitY,
            suffix);
          return;
        }
      }

      this.positionStatusLabel.Text = "Cursor: -";
    }

    private void ClearPreviewGuide()
    {
      if (_hasPreviewGuide)
      {
        int oldCoord = _previewGuideClientCoord;
        Orientation oldOrientation = _previewGuideOrientation;
        _hasPreviewGuide = false;
        this.rulerImageBox.InvalidateInnerStrip(oldOrientation, oldCoord, 3);
      }
    }

    private void QuickControl_Changed(object sender, EventArgs e)
    {
      if (_isUpdatingControls)
      {
        return;
      }

      _isUpdatingControls = true;
      try
      {
        this.rulerImageBox.ShowHorizontalRuler = this.showHorizontalCheckBox.Checked;
        this.rulerImageBox.ShowVerticalRuler = this.showVerticalCheckBox.Checked;
        this.rulerImageBox.ShowRulerCursor = this.showCursorCheckBox.Checked;
        this.rulerImageBox.AllowRulerUnitMenu = this.allowUnitMenuCheckBox.Checked;
        this.rulerImageBox.AllowOverscroll = this.allowOverscrollCheckBox.Checked;
        this.rulerImageBox.InnerImageBox.AutoCenter = this.autoCenterCheckBox.Checked;

        if (_tiledController == null || !_tiledController.IsTiledMode)
        {
          bool virtualMode = this.virtualModeCheckBox.Checked;
          if (virtualMode && this.rulerImageBox.InnerImageBox.VirtualSize.IsEmpty)
          {
            this.rulerImageBox.InnerImageBox.VirtualSize = new Size(1000, 800);
          }

          this.rulerImageBox.InnerImageBox.VirtualMode = virtualMode;
        }

        if (this.unitComboBox.SelectedItem is DotS.RulerUnit)
        {
          this.rulerImageBox.RulerUnit = (DotS.RulerUnit)this.unitComboBox.SelectedItem;
        }

        if (this.sizeModeComboBox.SelectedItem is ImageBoxSizeMode)
        {
          this.rulerImageBox.InnerImageBox.SizeMode = (ImageBoxSizeMode)this.sizeModeComboBox.SelectedItem;
        }

        if (this.outerBorderComboBox.SelectedItem is BorderStyle)
        {
          this.rulerImageBox.BorderStyle = (BorderStyle)this.outerBorderComboBox.SelectedItem;
        }

        if (this.innerBorderComboBox.SelectedItem is BorderStyle)
        {
          this.rulerImageBox.InnerImageBox.BorderStyle = (BorderStyle)this.innerBorderComboBox.SelectedItem;
        }

        if (sender == this.dpiXNumericUpDown || sender == this.dpiYNumericUpDown)
        {
          if (_tiledController != null)
          {
            _tiledController.NotifyUserChangedRulerDpi();
          }
        }

        this.rulerImageBox.RulerDpiX = (float)this.dpiXNumericUpDown.Value;
        this.rulerImageBox.RulerDpiY = (float)this.dpiYNumericUpDown.Value;
        this.rulerImageBox.RulerSize = (int)this.rulerSizeNumericUpDown.Value;
        this.rulerImageBox.OverscrollMinimumVisible = (int)this.overscrollMinVisibleNumericUpDown.Value;
        this.rulerImageBox.InnerImageBox.Zoom = (int)this.zoomNumericUpDown.Value;
      }
      finally
      {
        _isUpdatingControls = false;
      }

      this.propertyGrid.Refresh();
      this.UpdateStatusBar(null);
    }

    private void extensionDemoCheckBox_CheckedChanged(object sender, EventArgs e)
    {
      if (!this.extensionDemoCheckBox.Checked)
      {
        this.ClearPreviewGuide();
        this.extensionStatusLabel.Text = string.Empty;
      }
      else
      {
        this.extensionStatusLabel.Text = "Drag from a ruler (Esc cancels)";
      }
    }

    private void propertyTargetComboBox_SelectedIndexChanged(object sender, EventArgs e)
    {
      this.propertyGrid.SelectedObject = this.propertyTargetComboBox.SelectedIndex == 1
        ? (object)this.rulerImageBox.InnerImageBox
        : this.rulerImageBox;
    }

    private void propertyGrid_PropertyValueChanged(object s, PropertyValueChangedEventArgs e)
    {
      if (e != null && e.ChangedItem != null && e.ChangedItem.PropertyDescriptor != null)
      {
        string propertyName = e.ChangedItem.PropertyDescriptor.Name;
        if (propertyName == "RulerDpiX" || propertyName == "RulerDpiY")
        {
          if (_tiledController != null)
          {
            _tiledController.NotifyUserChangedRulerDpi();
          }
        }
      }

      this.SyncControlsFromImageBox();
      this.UpdateStatusBar(null);
    }

    private void RulerImageBox_StateChanged(object sender, EventArgs e)
    {
      this.SyncControlsFromImageBox();
      this.propertyGrid.Refresh();
      this.UpdateStatusBar(null);
    }

    private void InnerImageBox_ScrollOrPositionChanged(object sender, EventArgs e)
    {
      this.UpdateOriginStatus();
    }

    private void InnerImageBox_MouseMove(object sender, MouseEventArgs e)
    {
      this.UpdateStatusBar(e.Location);
    }

    private void InnerImageBox_MouseLeave(object sender, EventArgs e)
    {
      this.UpdateStatusBar(null);
    }

    private void InnerImageBox_VirtualDraw(object sender, PaintEventArgs e)
    {
      if (_tiledController != null && _tiledController.IsTiledMode)
      {
        return;
      }

      Rectangle viewport = this.rulerImageBox.InnerImageBox.GetImageViewPort();
      if (viewport.Width <= 0 || viewport.Height <= 0)
      {
        return;
      }

      using (SolidBrush bg = new SolidBrush(Color.WhiteSmoke))
      using (Pen gridPen = new Pen(Color.LightSteelBlue))
      {
        e.Graphics.FillRectangle(bg, viewport);
        e.Graphics.DrawRectangle(gridPen, viewport.X, viewport.Y, viewport.Width - 1, viewport.Height - 1);
      }

      TextRenderer.DrawText(
        e.Graphics,
        "Virtual Canvas (1000 x 800)",
        this.Font,
        viewport,
        Color.DimGray,
        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private void RulerImageBox_RulerDragStarting(object sender, DotS.RulerDragEventArgs e)
    {
      if (!this.extensionDemoCheckBox.Checked)
      {
        return;
      }

      e.Handled = true;
      this.UpdatePreviewGuide(e);
    }

    private void RulerImageBox_RulerDragging(object sender, DotS.RulerDragEventArgs e)
    {
      if (!this.extensionDemoCheckBox.Checked)
      {
        return;
      }

      this.UpdatePreviewGuide(e);
    }

    private void RulerImageBox_RulerDragCompleted(object sender, DotS.RulerDragEventArgs e)
    {
      this.ClearPreviewGuide();

      if (!this.extensionDemoCheckBox.Checked)
      {
        return;
      }

      string axis = e.RulerOrientation == Orientation.Horizontal ? "Y" : "X";
      string suffix = GetUnitSuffix(this.rulerImageBox.RulerUnit);
      this.extensionStatusLabel.Text = e.Cancelled
        ? string.Format(CultureInfo.InvariantCulture, "Drag cancelled ({0})", axis)
        : string.Format(CultureInfo.InvariantCulture, "Drag completed: {0}={1:0.##} px ({2:0.###} {3}, inside={4})", axis, e.ImageCoordinate, e.UnitCoordinate, suffix, e.IsInsideInnerClient);
    }

    private void UpdatePreviewGuide(DotS.RulerDragEventArgs e)
    {
      int coord = e.RulerOrientation == Orientation.Horizontal ? e.InnerClientLocation.Y : e.InnerClientLocation.X;
      if (_hasPreviewGuide && (_previewGuideOrientation != e.RulerOrientation || _previewGuideClientCoord != coord))
      {
        this.rulerImageBox.InvalidateInnerStrip(_previewGuideOrientation, _previewGuideClientCoord, 3);
      }

      _hasPreviewGuide = e.IsInsideInnerClient;
      _previewGuideOrientation = e.RulerOrientation;
      _previewGuideClientCoord = coord;

      if (_hasPreviewGuide)
      {
        this.rulerImageBox.InvalidateInnerStrip(_previewGuideOrientation, _previewGuideClientCoord, 3);
      }

      string axis = e.RulerOrientation == Orientation.Horizontal ? "Y" : "X";
      string suffix = GetUnitSuffix(this.rulerImageBox.RulerUnit);
      this.extensionStatusLabel.Text = string.Format(
        CultureInfo.InvariantCulture,
        "Dragging {0}={1:0.##} px ({2:0.###} {3})",
        axis,
        e.ImageCoordinate,
        e.UnitCoordinate,
        suffix);
    }

    private void RulerImageBox_OverlayPaint(object sender, PaintEventArgs e)
    {
      if (!_hasPreviewGuide)
      {
        return;
      }

      Size clientSize = this.rulerImageBox.InnerImageBox.ClientSize;
      using (Pen pen = new Pen(Color.DeepSkyBlue, 1F))
      {
        pen.DashStyle = DashStyle.Dash;
        if (_previewGuideOrientation == Orientation.Horizontal)
        {
          e.Graphics.DrawLine(pen, 0, _previewGuideClientCoord, clientSize.Width, _previewGuideClientCoord);
        }
        else
        {
          e.Graphics.DrawLine(pen, _previewGuideClientCoord, 0, _previewGuideClientCoord, clientSize.Height);
        }
      }
    }

    private void resetZoomMenuItem_Click(object sender, EventArgs e)
    {
      this.rulerImageBox.InnerImageBox.ActualSize();
    }

    private void aboutToolStripMenuItem_Click(object sender, EventArgs e)
    {
      AboutDialog.ShowAboutDialog();
    }

    private void TiledController_BuildProgressChanged(object sender, DotS.TiledImageProgressEventArgs e)
    {
      this.UpdateTiledStatusText();
    }

    private void TiledController_StateChanged(object sender, EventArgs e)
    {
      this.SyncControlsFromImageBox();
      this.propertyGrid.Refresh();
      this.UpdateStatusBar(null);
      this.UpdateTiledStatusText();
    }

    private void UpdateTiledStatusText()
    {
      if (_tiledController == null || !_tiledController.IsTiledMode || _tiledController.Layout == null)
      {
        return;
      }

      Size imageSize = _tiledController.Layout.ImageSize;
      if (_tiledController.BuildError != null)
      {
        this.extensionStatusLabel.Text = string.Format(
          CultureInfo.InvariantCulture,
          "Preview only: {0}",
          _tiledController.BuildError.Message);
      }
      else if (_tiledController.IsBuildCompleted)
      {
        this.extensionStatusLabel.Text = string.Format(
          CultureInfo.InvariantCulture,
          "Tiled ready: L0–L{0} ({1} x {2})",
          _tiledController.Layout.LevelCount - 1,
          imageSize.Width,
          imageSize.Height);
      }
      else
      {
        int percent = (int)Math.Round(_tiledController.BuildProgress * 100.0);
        this.extensionStatusLabel.Text = string.Format(
          CultureInfo.InvariantCulture,
          "Building tiles {0}% ({1} x {2})",
          percent,
          imageSize.Width,
          imageSize.Height);
      }
    }

    private void LoadImageFromFile(string fileName)
    {
      bool previousWaitCursor = this.UseWaitCursor;
      string previousExtensionText = this.extensionStatusLabel.Text;
      this.UseWaitCursor = true;
      this.extensionStatusLabel.Text = "Loading image...";
      this.statusStrip.Refresh();

      try
      {
        this.ClearPreviewGuide();
        DotS.TiledImageLoadResult result = _tiledController.LoadFile(fileName);

        if (result.Mode == DotS.TiledImageLoadMode.Tiled)
        {
          this.UpdateTiledStatusText();
        }
        else
        {
          this.extensionStatusLabel.Text = this.extensionDemoCheckBox.Checked
            ? "Drag from a ruler (Esc cancels)"
            : string.Empty;
        }

        if (_sampleImage != null)
        {
          _sampleImage.Dispose();
          _sampleImage = null;
        }
      }
      catch
      {
        this.extensionStatusLabel.Text = previousExtensionText;
        throw;
      }
      finally
      {
        this.UseWaitCursor = previousWaitCursor;
      }

      this.SyncControlsFromImageBox();
      this.propertyGrid.Refresh();
      this.UpdateStatusBar(null);
      this.rulerImageBox.InnerImageBox.Invalidate();
    }

    private void DisposeLoadedImage()
    {
      if (_tiledController != null)
      {
        _tiledController.BuildProgressChanged -= this.TiledController_BuildProgressChanged;
        _tiledController.StateChanged -= this.TiledController_StateChanged;
        _tiledController.Dispose();
        _tiledController = null;
      }

      if (_sampleImage != null)
      {
        if (this.rulerImageBox != null
          && !this.rulerImageBox.IsDisposed
          && this.rulerImageBox.InnerImageBox != null
          && !this.rulerImageBox.InnerImageBox.IsDisposed
          && object.ReferenceEquals(this.rulerImageBox.InnerImageBox.Image, _sampleImage))
        {
          this.rulerImageBox.InnerImageBox.Image = null;
        }

        _sampleImage.Dispose();
        _sampleImage = null;
      }
    }

    private void openToolStripMenuItem_Click(object sender, EventArgs e)
    {
      using (OpenFileDialog dialog = new OpenFileDialog())
      {
        dialog.Title = "Open Image";
        dialog.Filter = ImageFileFilter;
        dialog.DefaultExt = "png";
        dialog.CheckFileExists = true;

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
          try
          {
            this.LoadImageFromFile(dialog.FileName);
          }
          catch (Exception ex)
          {
            MessageBox.Show(ex.Message, this.Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
          }
        }
      }
    }

    private void closeToolStripMenuItem_Click(object sender, EventArgs e)
    {
      this.Close();
    }
  }
}
