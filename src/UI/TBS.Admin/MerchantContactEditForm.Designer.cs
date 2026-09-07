namespace TBS.Admin;

partial class MerchantContactEditForm
{
    private System.ComponentModel.IContainer components = null;

    private Label typeLabel;
    private ComboBox typeComboBox;
    private Label valueLabel;
    private TextBox valueTextBox;
    private Label roleLabel;
    private ComboBox roleComboBox;
    private Label personNameLabel;
    private TextBox personNameTextBox;
    private Label departmentLabel;
    private TextBox departmentTextBox;
    private Label notesLabel;
    private TextBox notesTextBox;
    private CheckBox isPrimaryCheckBox;
    private Button okButton;
    private Button cancelButton;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components != null) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        typeLabel = new Label();
        typeComboBox = new ComboBox();
        valueLabel = new Label();
        valueTextBox = new TextBox();
        roleLabel = new Label();
        roleComboBox = new ComboBox();
        personNameLabel = new Label();
        personNameTextBox = new TextBox();
        departmentLabel = new Label();
        departmentTextBox = new TextBox();
        notesLabel = new Label();
        notesTextBox = new TextBox();
        isPrimaryCheckBox = new CheckBox();
        okButton = new Button();
        cancelButton = new Button();
        SuspendLayout();
        //
        // typeLabel
        //
        typeLabel.AutoSize = true;
        typeLabel.Location = new Point(16, 18);
        typeLabel.Name = "typeLabel";
        typeLabel.Size = new Size(38, 20);
        typeLabel.TabIndex = 0;
        typeLabel.Text = "Type";
        //
        // typeComboBox
        //
        typeComboBox.DropDownStyle = ComboBoxStyle.DropDown;
        typeComboBox.Items.AddRange(new object[] { "Email", "Phone", "Fax", "Website", "Skype", "WhatsApp", "Other" });
        typeComboBox.Location = new Point(140, 15);
        typeComboBox.Name = "typeComboBox";
        typeComboBox.Size = new Size(260, 28);
        typeComboBox.TabIndex = 1;
        //
        // valueLabel
        //
        valueLabel.AutoSize = true;
        valueLabel.Location = new Point(16, 58);
        valueLabel.Name = "valueLabel";
        valueLabel.Size = new Size(42, 20);
        valueLabel.TabIndex = 2;
        valueLabel.Text = "Value";
        //
        // valueTextBox
        //
        valueTextBox.Location = new Point(140, 55);
        valueTextBox.Name = "valueTextBox";
        valueTextBox.Size = new Size(260, 27);
        valueTextBox.TabIndex = 3;
        //
        // roleLabel
        //
        roleLabel.AutoSize = true;
        roleLabel.Location = new Point(16, 98);
        roleLabel.Name = "roleLabel";
        roleLabel.Size = new Size(37, 20);
        roleLabel.TabIndex = 4;
        roleLabel.Text = "Role";
        //
        // roleComboBox
        //
        roleComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        roleComboBox.Location = new Point(140, 95);
        roleComboBox.Name = "roleComboBox";
        roleComboBox.Size = new Size(260, 28);
        roleComboBox.TabIndex = 5;
        //
        // personNameLabel
        //
        personNameLabel.AutoSize = true;
        personNameLabel.Location = new Point(16, 138);
        personNameLabel.Name = "personNameLabel";
        personNameLabel.Size = new Size(96, 20);
        personNameLabel.TabIndex = 6;
        personNameLabel.Text = "Person Name";
        //
        // personNameTextBox
        //
        personNameTextBox.Location = new Point(140, 135);
        personNameTextBox.Name = "personNameTextBox";
        personNameTextBox.Size = new Size(260, 27);
        personNameTextBox.TabIndex = 7;
        //
        // departmentLabel
        //
        departmentLabel.AutoSize = true;
        departmentLabel.Location = new Point(16, 178);
        departmentLabel.Name = "departmentLabel";
        departmentLabel.Size = new Size(88, 20);
        departmentLabel.TabIndex = 8;
        departmentLabel.Text = "Department";
        //
        // departmentTextBox
        //
        departmentTextBox.Location = new Point(140, 175);
        departmentTextBox.Name = "departmentTextBox";
        departmentTextBox.Size = new Size(260, 27);
        departmentTextBox.TabIndex = 9;
        //
        // notesLabel
        //
        notesLabel.AutoSize = true;
        notesLabel.Location = new Point(16, 218);
        notesLabel.Name = "notesLabel";
        notesLabel.Size = new Size(45, 20);
        notesLabel.TabIndex = 10;
        notesLabel.Text = "Notes";
        //
        // notesTextBox
        //
        notesTextBox.Location = new Point(140, 215);
        notesTextBox.Multiline = true;
        notesTextBox.Name = "notesTextBox";
        notesTextBox.ScrollBars = ScrollBars.Vertical;
        notesTextBox.Size = new Size(260, 80);
        notesTextBox.TabIndex = 11;
        //
        // isPrimaryCheckBox
        //
        isPrimaryCheckBox.AutoSize = true;
        isPrimaryCheckBox.Location = new Point(140, 305);
        isPrimaryCheckBox.Name = "isPrimaryCheckBox";
        isPrimaryCheckBox.Size = new Size(70, 24);
        isPrimaryCheckBox.TabIndex = 12;
        isPrimaryCheckBox.Text = "Primary";
        //
        // okButton
        //
        okButton.DialogResult = DialogResult.OK;
        okButton.Location = new Point(140, 350);
        okButton.Name = "okButton";
        okButton.Size = new Size(90, 34);
        okButton.TabIndex = 13;
        okButton.Text = "OK";
        okButton.Click += OkButton_Click;
        //
        // cancelButton
        //
        cancelButton.DialogResult = DialogResult.Cancel;
        cancelButton.Location = new Point(238, 350);
        cancelButton.Name = "cancelButton";
        cancelButton.Size = new Size(90, 34);
        cancelButton.TabIndex = 14;
        cancelButton.Text = "Cancel";
        //
        // MerchantContactEditForm
        //
        AcceptButton = okButton;
        AutoScaleDimensions = new SizeF(8F, 20F);
        AutoScaleMode = AutoScaleMode.Font;
        CancelButton = cancelButton;
        ClientSize = new Size(418, 402);
        Controls.Add(typeLabel);
        Controls.Add(typeComboBox);
        Controls.Add(valueLabel);
        Controls.Add(valueTextBox);
        Controls.Add(roleLabel);
        Controls.Add(roleComboBox);
        Controls.Add(personNameLabel);
        Controls.Add(personNameTextBox);
        Controls.Add(departmentLabel);
        Controls.Add(departmentTextBox);
        Controls.Add(notesLabel);
        Controls.Add(notesTextBox);
        Controls.Add(isPrimaryCheckBox);
        Controls.Add(okButton);
        Controls.Add(cancelButton);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = "MerchantContactEditForm";
        StartPosition = FormStartPosition.CenterParent;
        ResumeLayout(false);
        PerformLayout();
    }
}
