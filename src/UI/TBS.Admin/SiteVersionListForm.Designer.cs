namespace TBS.Admin;

partial class SiteVersionListForm
{
    private System.ComponentModel.IContainer components = null;

    private DataGridView siteVersionsGridView;
    private DataGridViewTextBoxColumn codeColumn;
    private DataGridViewTextBoxColumn nameColumn;
    private DataGridViewTextBoxColumn createdAtColumn;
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
        siteVersionsGridView = new DataGridView();
        codeColumn = new DataGridViewTextBoxColumn();
        nameColumn = new DataGridViewTextBoxColumn();
        createdAtColumn = new DataGridViewTextBoxColumn();
        addButton = new Button();
        editButton = new Button();
        deleteButton = new Button();
        refreshButton = new Button();
        closeButton = new Button();
        ((System.ComponentModel.ISupportInitialize)siteVersionsGridView).BeginInit();
        SuspendLayout();
        //
        // siteVersionsGridView
        //
        siteVersionsGridView.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        siteVersionsGridView.AllowUserToAddRows = false;
        siteVersionsGridView.AllowUserToDeleteRows = false;
        siteVersionsGridView.AutoGenerateColumns = false;
        siteVersionsGridView.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        siteVersionsGridView.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        siteVersionsGridView.Columns.AddRange(new DataGridViewColumn[] { codeColumn, nameColumn, createdAtColumn });
        siteVersionsGridView.Location = new Point(12, 12);
        siteVersionsGridView.MultiSelect = false;
        siteVersionsGridView.Name = "siteVersionsGridView";
        siteVersionsGridView.ReadOnly = true;
        siteVersionsGridView.RowTemplate.Height = 28;
        siteVersionsGridView.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        siteVersionsGridView.Size = new Size(860, 480);
        siteVersionsGridView.TabIndex = 0;
        siteVersionsGridView.CellDoubleClick += SiteVersionsGridView_CellDoubleClick;
        //
        // codeColumn
        //
        codeColumn.DataPropertyName = "Code";
        codeColumn.HeaderText = "Code";
        codeColumn.Name = "codeColumn";
        codeColumn.Width = 60;
        //
        // nameColumn
        //
        nameColumn.DataPropertyName = "Name";
        nameColumn.HeaderText = "Name";
        nameColumn.Name = "nameColumn";
        //
        // createdAtColumn
        //
        createdAtColumn.DataPropertyName = "CreatedAt";
        createdAtColumn.HeaderText = "Created At";
        createdAtColumn.Name = "createdAtColumn";
        createdAtColumn.Width = 160;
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
        // SiteVersionListForm
        //
        AutoScaleDimensions = new SizeF(8F, 20F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(884, 550);
        Controls.Add(siteVersionsGridView);
        Controls.Add(addButton);
        Controls.Add(editButton);
        Controls.Add(deleteButton);
        Controls.Add(refreshButton);
        Controls.Add(closeButton);
        MinimumSize = new Size(600, 400);
        Name = "SiteVersionListForm";
        StartPosition = FormStartPosition.CenterParent;
        Text = "Manage Markets";
        ((System.ComponentModel.ISupportInitialize)siteVersionsGridView).EndInit();
        ResumeLayout(false);
    }
}
