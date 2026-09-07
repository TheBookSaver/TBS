namespace TBS.Admin;

partial class PromotionRuleEditForm
{
    private System.ComponentModel.IContainer components = null;

    private Label nameLabel;
    private TextBox nameTextBox;
    private Label kindLabel;
    private ComboBox kindComboBox;
    private Label includeLabel;
    private CheckBox includeCheckBox;
    private Label textValueLabel;
    private TextBox textValueTextBox;
    private Label numericValueLabel;
    private NumericUpDown numericValueNumericUpDown;
    private Label isActiveLabel;
    private CheckBox isActiveCheckBox;
    private Button okButton;
    private Button cancelButton;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components != null) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        nameLabel = new Label();
        nameTextBox = new TextBox();
        kindLabel = new Label();
        kindComboBox = new ComboBox();
        includeLabel = new Label();
        includeCheckBox = new CheckBox();
        textValueLabel = new Label();
        textValueTextBox = new TextBox();
        numericValueLabel = new Label();
        numericValueNumericUpDown = new NumericUpDown();
        isActiveLabel = new Label();
        isActiveCheckBox = new CheckBox();
        okButton = new Button();
        cancelButton = new Button();
        ((System.ComponentModel.ISupportInitialize)numericValueNumericUpDown).BeginInit();
        SuspendLayout();
        //
        // nameLabel
        //
        nameLabel.AutoSize = true;
        nameLabel.Location = new Point(16, 20);
        nameLabel.Text = "Name";
        //
        // nameTextBox
        //
        nameTextBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        nameTextBox.Location = new Point(160, 17);
        nameTextBox.Name = "nameTextBox";
        nameTextBox.Size = new Size(340, 27);
        //
        // kindLabel
        //
        kindLabel.AutoSize = true;
        kindLabel.Location = new Point(16, 60);
        kindLabel.Text = "Kind";
        //
        // kindComboBox
        //
        kindComboBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        kindComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        kindComboBox.Location = new Point(160, 57);
        kindComboBox.Name = "kindComboBox";
        kindComboBox.Size = new Size(340, 28);
        //
        // includeLabel
        //
        includeLabel.AutoSize = true;
        includeLabel.Location = new Point(16, 100);
        includeLabel.Text = "Include (vs Exclude)";
        //
        // includeCheckBox
        //
        includeCheckBox.Location = new Point(160, 98);
        includeCheckBox.Name = "includeCheckBox";
        includeCheckBox.Size = new Size(20, 20);
        //
        // textValueLabel
        //
        textValueLabel.AutoSize = true;
        textValueLabel.Location = new Point(16, 140);
        textValueLabel.Text = "Value (text)";
        textValueLabel.Visible = false;
        //
        // textValueTextBox
        //
        textValueTextBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        textValueTextBox.Location = new Point(160, 137);
        textValueTextBox.Name = "textValueTextBox";
        textValueTextBox.Size = new Size(340, 27);
        textValueTextBox.Visible = false;
        //
        // numericValueLabel
        //
        numericValueLabel.AutoSize = true;
        numericValueLabel.Location = new Point(16, 140);
        numericValueLabel.Text = "Value (numeric)";
        numericValueLabel.Visible = false;
        //
        // numericValueNumericUpDown
        //
        numericValueNumericUpDown.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        numericValueNumericUpDown.Location = new Point(160, 137);
        numericValueNumericUpDown.Maximum = 100_000_000;
        numericValueNumericUpDown.Name = "numericValueNumericUpDown";
        numericValueNumericUpDown.Size = new Size(200, 27);
        numericValueNumericUpDown.Visible = false;
        //
        // isActiveLabel
        //
        isActiveLabel.AutoSize = true;
        isActiveLabel.Location = new Point(16, 180);
        isActiveLabel.Text = "Active";
        //
        // isActiveCheckBox
        //
        isActiveCheckBox.Location = new Point(160, 178);
        isActiveCheckBox.Name = "isActiveCheckBox";
        isActiveCheckBox.Size = new Size(20, 20);
        //
        // okButton
        //
        okButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        okButton.DialogResult = DialogResult.OK;
        okButton.Location = new Point(310, 224);
        okButton.Name = "okButton";
        okButton.Size = new Size(90, 34);
        okButton.Text = "OK";
        okButton.Click += OkButton_Click;
        //
        // cancelButton
        //
        cancelButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        cancelButton.DialogResult = DialogResult.Cancel;
        cancelButton.Location = new Point(410, 224);
        cancelButton.Name = "cancelButton";
        cancelButton.Size = new Size(90, 34);
        cancelButton.Text = "Cancel";
        //
        // PromotionRuleEditForm
        //
        AutoScaleDimensions = new SizeF(8F, 20F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(516, 274);
        Controls.Add(nameLabel);
        Controls.Add(nameTextBox);
        Controls.Add(kindLabel);
        Controls.Add(kindComboBox);
        Controls.Add(includeLabel);
        Controls.Add(includeCheckBox);
        Controls.Add(textValueLabel);
        Controls.Add(textValueTextBox);
        Controls.Add(numericValueLabel);
        Controls.Add(numericValueNumericUpDown);
        Controls.Add(isActiveLabel);
        Controls.Add(isActiveCheckBox);
        Controls.Add(okButton);
        Controls.Add(cancelButton);
        AcceptButton = okButton;
        CancelButton = cancelButton;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = "PromotionRuleEditForm";
        StartPosition = FormStartPosition.CenterParent;
        ((System.ComponentModel.ISupportInitialize)numericValueNumericUpDown).EndInit();
        ResumeLayout(false);
        PerformLayout();
    }
}
