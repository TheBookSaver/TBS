namespace TBS.Admin;

partial class MainForm
{
    private System.ComponentModel.IContainer components = null;
    private Button merchantManagementButton;
    private Button manageMarketsButton;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components != null) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        merchantManagementButton = new Button();
        manageMarketsButton = new Button();
        SuspendLayout();
        // 
        // merchantManagementButton
        // 
        merchantManagementButton.AutoSize = true;
        merchantManagementButton.Location = new Point(24, 24);
        merchantManagementButton.Name = "merchantManagementButton";
        merchantManagementButton.Size = new Size(200, 50);
        merchantManagementButton.TabIndex = 0;
        merchantManagementButton.Text = "Merchant Management";
        merchantManagementButton.Click += MerchantManagementButton_Click;
        // 
        // manageMarketsButton
        // 
        manageMarketsButton.AutoSize = true;
        manageMarketsButton.Location = new Point(24, 92);
        manageMarketsButton.Name = "manageMarketsButton";
        manageMarketsButton.Size = new Size(200, 50);
        manageMarketsButton.TabIndex = 1;
        manageMarketsButton.Text = "Manage Markets";
        manageMarketsButton.Click += ManageMarketsButton_Click;
        // 
        // MainForm
        // 
        AutoScaleDimensions = new SizeF(8F, 20F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1099, 626);
        Controls.Add(merchantManagementButton);
        Controls.Add(manageMarketsButton);
        Name = "MainForm";
        ResumeLayout(false);
        PerformLayout();
    }
}
