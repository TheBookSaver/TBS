namespace TBS.Admin;

partial class ContactRoleListForm
{
    private System.ComponentModel.IContainer components = null;

    private DataGridView rolesGridView;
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
        rolesGridView = new DataGridView();
        nameColumn = new DataGridViewTextBoxColumn();
        createdAtColumn = new DataGridViewTextBoxColumn();
        addButton = new Button();
        editButton = new Button();
        deleteButton = new Button();
        refreshButton = new Button();
        closeButton = new Button();
        ((System.ComponentModel.ISupportInitialize)rolesGridView).BeginInit();
        SuspendLayout();
        //
        // rolesGridView
        //
        rolesGridView.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        rolesGridView.AllowUserToAddRows = false;
        rolesGridView.AllowUserToDeleteRows = false;
        rolesGridView.AutoGenerateColumns = false;
        rolesGridView.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        rolesGridView.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        rolesGridView.Columns.AddRange(new DataGridViewColumn[] { nameColumn, createdAtColumn });
        rolesGridView.Location = new Point(12, 12);
        rolesGridView.MultiSelect = false;
        rolesGridView.Name = "rolesGridView";
        rolesGridView.ReadOnly = true;
        rolesGridView.RowTemplate.Height = 28;
        rolesGridView.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        rolesGridView.Size = new Size(860, 480);
        rolesGridView.TabIndex = 0;
        rolesGridView.CellDoubleClick += RolesGridView_CellDoubleClick;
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
        // ContactRoleListForm
        //
        AutoScaleDimensions = new SizeF(8F, 20F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(884, 550);
        Controls.Add(rolesGridView);
        Controls.Add(addButton);
        Controls.Add(editButton);
        Controls.Add(deleteButton);
        Controls.Add(refreshButton);
        Controls.Add(closeButton);
        MinimumSize = new Size(600, 400);
        Name = "ContactRoleListForm";
        StartPosition = FormStartPosition.CenterParent;
        Text = "Manage Contact Roles";
        ((System.ComponentModel.ISupportInitialize)rolesGridView).EndInit();
        ResumeLayout(false);
    }
}
