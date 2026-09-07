namespace TBS.Admin;

partial class ContactRoleEditForm
{
    private System.ComponentModel.IContainer components = null;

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
        nameLabel = new Label();
        nameTextBox = new TextBox();
        okButton = new Button();
        cancelButton = new Button();
        SuspendLayout();
        //
        // nameLabel
        //
        nameLabel.AutoSize = true;
        nameLabel.Location = new Point(16, 18);
        nameLabel.Name = "nameLabel";
        nameLabel.Size = new Size(42, 20);
        nameLabel.TabIndex = 0;
        nameLabel.Text = "Name";
        //
        // nameTextBox
        //
        nameTextBox.Location = new Point(120, 15);
        nameTextBox.Name = "nameTextBox";
        nameTextBox.Size = new Size(320, 27);
        nameTextBox.TabIndex = 1;
        //
        // okButton
        //
        okButton.DialogResult = DialogResult.OK;
        okButton.Location = new Point(280, 60);
        okButton.Name = "okButton";
        okButton.Size = new Size(90, 34);
        okButton.TabIndex = 2;
        okButton.Text = "OK";
        okButton.Click += OkButton_Click;
        //
        // cancelButton
        //
        cancelButton.DialogResult = DialogResult.Cancel;
        cancelButton.Location = new Point(378, 60);
        cancelButton.Name = "cancelButton";
        cancelButton.Size = new Size(90, 34);
        cancelButton.TabIndex = 3;
        cancelButton.Text = "Cancel";
        //
        // ContactRoleEditForm
        //
        AcceptButton = okButton;
        AutoScaleDimensions = new SizeF(8F, 20F);
        AutoScaleMode = AutoScaleMode.Font;
        CancelButton = cancelButton;
        ClientSize = new Size(490, 115);
        Controls.Add(nameLabel);
        Controls.Add(nameTextBox);
        Controls.Add(okButton);
        Controls.Add(cancelButton);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = "ContactRoleEditForm";
        StartPosition = FormStartPosition.CenterParent;
        ResumeLayout(false);
        PerformLayout();
    }
}
