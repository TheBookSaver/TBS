namespace TBS.Admin;

partial class MerchantFeedEditForm
{
    private System.ComponentModel.IContainer components = null;

    private Label nameLabel;
    private TextBox nameTextBox;
    private Label urlLabel;
    private TextBox urlTextBox;
    private Button parseUrlButton;
    private Label baseUrlLabel;
    private TextBox baseUrlTextBox;
    private Label settingsLabel;
    private DataGridView settingsGridView;
    private DataGridViewTextBoxColumn keyColumn;
    private DataGridViewTextBoxColumn valueColumn;
    private Label formatLabel;
    private TextBox formatTextBox;
    private CheckBox isActiveCheckBox;
    private Label schemaLabel;
    private ComboBox schemaComboBox;
    private Button okButton;
    private Button cancelButton;
    private Panel panelFeedPreview;
    private TextBox previewTextBox;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components != null) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        nameLabel = new Label();
        nameTextBox = new TextBox();
        urlLabel = new Label();
        urlTextBox = new TextBox();
        parseUrlButton = new Button();
        baseUrlLabel = new Label();
        baseUrlTextBox = new TextBox();
        settingsLabel = new Label();
        settingsGridView = new DataGridView();
        keyColumn = new DataGridViewTextBoxColumn();
        valueColumn = new DataGridViewTextBoxColumn();
        formatLabel = new Label();
        formatTextBox = new TextBox();
        isActiveCheckBox = new CheckBox();
        schemaLabel = new Label();
        schemaComboBox = new ComboBox();
        okButton = new Button();
        cancelButton = new Button();
        panelFeedPreview = new Panel();
        previewTextBox = new TextBox();
        panelPreviewControl = new Panel();
        buttonNextPage = new Button();
        previewButton = new Button();
        panelDBValues = new Panel();
        pagingStartValueNumericUpDown = new NumericUpDown();
        label2 = new Label();
        pagingParamNameTextBox = new TextBox();
        label1 = new Label();
        providerTypeComboBox = new ComboBox();
        label3 = new Label();
        pageDelayMsNumericUpDown = new NumericUpDown();
        label4 = new Label();
        errorCooldownMsNumericUpDown = new NumericUpDown();
        label5 = new Label();
        maxRetriesNumericUpDown = new NumericUpDown();
        label6 = new Label();
        maxPagesNumericUpDown = new NumericUpDown();
        label7 = new Label();
        ((System.ComponentModel.ISupportInitialize)settingsGridView).BeginInit();
        panelFeedPreview.SuspendLayout();
        panelPreviewControl.SuspendLayout();
        panelDBValues.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)pagingStartValueNumericUpDown).BeginInit();
        ((System.ComponentModel.ISupportInitialize)pageDelayMsNumericUpDown).BeginInit();
        ((System.ComponentModel.ISupportInitialize)errorCooldownMsNumericUpDown).BeginInit();
        ((System.ComponentModel.ISupportInitialize)maxRetriesNumericUpDown).BeginInit();
        ((System.ComponentModel.ISupportInitialize)maxPagesNumericUpDown).BeginInit();
        SuspendLayout();
        // 
        // nameLabel
        // 
        nameLabel.AutoSize = true;
        nameLabel.Location = new Point(22, 23);
        nameLabel.Name = "nameLabel";
        nameLabel.Size = new Size(49, 20);
        nameLabel.TabIndex = 0;
        nameLabel.Text = "Name";
        // 
        // nameTextBox
        // 
        nameTextBox.Location = new Point(188, 20);
        nameTextBox.Name = "nameTextBox";
        nameTextBox.Size = new Size(420, 27);
        nameTextBox.TabIndex = 1;
        // 
        // urlLabel
        // 
        urlLabel.AutoSize = true;
        urlLabel.Location = new Point(22, 63);
        urlLabel.Name = "urlLabel";
        urlLabel.Size = new Size(62, 20);
        urlLabel.TabIndex = 2;
        urlLabel.Text = "Full URL";
        // 
        // urlTextBox
        // 
        urlTextBox.Location = new Point(188, 60);
        urlTextBox.Multiline = true;
        urlTextBox.Name = "urlTextBox";
        urlTextBox.ScrollBars = ScrollBars.Vertical;
        urlTextBox.Size = new Size(420, 60);
        urlTextBox.TabIndex = 3;
        urlTextBox.Leave += UrlTextBox_Leave;
        // 
        // parseUrlButton
        // 
        parseUrlButton.Location = new Point(188, 127);
        parseUrlButton.Name = "parseUrlButton";
        parseUrlButton.Size = new Size(110, 32);
        parseUrlButton.TabIndex = 4;
        parseUrlButton.Text = "Parse URL";
        parseUrlButton.Click += ParseUrlButton_Click;
        // 
        // baseUrlLabel
        // 
        baseUrlLabel.AutoSize = true;
        baseUrlLabel.Location = new Point(22, 171);
        baseUrlLabel.Name = "baseUrlLabel";
        baseUrlLabel.Size = new Size(70, 20);
        baseUrlLabel.TabIndex = 5;
        baseUrlLabel.Text = "Base URL";
        // 
        // baseUrlTextBox
        // 
        baseUrlTextBox.Location = new Point(188, 168);
        baseUrlTextBox.Name = "baseUrlTextBox";
        baseUrlTextBox.ReadOnly = true;
        baseUrlTextBox.Size = new Size(420, 27);
        baseUrlTextBox.TabIndex = 6;
        // 
        // settingsLabel
        // 
        settingsLabel.AutoSize = true;
        settingsLabel.Location = new Point(22, 297);
        settingsLabel.Name = "settingsLabel";
        settingsLabel.Size = new Size(150, 20);
        settingsLabel.TabIndex = 7;
        settingsLabel.Text = "Settings (Key / Value)";
        // 
        // settingsGridView
        // 
        settingsGridView.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        settingsGridView.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        settingsGridView.Columns.AddRange(new DataGridViewColumn[] { keyColumn, valueColumn });
        settingsGridView.Location = new Point(188, 297);
        settingsGridView.Name = "settingsGridView";
        settingsGridView.RowTemplate.Height = 28;
        settingsGridView.SelectionMode = DataGridViewSelectionMode.CellSelect;
        settingsGridView.Size = new Size(420, 276);
        settingsGridView.TabIndex = 8;
        // 
        // keyColumn
        // 
        keyColumn.HeaderText = "Key";
        keyColumn.Name = "keyColumn";
        // 
        // valueColumn
        // 
        valueColumn.HeaderText = "Value";
        valueColumn.Name = "valueColumn";
        // 
        // formatLabel
        // 
        formatLabel.AutoSize = true;
        formatLabel.Location = new Point(22, 215);
        formatLabel.Name = "formatLabel";
        formatLabel.Size = new Size(56, 20);
        formatLabel.TabIndex = 9;
        formatLabel.Text = "Format";
        // 
        // formatTextBox
        // 
        formatTextBox.Location = new Point(188, 212);
        formatTextBox.Name = "formatTextBox";
        formatTextBox.Size = new Size(150, 27);
        formatTextBox.TabIndex = 10;
        // 
        // isActiveCheckBox
        // 
        isActiveCheckBox.AutoSize = true;
        isActiveCheckBox.Checked = true;
        isActiveCheckBox.CheckState = CheckState.Checked;
        isActiveCheckBox.Location = new Point(188, 254);
        isActiveCheckBox.Name = "isActiveCheckBox";
        isActiveCheckBox.Size = new Size(69, 24);
        isActiveCheckBox.TabIndex = 11;
        isActiveCheckBox.Text = "Active";
        // 
        // okButton
        // 
        okButton.DialogResult = DialogResult.OK;
        okButton.Location = new Point(394, 935);
        okButton.Name = "okButton";
        okButton.Size = new Size(90, 34);
        okButton.TabIndex = 12;
        okButton.Text = "OK";
        okButton.Click += OkButton_Click;
        // 
        // cancelButton
        // 
        cancelButton.DialogResult = DialogResult.Cancel;
        cancelButton.Location = new Point(507, 935);
        cancelButton.Name = "cancelButton";
        cancelButton.Size = new Size(90, 34);
        cancelButton.TabIndex = 13;
        cancelButton.Text = "Cancel";
        // 
        // panelFeedPreview
        // 
        panelFeedPreview.BorderStyle = BorderStyle.Fixed3D;
        panelFeedPreview.Controls.Add(previewTextBox);
        panelFeedPreview.Controls.Add(panelPreviewControl);
        panelFeedPreview.Dock = DockStyle.Fill;
        panelFeedPreview.Location = new Point(627, 0);
        panelFeedPreview.Name = "panelFeedPreview";
        panelFeedPreview.Padding = new Padding(4);
        panelFeedPreview.Size = new Size(625, 941);
        panelFeedPreview.TabIndex = 15;
        // 
        // previewTextBox
        // 
        previewTextBox.Dock = DockStyle.Fill;
        previewTextBox.Font = new Font("Consolas", 9F);
        previewTextBox.Location = new Point(4, 48);
        previewTextBox.Multiline = true;
        previewTextBox.Name = "previewTextBox";
        previewTextBox.ReadOnly = true;
        previewTextBox.ScrollBars = ScrollBars.Both;
        previewTextBox.Size = new Size(613, 885);
        previewTextBox.TabIndex = 0;
        previewTextBox.WordWrap = false;
        // 
        // panelPreviewControl
        // 
        panelPreviewControl.Controls.Add(buttonNextPage);
        panelPreviewControl.Controls.Add(previewButton);
        panelPreviewControl.Dock = DockStyle.Top;
        panelPreviewControl.Location = new Point(4, 4);
        panelPreviewControl.Name = "panelPreviewControl";
        panelPreviewControl.Size = new Size(613, 44);
        panelPreviewControl.TabIndex = 15;
        // 
        // buttonNextPage
        // 
        buttonNextPage.Enabled = false;
        buttonNextPage.Location = new Point(134, 4);
        buttonNextPage.Name = "buttonNextPage";
        buttonNextPage.Size = new Size(110, 34);
        buttonNextPage.TabIndex = 1;
        buttonNextPage.Text = "Next Page";
        buttonNextPage.Click += buttonNextPage_Click;
        // 
        // previewButton
        // 
        previewButton.Location = new Point(7, 4);
        previewButton.Name = "previewButton";
        previewButton.Size = new Size(110, 34);
        previewButton.TabIndex = 0;
        previewButton.Text = "Preview";
        previewButton.Click += previewButton_Click_1;
        // 
        // panelDBValues
        // 
        panelDBValues.Controls.Add(pagingStartValueNumericUpDown);
        panelDBValues.Controls.Add(label2);
        panelDBValues.Controls.Add(pagingParamNameTextBox);
        panelDBValues.Controls.Add(label1);
        panelDBValues.Controls.Add(providerTypeComboBox);
        panelDBValues.Controls.Add(label3);
        panelDBValues.Controls.Add(schemaComboBox);
        panelDBValues.Controls.Add(schemaLabel);
        panelDBValues.Controls.Add(pageDelayMsNumericUpDown);
        panelDBValues.Controls.Add(label4);
        panelDBValues.Controls.Add(errorCooldownMsNumericUpDown);
        panelDBValues.Controls.Add(label5);
        panelDBValues.Controls.Add(maxRetriesNumericUpDown);
        panelDBValues.Controls.Add(label6);
        panelDBValues.Controls.Add(maxPagesNumericUpDown);
        panelDBValues.Controls.Add(label7);
        panelDBValues.Controls.Add(nameLabel);
        panelDBValues.Controls.Add(cancelButton);
        panelDBValues.Controls.Add(nameTextBox);
        panelDBValues.Controls.Add(okButton);
        panelDBValues.Controls.Add(urlLabel);
        panelDBValues.Controls.Add(isActiveCheckBox);
        panelDBValues.Controls.Add(urlTextBox);
        panelDBValues.Controls.Add(formatTextBox);
        panelDBValues.Controls.Add(parseUrlButton);
        panelDBValues.Controls.Add(formatLabel);
        panelDBValues.Controls.Add(baseUrlLabel);
        panelDBValues.Controls.Add(settingsGridView);
        panelDBValues.Controls.Add(baseUrlTextBox);
        panelDBValues.Controls.Add(settingsLabel);
        panelDBValues.Dock = DockStyle.Left;
        panelDBValues.Location = new Point(0, 0);
        panelDBValues.Name = "panelDBValues";
        panelDBValues.Size = new Size(627, 941);
        panelDBValues.TabIndex = 16;
        // 
        // pagingStartValueNumericUpDown
        // 
        pagingStartValueNumericUpDown.Location = new Point(188, 645);
        pagingStartValueNumericUpDown.Maximum = new decimal(new int[] { 1000000, 0, 0, 0 });
        pagingStartValueNumericUpDown.Name = "pagingStartValueNumericUpDown";
        pagingStartValueNumericUpDown.Size = new Size(120, 27);
        pagingStartValueNumericUpDown.TabIndex = 18;
        // 
        // label2
        // 
        label2.AutoSize = true;
        label2.Location = new Point(22, 645);
        label2.Name = "label2";
        label2.Size = new Size(89, 20);
        label2.TabIndex = 17;
        label2.Text = "Paging Start";
        // 
        // pagingParamNameTextBox
        // 
        pagingParamNameTextBox.Location = new Point(188, 595);
        pagingParamNameTextBox.Name = "pagingParamNameTextBox";
        pagingParamNameTextBox.Size = new Size(420, 27);
        pagingParamNameTextBox.TabIndex = 16;
        // 
        // label1
        // 
        label1.AutoSize = true;
        label1.Location = new Point(22, 595);
        label1.Name = "label1";
        label1.Size = new Size(99, 20);
        label1.TabIndex = 14;
        label1.Text = "Paging Param";
        // 
        // providerTypeComboBox
        // 
        providerTypeComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        providerTypeComboBox.Items.AddRange(new object[] { "GenericCsv", "Amazon", "GoogleShopping" });
        providerTypeComboBox.Location = new Point(188, 695);
        providerTypeComboBox.Name = "providerTypeComboBox";
        providerTypeComboBox.Size = new Size(200, 28);
        providerTypeComboBox.TabIndex = 19;
        // 
        // label3
        // 
        label3.AutoSize = true;
        label3.Location = new Point(22, 698);
        label3.Name = "label3";
        label3.Size = new Size(96, 20);
        label3.TabIndex = 20;
        label3.Text = "Provider Type";
        //
        // schemaLabel
        //
        schemaLabel.AutoSize = true;
        schemaLabel.Location = new Point(22, 737);
        schemaLabel.Name = "schemaLabel";
        schemaLabel.Size = new Size(57, 20);
        schemaLabel.TabIndex = 29;
        schemaLabel.Text = "Schema";
        //
        // schemaComboBox
        //
        schemaComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        schemaComboBox.Location = new Point(188, 734);
        schemaComboBox.Name = "schemaComboBox";
        schemaComboBox.Size = new Size(420, 28);
        schemaComboBox.TabIndex = 30;
        schemaComboBox.DisplayMember = "Name";
        // 
        // pageDelayMsNumericUpDown
        // 
        pageDelayMsNumericUpDown.Location = new Point(188, 775);        pageDelayMsNumericUpDown.Location = new Point(188, 775);
        pageDelayMsNumericUpDown.Maximum = new decimal(new int[] { 600000, 0, 0, 0 });
        pageDelayMsNumericUpDown.Name = "pageDelayMsNumericUpDown";
        pageDelayMsNumericUpDown.Size = new Size(120, 27);
        pageDelayMsNumericUpDown.TabIndex = 21;
        pageDelayMsNumericUpDown.Value = new decimal(new int[] { 300, 0, 0, 0 });
        // 
        // label4
        // 
        label4.AutoSize = true;
        label4.Location = new Point(22, 777);
        label4.Name = "label4";
        label4.Size = new Size(150, 20);
        label4.TabIndex = 22;
        label4.Text = "Page Delay (ms)";
        // 
        // errorCooldownMsNumericUpDown
        // 
        errorCooldownMsNumericUpDown.Location = new Point(188, 815);
        errorCooldownMsNumericUpDown.Maximum = new decimal(new int[] { 600000, 0, 0, 0 });
        errorCooldownMsNumericUpDown.Name = "errorCooldownMsNumericUpDown";
        errorCooldownMsNumericUpDown.Size = new Size(120, 27);
        errorCooldownMsNumericUpDown.TabIndex = 23;
        errorCooldownMsNumericUpDown.Value = new decimal(new int[] { 2000, 0, 0, 0 });
        // 
        // label5
        // 
        label5.AutoSize = true;
        label5.Location = new Point(22, 817);
        label5.Name = "label5";
        label5.Size = new Size(180, 20);
        label5.TabIndex = 24;
        label5.Text = "Error Cooldown (ms)";
        // 
        // maxRetriesNumericUpDown
        // 
        maxRetriesNumericUpDown.Location = new Point(188, 855);
        maxRetriesNumericUpDown.Maximum = new decimal(new int[] { 20, 0, 0, 0 });
        maxRetriesNumericUpDown.Name = "maxRetriesNumericUpDown";
        maxRetriesNumericUpDown.Size = new Size(120, 27);
        maxRetriesNumericUpDown.TabIndex = 25;
        maxRetriesNumericUpDown.Value = new decimal(new int[] { 3, 0, 0, 0 });
        // 
        // label6
        // 
        label6.AutoSize = true;
        label6.Location = new Point(22, 857);
        label6.Name = "label6";
        label6.Size = new Size(96, 20);
        label6.TabIndex = 26;
        label6.Text = "Max Retries";
        // 
        // maxPagesNumericUpDown
        // 
        maxPagesNumericUpDown.Location = new Point(188, 895);
        maxPagesNumericUpDown.Maximum = new decimal(new int[] { 100000, 0, 0, 0 });
        maxPagesNumericUpDown.Name = "maxPagesNumericUpDown";
        maxPagesNumericUpDown.Size = new Size(120, 27);
        maxPagesNumericUpDown.TabIndex = 27;
        maxPagesNumericUpDown.Value = new decimal(new int[] { 500, 0, 0, 0 });
        // 
        // label7
        // 
        label7.AutoSize = true;
        label7.Location = new Point(22, 897);
        label7.Name = "label7";
        label7.Size = new Size(90, 20);
        label7.TabIndex = 28;
        label7.Text = "Max Pages";
        // 
        // MerchantFeedEditForm
        // 
        AcceptButton = okButton;
        AutoScaleDimensions = new SizeF(8F, 20F);
        AutoScaleMode = AutoScaleMode.Font;
        CancelButton = cancelButton;
        ClientSize = new Size(1252, 981);
        Controls.Add(panelFeedPreview);
        Controls.Add(panelDBValues);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = "MerchantFeedEditForm";
        StartPosition = FormStartPosition.CenterParent;
        WindowState = FormWindowState.Maximized;
        ((System.ComponentModel.ISupportInitialize)settingsGridView).EndInit();
        panelFeedPreview.ResumeLayout(false);
        panelFeedPreview.PerformLayout();
        panelPreviewControl.ResumeLayout(false);
        panelDBValues.ResumeLayout(false);
        panelDBValues.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)pagingStartValueNumericUpDown).EndInit();
        ((System.ComponentModel.ISupportInitialize)pageDelayMsNumericUpDown).EndInit();
        ((System.ComponentModel.ISupportInitialize)errorCooldownMsNumericUpDown).EndInit();
        ((System.ComponentModel.ISupportInitialize)maxRetriesNumericUpDown).EndInit();
        ((System.ComponentModel.ISupportInitialize)maxPagesNumericUpDown).EndInit();
        ResumeLayout(false);
    }

    private Panel panelPreviewControl;
    private Button previewButton;
    private Panel panelDBValues;
    private Button buttonNextPage;
    private NumericUpDown pagingStartValueNumericUpDown;
    private Label label2;
    private TextBox pagingParamNameTextBox;
    private Label label1;
    private ComboBox providerTypeComboBox;
    private Label label3;
    private NumericUpDown pageDelayMsNumericUpDown;
    private Label label4;
    private NumericUpDown errorCooldownMsNumericUpDown;
    private Label label5;
    private NumericUpDown maxRetriesNumericUpDown;
    private Label label6;
    private NumericUpDown maxPagesNumericUpDown;
    private Label label7;
}
