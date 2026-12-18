namespace Cyotek.Windows.Forms.Demo
{
  partial class RulerDemoForm
  {
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
      if (disposing)
      {
        this.DisposeLoadedImage();

        if (components != null)
        {
          components.Dispose();
        }
      }
      base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    private void InitializeComponent()
    {
      this.components = new System.ComponentModel.Container();
      this.menuStrip = new System.Windows.Forms.MenuStrip();
      this.fileToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
      this.openToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
      this.fileMenuSeparator = new System.Windows.Forms.ToolStripSeparator();
      this.closeToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
      this.helpToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
      this.aboutToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
      this.statusStrip = new System.Windows.Forms.StatusStrip();
      this.zoomStatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
      this.dpiStatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
      this.unitStatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
      this.positionStatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
      this.originStatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
      this.extensionStatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
      this.splitContainer = new System.Windows.Forms.SplitContainer();
      this.rulerImageBox = new DotS.ImageBox();
      this.rightSplitContainer = new System.Windows.Forms.SplitContainer();
      this.optionsPanel = new System.Windows.Forms.TableLayoutPanel();
      this.showHorizontalCheckBox = new System.Windows.Forms.CheckBox();
      this.showVerticalCheckBox = new System.Windows.Forms.CheckBox();
      this.showCursorCheckBox = new System.Windows.Forms.CheckBox();
      this.allowUnitMenuCheckBox = new System.Windows.Forms.CheckBox();
      this.autoCenterCheckBox = new System.Windows.Forms.CheckBox();
      this.virtualModeCheckBox = new System.Windows.Forms.CheckBox();
      this.allowOverscrollCheckBox = new System.Windows.Forms.CheckBox();
      this.extensionDemoCheckBox = new System.Windows.Forms.CheckBox();
      this.unitLabel = new System.Windows.Forms.Label();
      this.unitComboBox = new System.Windows.Forms.ComboBox();
      this.sizeModeLabel = new System.Windows.Forms.Label();
      this.sizeModeComboBox = new System.Windows.Forms.ComboBox();
      this.outerBorderLabel = new System.Windows.Forms.Label();
      this.outerBorderComboBox = new System.Windows.Forms.ComboBox();
      this.innerBorderLabel = new System.Windows.Forms.Label();
      this.innerBorderComboBox = new System.Windows.Forms.ComboBox();
      this.dpiXLabel = new System.Windows.Forms.Label();
      this.dpiXNumericUpDown = new System.Windows.Forms.NumericUpDown();
      this.dpiYLabel = new System.Windows.Forms.Label();
      this.dpiYNumericUpDown = new System.Windows.Forms.NumericUpDown();
      this.rulerSizeLabel = new System.Windows.Forms.Label();
      this.rulerSizeNumericUpDown = new System.Windows.Forms.NumericUpDown();
      this.overscrollMinVisibleLabel = new System.Windows.Forms.Label();
      this.overscrollMinVisibleNumericUpDown = new System.Windows.Forms.NumericUpDown();
      this.zoomLabel = new System.Windows.Forms.Label();
      this.zoomNumericUpDown = new System.Windows.Forms.NumericUpDown();
      this.propertyTargetLabel = new System.Windows.Forms.Label();
      this.propertyTargetComboBox = new System.Windows.Forms.ComboBox();
      this.propertyGrid = new Cyotek.Windows.Forms.Demo.PropertyGrid();
      this.hostImageContextMenu = new System.Windows.Forms.ContextMenuStrip(this.components);
      this.hostMenuTitleItem = new System.Windows.Forms.ToolStripMenuItem();
      this.hostMenuSeparator = new System.Windows.Forms.ToolStripSeparator();
      this.resetZoomMenuItem = new System.Windows.Forms.ToolStripMenuItem();
      this.menuStrip.SuspendLayout();
      this.statusStrip.SuspendLayout();
      this.splitContainer.Panel1.SuspendLayout();
      this.splitContainer.Panel2.SuspendLayout();
      this.splitContainer.SuspendLayout();
      this.rightSplitContainer.Panel1.SuspendLayout();
      this.rightSplitContainer.Panel2.SuspendLayout();
      this.rightSplitContainer.SuspendLayout();
      this.optionsPanel.SuspendLayout();
      ((System.ComponentModel.ISupportInitialize)(this.dpiXNumericUpDown)).BeginInit();
      ((System.ComponentModel.ISupportInitialize)(this.dpiYNumericUpDown)).BeginInit();
      ((System.ComponentModel.ISupportInitialize)(this.rulerSizeNumericUpDown)).BeginInit();
      ((System.ComponentModel.ISupportInitialize)(this.overscrollMinVisibleNumericUpDown)).BeginInit();
      ((System.ComponentModel.ISupportInitialize)(this.zoomNumericUpDown)).BeginInit();
      this.hostImageContextMenu.SuspendLayout();
      this.SuspendLayout();
      //
      // menuStrip
      //
      this.menuStrip.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.fileToolStripMenuItem,
            this.helpToolStripMenuItem});
      this.menuStrip.Location = new System.Drawing.Point(0, 0);
      this.menuStrip.Name = "menuStrip";
      this.menuStrip.Size = new System.Drawing.Size(1024, 24);
      this.menuStrip.TabIndex = 0;
      //
      // fileToolStripMenuItem
      //
      this.fileToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.openToolStripMenuItem,
            this.fileMenuSeparator,
            this.closeToolStripMenuItem});
      this.fileToolStripMenuItem.Name = "fileToolStripMenuItem";
      this.fileToolStripMenuItem.Size = new System.Drawing.Size(37, 20);
      this.fileToolStripMenuItem.Text = "&File";
      //
      // openToolStripMenuItem
      //
      this.openToolStripMenuItem.Name = "openToolStripMenuItem";
      this.openToolStripMenuItem.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.O)));
      this.openToolStripMenuItem.Size = new System.Drawing.Size(148, 22);
      this.openToolStripMenuItem.Text = "&Open...";
      this.openToolStripMenuItem.Click += new System.EventHandler(this.openToolStripMenuItem_Click);
      //
      // fileMenuSeparator
      //
      this.fileMenuSeparator.Name = "fileMenuSeparator";
      this.fileMenuSeparator.Size = new System.Drawing.Size(145, 6);
      //
      // closeToolStripMenuItem
      //
      this.closeToolStripMenuItem.Name = "closeToolStripMenuItem";
      this.closeToolStripMenuItem.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.W)));
      this.closeToolStripMenuItem.Size = new System.Drawing.Size(148, 22);
      this.closeToolStripMenuItem.Text = "&Close";
      this.closeToolStripMenuItem.Click += new System.EventHandler(this.closeToolStripMenuItem_Click);
      //
      // helpToolStripMenuItem
      //
      this.helpToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.aboutToolStripMenuItem});
      this.helpToolStripMenuItem.Name = "helpToolStripMenuItem";
      this.helpToolStripMenuItem.Size = new System.Drawing.Size(44, 20);
      this.helpToolStripMenuItem.Text = "&Help";
      //
      // aboutToolStripMenuItem
      //
      this.aboutToolStripMenuItem.Name = "aboutToolStripMenuItem";
      this.aboutToolStripMenuItem.Size = new System.Drawing.Size(116, 22);
      this.aboutToolStripMenuItem.Text = "&About...";
      this.aboutToolStripMenuItem.Click += new System.EventHandler(this.aboutToolStripMenuItem_Click);
      //
      // statusStrip
      //
      this.statusStrip.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.zoomStatusLabel,
            this.dpiStatusLabel,
            this.unitStatusLabel,
            this.positionStatusLabel,
            this.originStatusLabel,
            this.extensionStatusLabel});
      this.statusStrip.Location = new System.Drawing.Point(0, 654);
      this.statusStrip.Name = "statusStrip";
      this.statusStrip.Size = new System.Drawing.Size(1024, 22);
      this.statusStrip.TabIndex = 1;
      //
      // zoomStatusLabel
      //
      this.zoomStatusLabel.BorderSides = System.Windows.Forms.ToolStripStatusLabelBorderSides.Right;
      this.zoomStatusLabel.Name = "zoomStatusLabel";
      this.zoomStatusLabel.Text = "Zoom: 100%";
      //
      // dpiStatusLabel
      //
      this.dpiStatusLabel.BorderSides = System.Windows.Forms.ToolStripStatusLabelBorderSides.Right;
      this.dpiStatusLabel.Name = "dpiStatusLabel";
      this.dpiStatusLabel.Text = "DPI: 96 x 96";
      //
      // unitStatusLabel
      //
      this.unitStatusLabel.BorderSides = System.Windows.Forms.ToolStripStatusLabelBorderSides.Right;
      this.unitStatusLabel.Name = "unitStatusLabel";
      this.unitStatusLabel.Text = "Unit: px";
      //
      // positionStatusLabel
      //
      this.positionStatusLabel.BorderSides = System.Windows.Forms.ToolStripStatusLabelBorderSides.Right;
      this.positionStatusLabel.Name = "positionStatusLabel";
      this.positionStatusLabel.Text = "Cursor: -";
      //
      // originStatusLabel
      //
      this.originStatusLabel.BorderSides = System.Windows.Forms.ToolStripStatusLabelBorderSides.Right;
      this.originStatusLabel.Name = "originStatusLabel";
      this.originStatusLabel.Text = "Origin: (0, 0)";
      //
      // extensionStatusLabel
      //
      this.extensionStatusLabel.Name = "extensionStatusLabel";
      this.extensionStatusLabel.Spring = true;
      this.extensionStatusLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
      this.extensionStatusLabel.Text = "";
      //
      // splitContainer
      //
      this.splitContainer.Dock = System.Windows.Forms.DockStyle.Fill;
      this.splitContainer.FixedPanel = System.Windows.Forms.FixedPanel.Panel2;
      this.splitContainer.Location = new System.Drawing.Point(0, 24);
      this.splitContainer.Name = "splitContainer";
      this.splitContainer.Panel1.Controls.Add(this.rulerImageBox);
      this.splitContainer.Panel1.Padding = new System.Windows.Forms.Padding(6);
      this.splitContainer.Panel2.Controls.Add(this.rightSplitContainer);
      this.splitContainer.Size = new System.Drawing.Size(1024, 630);
      this.splitContainer.SplitterDistance = 680;
      this.splitContainer.SplitterWidth = 4;
      this.splitContainer.TabIndex = 2;
      //
      // rulerImageBox
      //
      this.rulerImageBox.Dock = System.Windows.Forms.DockStyle.Fill;
      this.rulerImageBox.Location = new System.Drawing.Point(6, 6);
      this.rulerImageBox.Name = "rulerImageBox";
      this.rulerImageBox.RulerUnit = DotS.RulerUnit.Pixel;
      this.rulerImageBox.ShowHorizontalRuler = true;
      this.rulerImageBox.ShowVerticalRuler = true;
      this.rulerImageBox.Size = new System.Drawing.Size(668, 618);
      this.rulerImageBox.TabIndex = 0;
      //
      // rightSplitContainer
      //
      this.rightSplitContainer.Dock = System.Windows.Forms.DockStyle.Fill;
      this.rightSplitContainer.FixedPanel = System.Windows.Forms.FixedPanel.Panel1;
      this.rightSplitContainer.Location = new System.Drawing.Point(0, 0);
      this.rightSplitContainer.Name = "rightSplitContainer";
      this.rightSplitContainer.Orientation = System.Windows.Forms.Orientation.Horizontal;
      this.rightSplitContainer.Panel1.AutoScroll = true;
      this.rightSplitContainer.Panel1.Controls.Add(this.optionsPanel);
      this.rightSplitContainer.Panel1.Padding = new System.Windows.Forms.Padding(6);
      this.rightSplitContainer.Panel2.Controls.Add(this.propertyGrid);
      this.rightSplitContainer.Panel2.Padding = new System.Windows.Forms.Padding(6, 0, 6, 6);
      this.rightSplitContainer.Size = new System.Drawing.Size(340, 630);
      this.rightSplitContainer.SplitterDistance = 396;
      this.rightSplitContainer.SplitterWidth = 4;
      this.rightSplitContainer.TabIndex = 0;
      //
      // optionsPanel
      //
      this.optionsPanel.AutoSize = true;
      this.optionsPanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
      this.optionsPanel.ColumnCount = 2;
      this.optionsPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 48F));
      this.optionsPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 52F));
      this.optionsPanel.Controls.Add(this.showHorizontalCheckBox, 0, 0);
      this.optionsPanel.Controls.Add(this.showVerticalCheckBox, 1, 0);
      this.optionsPanel.Controls.Add(this.showCursorCheckBox, 0, 1);
      this.optionsPanel.Controls.Add(this.allowUnitMenuCheckBox, 1, 1);
      this.optionsPanel.Controls.Add(this.autoCenterCheckBox, 0, 2);
      this.optionsPanel.Controls.Add(this.virtualModeCheckBox, 1, 2);
      this.optionsPanel.Controls.Add(this.allowOverscrollCheckBox, 0, 3);
      this.optionsPanel.SetColumnSpan(this.allowOverscrollCheckBox, 2);
      this.optionsPanel.Controls.Add(this.extensionDemoCheckBox, 0, 4);
      this.optionsPanel.SetColumnSpan(this.extensionDemoCheckBox, 2);
      this.optionsPanel.Controls.Add(this.unitLabel, 0, 5);
      this.optionsPanel.Controls.Add(this.unitComboBox, 1, 5);
      this.optionsPanel.Controls.Add(this.sizeModeLabel, 0, 6);
      this.optionsPanel.Controls.Add(this.sizeModeComboBox, 1, 6);
      this.optionsPanel.Controls.Add(this.outerBorderLabel, 0, 7);
      this.optionsPanel.Controls.Add(this.outerBorderComboBox, 1, 7);
      this.optionsPanel.Controls.Add(this.innerBorderLabel, 0, 8);
      this.optionsPanel.Controls.Add(this.innerBorderComboBox, 1, 8);
      this.optionsPanel.Controls.Add(this.dpiXLabel, 0, 9);
      this.optionsPanel.Controls.Add(this.dpiXNumericUpDown, 1, 9);
      this.optionsPanel.Controls.Add(this.dpiYLabel, 0, 10);
      this.optionsPanel.Controls.Add(this.dpiYNumericUpDown, 1, 10);
      this.optionsPanel.Controls.Add(this.rulerSizeLabel, 0, 11);
      this.optionsPanel.Controls.Add(this.rulerSizeNumericUpDown, 1, 11);
      this.optionsPanel.Controls.Add(this.overscrollMinVisibleLabel, 0, 12);
      this.optionsPanel.Controls.Add(this.overscrollMinVisibleNumericUpDown, 1, 12);
      this.optionsPanel.Controls.Add(this.zoomLabel, 0, 13);
      this.optionsPanel.Controls.Add(this.zoomNumericUpDown, 1, 13);
      this.optionsPanel.Controls.Add(this.propertyTargetLabel, 0, 14);
      this.optionsPanel.Controls.Add(this.propertyTargetComboBox, 1, 14);
      this.optionsPanel.Dock = System.Windows.Forms.DockStyle.Top;
      this.optionsPanel.Location = new System.Drawing.Point(6, 6);
      this.optionsPanel.Name = "optionsPanel";
      this.optionsPanel.RowCount = 15;
      this.optionsPanel.Size = new System.Drawing.Size(328, 330);
      this.optionsPanel.TabIndex = 0;
      //
      // CheckBoxes
      //
      this.showHorizontalCheckBox.AutoSize = true;
      this.showHorizontalCheckBox.Name = "showHorizontalCheckBox";
      this.showHorizontalCheckBox.Text = "Horizontal Ruler";
      this.showHorizontalCheckBox.UseVisualStyleBackColor = true;
      this.showHorizontalCheckBox.CheckedChanged += new System.EventHandler(this.QuickControl_Changed);

      this.showVerticalCheckBox.AutoSize = true;
      this.showVerticalCheckBox.Name = "showVerticalCheckBox";
      this.showVerticalCheckBox.Text = "Vertical Ruler";
      this.showVerticalCheckBox.UseVisualStyleBackColor = true;
      this.showVerticalCheckBox.CheckedChanged += new System.EventHandler(this.QuickControl_Changed);

      this.showCursorCheckBox.AutoSize = true;
      this.showCursorCheckBox.Name = "showCursorCheckBox";
      this.showCursorCheckBox.Text = "Ruler Cursor";
      this.showCursorCheckBox.UseVisualStyleBackColor = true;
      this.showCursorCheckBox.CheckedChanged += new System.EventHandler(this.QuickControl_Changed);

      this.allowUnitMenuCheckBox.AutoSize = true;
      this.allowUnitMenuCheckBox.Name = "allowUnitMenuCheckBox";
      this.allowUnitMenuCheckBox.Text = "Allow Unit Menu";
      this.allowUnitMenuCheckBox.UseVisualStyleBackColor = true;
      this.allowUnitMenuCheckBox.CheckedChanged += new System.EventHandler(this.QuickControl_Changed);

      this.autoCenterCheckBox.AutoSize = true;
      this.autoCenterCheckBox.Name = "autoCenterCheckBox";
      this.autoCenterCheckBox.Text = "AutoCenter";
      this.autoCenterCheckBox.UseVisualStyleBackColor = true;
      this.autoCenterCheckBox.CheckedChanged += new System.EventHandler(this.QuickControl_Changed);

      this.virtualModeCheckBox.AutoSize = true;
      this.virtualModeCheckBox.Name = "virtualModeCheckBox";
      this.virtualModeCheckBox.Text = "VirtualMode";
      this.virtualModeCheckBox.UseVisualStyleBackColor = true;
      this.virtualModeCheckBox.CheckedChanged += new System.EventHandler(this.QuickControl_Changed);

      this.allowOverscrollCheckBox.AutoSize = true;
      this.allowOverscrollCheckBox.Name = "allowOverscrollCheckBox";
      this.allowOverscrollCheckBox.Text = "Allow Overscroll";
      this.allowOverscrollCheckBox.UseVisualStyleBackColor = true;
      this.allowOverscrollCheckBox.CheckedChanged += new System.EventHandler(this.QuickControl_Changed);

      this.extensionDemoCheckBox.AutoSize = true;
      this.extensionDemoCheckBox.Name = "extensionDemoCheckBox";
      this.extensionDemoCheckBox.Text = "Enable Ruler Drag Extension Demo";
      this.extensionDemoCheckBox.UseVisualStyleBackColor = true;
      this.extensionDemoCheckBox.CheckedChanged += new System.EventHandler(this.extensionDemoCheckBox_CheckedChanged);
      //
      // Labels and ComboBoxes
      //
      this.unitLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
      this.unitLabel.AutoSize = true;
      this.unitLabel.Text = "Ruler Unit:";

      this.unitComboBox.Dock = System.Windows.Forms.DockStyle.Fill;
      this.unitComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
      this.unitComboBox.SelectedIndexChanged += new System.EventHandler(this.QuickControl_Changed);

      this.sizeModeLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
      this.sizeModeLabel.AutoSize = true;
      this.sizeModeLabel.Text = "Size Mode:";

      this.sizeModeComboBox.Dock = System.Windows.Forms.DockStyle.Fill;
      this.sizeModeComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
      this.sizeModeComboBox.SelectedIndexChanged += new System.EventHandler(this.QuickControl_Changed);

      this.outerBorderLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
      this.outerBorderLabel.AutoSize = true;
      this.outerBorderLabel.Text = "Outer BorderStyle:";

      this.outerBorderComboBox.Dock = System.Windows.Forms.DockStyle.Fill;
      this.outerBorderComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
      this.outerBorderComboBox.SelectedIndexChanged += new System.EventHandler(this.QuickControl_Changed);

      this.innerBorderLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
      this.innerBorderLabel.AutoSize = true;
      this.innerBorderLabel.Text = "Inner BorderStyle:";

      this.innerBorderComboBox.Dock = System.Windows.Forms.DockStyle.Fill;
      this.innerBorderComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
      this.innerBorderComboBox.SelectedIndexChanged += new System.EventHandler(this.QuickControl_Changed);
      //
      // NumericUpDowns
      //
      this.dpiXLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
      this.dpiXLabel.AutoSize = true;
      this.dpiXLabel.Text = "RulerDpiX (0=Auto):";

      this.dpiXNumericUpDown.DecimalPlaces = 1;
      this.dpiXNumericUpDown.Dock = System.Windows.Forms.DockStyle.Fill;
      this.dpiXNumericUpDown.Maximum = new decimal(new int[] { 2400, 0, 0, 0 });
      this.dpiXNumericUpDown.ValueChanged += new System.EventHandler(this.QuickControl_Changed);

      this.dpiYLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
      this.dpiYLabel.AutoSize = true;
      this.dpiYLabel.Text = "RulerDpiY (0=Auto):";

      this.dpiYNumericUpDown.DecimalPlaces = 1;
      this.dpiYNumericUpDown.Dock = System.Windows.Forms.DockStyle.Fill;
      this.dpiYNumericUpDown.Maximum = new decimal(new int[] { 2400, 0, 0, 0 });
      this.dpiYNumericUpDown.ValueChanged += new System.EventHandler(this.QuickControl_Changed);

      this.rulerSizeLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
      this.rulerSizeLabel.AutoSize = true;
      this.rulerSizeLabel.Text = "Ruler Size:";

      this.rulerSizeNumericUpDown.Dock = System.Windows.Forms.DockStyle.Fill;
      this.rulerSizeNumericUpDown.Maximum = new decimal(new int[] { 128, 0, 0, 0 });
      this.rulerSizeNumericUpDown.Minimum = new decimal(new int[] { 12, 0, 0, 0 });
      this.rulerSizeNumericUpDown.Value = new decimal(new int[] { 22, 0, 0, 0 });
      this.rulerSizeNumericUpDown.ValueChanged += new System.EventHandler(this.QuickControl_Changed);

      this.overscrollMinVisibleLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
      this.overscrollMinVisibleLabel.AutoSize = true;
      this.overscrollMinVisibleLabel.Name = "overscrollMinVisibleLabel";
      this.overscrollMinVisibleLabel.Text = "Overscroll Min (px):";

      this.overscrollMinVisibleNumericUpDown.Dock = System.Windows.Forms.DockStyle.Fill;
      this.overscrollMinVisibleNumericUpDown.Maximum = new decimal(new int[] { 1000, 0, 0, 0 });
      this.overscrollMinVisibleNumericUpDown.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
      this.overscrollMinVisibleNumericUpDown.Name = "overscrollMinVisibleNumericUpDown";
      this.overscrollMinVisibleNumericUpDown.Value = new decimal(new int[] { 32, 0, 0, 0 });
      this.overscrollMinVisibleNumericUpDown.ValueChanged += new System.EventHandler(this.QuickControl_Changed);

      this.zoomLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
      this.zoomLabel.AutoSize = true;
      this.zoomLabel.Text = "Zoom (%):";

      this.zoomNumericUpDown.Dock = System.Windows.Forms.DockStyle.Fill;
      this.zoomNumericUpDown.Increment = new decimal(new int[] { 25, 0, 0, 0 });
      this.zoomNumericUpDown.Maximum = new decimal(new int[] { 3500, 0, 0, 0 });
      this.zoomNumericUpDown.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
      this.zoomNumericUpDown.Value = new decimal(new int[] { 100, 0, 0, 0 });
      this.zoomNumericUpDown.ValueChanged += new System.EventHandler(this.QuickControl_Changed);

      this.propertyTargetLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
      this.propertyTargetLabel.AutoSize = true;
      this.propertyTargetLabel.Text = "Inspect Object:";

      this.propertyTargetComboBox.Dock = System.Windows.Forms.DockStyle.Fill;
      this.propertyTargetComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
      this.propertyTargetComboBox.Items.AddRange(new object[] {
            "DotS.ImageBox",
            "DotS.ImageBox.InnerImageBox"});
      this.propertyTargetComboBox.SelectedIndexChanged += new System.EventHandler(this.propertyTargetComboBox_SelectedIndexChanged);
      //
      // propertyGrid
      //
      this.propertyGrid.Dock = System.Windows.Forms.DockStyle.Fill;
      this.propertyGrid.Location = new System.Drawing.Point(6, 0);
      this.propertyGrid.Name = "propertyGrid";
      this.propertyGrid.SelectedObject = this.rulerImageBox;
      this.propertyGrid.Size = new System.Drawing.Size(328, 270);
      this.propertyGrid.TabIndex = 0;
      this.propertyGrid.PropertyValueChanged += new System.Windows.Forms.PropertyValueChangedEventHandler(this.propertyGrid_PropertyValueChanged);
      //
      // hostImageContextMenu
      //
      this.hostImageContextMenu.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.hostMenuTitleItem,
            this.hostMenuSeparator,
            this.resetZoomMenuItem});
      this.hostImageContextMenu.Name = "hostImageContextMenu";
      //
      // hostMenuTitleItem
      //
      this.hostMenuTitleItem.Enabled = false;
      this.hostMenuTitleItem.Name = "hostMenuTitleItem";
      this.hostMenuTitleItem.Text = "Host Image Menu";
      //
      // hostMenuSeparator
      //
      this.hostMenuSeparator.Name = "hostMenuSeparator";
      //
      // resetZoomMenuItem
      //
      this.resetZoomMenuItem.Name = "resetZoomMenuItem";
      this.resetZoomMenuItem.Text = "Actual Size (100%)";
      this.resetZoomMenuItem.Click += new System.EventHandler(this.resetZoomMenuItem_Click);
      //
      // RulerDemoForm
      //
      this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
      this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
      this.ClientSize = new System.Drawing.Size(1024, 676);
      this.Controls.Add(this.splitContainer);
      this.Controls.Add(this.statusStrip);
      this.Controls.Add(this.menuStrip);
      this.MainMenuStrip = this.menuStrip;
      this.Name = "RulerDemoForm";
      this.Text = "Ruler Demonstration";
      this.menuStrip.ResumeLayout(false);
      this.menuStrip.PerformLayout();
      this.statusStrip.ResumeLayout(false);
      this.statusStrip.PerformLayout();
      this.splitContainer.Panel1.ResumeLayout(false);
      this.splitContainer.Panel2.ResumeLayout(false);
      this.splitContainer.ResumeLayout(false);
      this.rightSplitContainer.Panel1.ResumeLayout(false);
      this.rightSplitContainer.Panel1.PerformLayout();
      this.rightSplitContainer.Panel2.ResumeLayout(false);
      this.rightSplitContainer.ResumeLayout(false);
      this.optionsPanel.ResumeLayout(false);
      this.optionsPanel.PerformLayout();
      ((System.ComponentModel.ISupportInitialize)(this.dpiXNumericUpDown)).EndInit();
      ((System.ComponentModel.ISupportInitialize)(this.dpiYNumericUpDown)).EndInit();
      ((System.ComponentModel.ISupportInitialize)(this.rulerSizeNumericUpDown)).EndInit();
      ((System.ComponentModel.ISupportInitialize)(this.overscrollMinVisibleNumericUpDown)).EndInit();
      ((System.ComponentModel.ISupportInitialize)(this.zoomNumericUpDown)).EndInit();
      this.hostImageContextMenu.ResumeLayout(false);
      this.ResumeLayout(false);
      this.PerformLayout();
    }

    #endregion

    private System.Windows.Forms.MenuStrip menuStrip;
    private System.Windows.Forms.ToolStripMenuItem fileToolStripMenuItem;
    private System.Windows.Forms.ToolStripMenuItem openToolStripMenuItem;
    private System.Windows.Forms.ToolStripSeparator fileMenuSeparator;
    private System.Windows.Forms.ToolStripMenuItem closeToolStripMenuItem;
    private System.Windows.Forms.ToolStripMenuItem helpToolStripMenuItem;
    private System.Windows.Forms.ToolStripMenuItem aboutToolStripMenuItem;
    private System.Windows.Forms.StatusStrip statusStrip;
    private System.Windows.Forms.ToolStripStatusLabel zoomStatusLabel;
    private System.Windows.Forms.ToolStripStatusLabel dpiStatusLabel;
    private System.Windows.Forms.ToolStripStatusLabel unitStatusLabel;
    private System.Windows.Forms.ToolStripStatusLabel positionStatusLabel;
    private System.Windows.Forms.ToolStripStatusLabel originStatusLabel;
    private System.Windows.Forms.ToolStripStatusLabel extensionStatusLabel;
    private System.Windows.Forms.SplitContainer splitContainer;
    private DotS.ImageBox rulerImageBox;
    private System.Windows.Forms.SplitContainer rightSplitContainer;
    private System.Windows.Forms.TableLayoutPanel optionsPanel;
    private System.Windows.Forms.CheckBox showHorizontalCheckBox;
    private System.Windows.Forms.CheckBox showVerticalCheckBox;
    private System.Windows.Forms.CheckBox showCursorCheckBox;
    private System.Windows.Forms.CheckBox allowUnitMenuCheckBox;
    private System.Windows.Forms.CheckBox autoCenterCheckBox;
    private System.Windows.Forms.CheckBox virtualModeCheckBox;
    private System.Windows.Forms.CheckBox allowOverscrollCheckBox;
    private System.Windows.Forms.CheckBox extensionDemoCheckBox;
    private System.Windows.Forms.Label unitLabel;
    private System.Windows.Forms.ComboBox unitComboBox;
    private System.Windows.Forms.Label sizeModeLabel;
    private System.Windows.Forms.ComboBox sizeModeComboBox;
    private System.Windows.Forms.Label outerBorderLabel;
    private System.Windows.Forms.ComboBox outerBorderComboBox;
    private System.Windows.Forms.Label innerBorderLabel;
    private System.Windows.Forms.ComboBox innerBorderComboBox;
    private System.Windows.Forms.Label dpiXLabel;
    private System.Windows.Forms.NumericUpDown dpiXNumericUpDown;
    private System.Windows.Forms.Label dpiYLabel;
    private System.Windows.Forms.NumericUpDown dpiYNumericUpDown;
    private System.Windows.Forms.Label rulerSizeLabel;
    private System.Windows.Forms.NumericUpDown rulerSizeNumericUpDown;
    private System.Windows.Forms.Label overscrollMinVisibleLabel;
    private System.Windows.Forms.NumericUpDown overscrollMinVisibleNumericUpDown;
    private System.Windows.Forms.Label zoomLabel;
    private System.Windows.Forms.NumericUpDown zoomNumericUpDown;
    private System.Windows.Forms.Label propertyTargetLabel;
    private System.Windows.Forms.ComboBox propertyTargetComboBox;
    private PropertyGrid propertyGrid;
    private System.Windows.Forms.ContextMenuStrip hostImageContextMenu;
    private System.Windows.Forms.ToolStripMenuItem hostMenuTitleItem;
    private System.Windows.Forms.ToolStripSeparator hostMenuSeparator;
    private System.Windows.Forms.ToolStripMenuItem resetZoomMenuItem;
  }
}
