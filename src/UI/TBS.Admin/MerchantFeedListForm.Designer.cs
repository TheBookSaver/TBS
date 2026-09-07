namespace TBS.Admin;

partial class MerchantFeedListForm
{
    private System.ComponentModel.IContainer components = null;

    private DataGridView feedsGridView;
    private DataGridViewTextBoxColumn nameColumn;
    private DataGridViewTextBoxColumn baseUrlColumn;
    private DataGridViewTextBoxColumn formatColumn;
    private DataGridViewTextBoxColumn providerTypeColumn;
    private DataGridViewCheckBoxColumn isActiveColumn;
    private Button addButton;
    private Button editButton;
    private Button deleteButton;
    private Button refreshButton;
    private Button closeButton;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components != null) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        feedsGridView = new DataGridView();
        nameColumn = new DataGridViewTextBoxColumn();
        baseUrlColumn = new DataGridViewTextBoxColumn();
        formatColumn = new DataGridViewTextBoxColumn();
        providerTypeColumn = new DataGridViewTextBoxColumn();
        isActiveColumn = new DataGridViewCheckBoxColumn();
        addButton = new Button();
        editButton = new Button();
        deleteButton = new Button();
        refreshButton = new Button();
        closeButton = new Button();
        ((System.ComponentModel.ISupportInitialize)feedsGridView).BeginInit();
        SuspendLayout();
        //
        // feedsGridView
        //
        feedsGridView.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        feedsGridView.AllowUserToAddRows = false;
        feedsGridView.AllowUserToDeleteRows = false;
        feedsGridView.AutoGenerateColumns = false;
        feedsGridView.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        feedsGridView.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        feedsGridView.Columns.AddRange(new DataGridViewColumn[] { nameColumn, baseUrlColumn, formatColumn, providerTypeColumn, isActiveColumn });
        feedsGridView.Location = new Point(12, 12);
        feedsGridView.MultiSelect = false;
        feedsGridView.Name = "feedsGridView";
        feedsGridView.ReadOnly = true;
        feedsGridView.RowTemplate.Height = 28;
        feedsGridView.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        feedsGridView.Size = new Size(860, 480);
        feedsGridView.TabIndex = 0;
        feedsGridView.CellDoubleClick += FeedsGridView_CellDoubleClick;
        //
        // nameColumn
        //
        nameColumn.DataPropertyName = "Name";
        nameColumn.HeaderText = "Name";
        nameColumn.Name = "nameColumn";
        //
        // baseUrlColumn
        //
        baseUrlColumn.DataPropertyName = "BaseUrl";
        baseUrlColumn.HeaderText = "Base URL";
        baseUrlColumn.Name = "baseUrlColumn";
        //
        // formatColumn
        //
        formatColumn.DataPropertyName = "Format";
        formatColumn.HeaderText = "Format";
        formatColumn.Name = "formatColumn";
        formatColumn.Width = 90;
        //
        // providerTypeColumn
        //
        providerTypeColumn.DataPropertyName = "ProviderType";
        providerTypeColumn.HeaderText = "Provider Type";
        providerTypeColumn.Name = "providerTypeColumn";
        providerTypeColumn.Width = 120;
        //
        // isActiveColumn
        //
        isActiveColumn.DataPropertyName = "IsActive";
        isActiveColumn.HeaderText = "Active";
        isActiveColumn.Name = "isActiveColumn";
        isActiveColumn.Width = 70;
        //
        // addButton
        //
        addButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        addButton.Location = new Point(12, 500);
        addButton.Name = "addButton";
        addButton.Size = new Size(90, 34);
        addButton.TabIndex = 1;
        addButton.Text = "Add";
        addButton.Click += AddButton_Click;
        //
        // editButton
        //
        editButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        editButton.Location = new Point(110, 500);
        editButton.Name = "editButton";
        editButton.Size = new Size(90, 34);
        editButton.TabIndex = 2;
        editButton.Text = "Edit";
        editButton.Click += EditButton_Click;
        //
        // deleteButton
        //
        deleteButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        deleteButton.Location = new Point(208, 500);
        deleteButton.Name = "deleteButton";
        deleteButton.Size = new Size(90, 34);
        deleteButton.TabIndex = 3;
        deleteButton.Text = "Delete";
        deleteButton.Click += DeleteButton_Click;
        //
        // refreshButton
        //
        refreshButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        refreshButton.Location = new Point(306, 500);
        refreshButton.Name = "refreshButton";
        refreshButton.Size = new Size(90, 34);
        refreshButton.TabIndex = 4;
        refreshButton.Text = "Refresh";
        refreshButton.Click += RefreshButton_Click;
        //
        // closeButton
        //
        closeButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        closeButton.DialogResult = DialogResult.Cancel;
        closeButton.Location = new Point(782, 500);
        closeButton.Name = "closeButton";
        closeButton.Size = new Size(90, 34);
        closeButton.TabIndex = 5;
        closeButton.Text = "Close";
        //
        // MerchantFeedListForm
        //
        AutoScaleDimensions = new SizeF(8F, 20F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(884, 550);
        Controls.Add(feedsGridView);
        Controls.Add(addButton);
        Controls.Add(editButton);
        Controls.Add(deleteButton);
        Controls.Add(refreshButton);
        Controls.Add(closeButton);
        MinimumSize = new Size(600, 400);
        Name = "MerchantFeedListForm";
        StartPosition = FormStartPosition.CenterParent;
        ((System.ComponentModel.ISupportInitialize)feedsGridView).EndInit();
        ResumeLayout(false);
    }
}
