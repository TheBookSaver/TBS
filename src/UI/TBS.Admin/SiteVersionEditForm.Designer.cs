namespace TBS.Admin;

partial class SiteVersionEditForm
{
    private System.ComponentModel.IContainer components = null;

    private Label codeLabel;
    private TextBox codeTextBox;
    private Label nameLabel;
    private TextBox nameTextBox;
    private Button okButton;
    private Button cancelButton;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components != null) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        codeLabel = new Label();
        codeTextBox = new TextBox();
        nameLabel = new Label();
        nameTextBox = new TextBox();
        okButton = new Button();
        cancelButton = new Button();
        SuspendLayout();
        //
        // codeLabel
        //
        codeLabel.AutoSize = true;
        codeLabel.Location = new Point(16, 18);
        codeLabel.Name = "codeLabel";
        codeLabel.Size = new Size(39, 20);
        codeLabel.TabIndex = 0;
        codeLabel.Text = "Code";
        //
        // codeTextBox
        //
        codeTextBox.CharacterCasing = CharacterCasing.Upper;
        codeTextBox.Location = new Point(120, 15);
        codeTextBox.MaxLength = 2;
        codeTextBox.Name = "codeTextBox";
        codeTextBox.Size = new Size(100, 27);
        codeTextBox.TabIndex = 1;
        //
        // nameLabel
        //
        nameLabel.AutoSize = true;
        nameLabel.Location = new Point(16, 58);
        nameLabel.Name = "nameLabel";
        nameLabel.Size = new Size(42, 20);
        nameLabel.TabIndex = 2;
        nameLabel.Text = "Name";
        //
        // nameTextBox
        //
        nameTextBox.Location = new Point(120, 55);
        nameTextBox.Name = "nameTextBox";
        nameTextBox.Size = new Size(320, 27);
        nameTextBox.TabIndex = 3;
        //
        // okButton
        //
        okButton.DialogResult = DialogResult.OK;
        okButton.Location = new Point(280, 100);
        okButton.Name = "okButton";
        okButton.Size = new Size(90, 34);
        okButton.TabIndex = 4;
        okButton.Text = "OK";
        okButton.Click += OkButton_Click;
        //
        // cancelButton
        //
        cancelButton.DialogResult = DialogResult.Cancel;
        cancelButton.Location = new Point(378, 100);
        cancelButton.Name = "cancelButton";
        cancelButton.Size = new Size(90, 34);
        cancelButton.TabIndex = 5;
        cancelButton.Text = "Cancel";
        //
        // SiteVersionEditForm
        //
        AcceptButton = okButton;
        AutoScaleDimensions = new SizeF(8F, 20F);
        AutoScaleMode = AutoScaleMode.Font;
        CancelButton = cancelButton;
        ClientSize = new Size(490, 155);
        Controls.Add(codeLabel);
        Controls.Add(codeTextBox);
        Controls.Add(nameLabel);
        Controls.Add(nameTextBox);
        Controls.Add(okButton);
        Controls.Add(cancelButton);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = "SiteVersionEditForm";
        StartPosition = FormStartPosition.CenterParent;
        ResumeLayout(false);
        PerformLayout();
    }
}
