namespace TBS.Admin;

partial class MerchantContactListForm
{
    private System.ComponentModel.IContainer components = null;

    private DataGridView contactsGridView;
    private DataGridViewTextBoxColumn typeColumn;
    private DataGridViewTextBoxColumn valueColumn;
    private DataGridViewTextBoxColumn roleNameColumn;
    private DataGridViewTextBoxColumn personNameColumn;
    private DataGridViewTextBoxColumn departmentColumn;
    private DataGridViewTextBoxColumn notesColumn;
    private DataGridViewCheckBoxColumn isPrimaryColumn;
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
        contactsGridView = new DataGridView();
        typeColumn = new DataGridViewTextBoxColumn();
        valueColumn = new DataGridViewTextBoxColumn();
        roleNameColumn = new DataGridViewTextBoxColumn();
        personNameColumn = new DataGridViewTextBoxColumn();
        departmentColumn = new DataGridViewTextBoxColumn();
        notesColumn = new DataGridViewTextBoxColumn();
        isPrimaryColumn = new DataGridViewCheckBoxColumn();
        createdAtColumn = new DataGridViewTextBoxColumn();
        addButton = new Button();
        editButton = new Button();
        deleteButton = new Button();
        refreshButton = new Button();
        closeButton = new Button();
        ((System.ComponentModel.ISupportInitialize)contactsGridView).BeginInit();
        SuspendLayout();
        //
        // contactsGridView
        //
        contactsGridView.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        contactsGridView.AllowUserToAddRows = false;
        contactsGridView.AllowUserToDeleteRows = false;
        contactsGridView.AutoGenerateColumns = false;
        contactsGridView.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        contactsGridView.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        contactsGridView.Columns.AddRange(new DataGridViewColumn[] { typeColumn, valueColumn, roleNameColumn, personNameColumn, departmentColumn, notesColumn, isPrimaryColumn, createdAtColumn });
        contactsGridView.Location = new Point(12, 12);
        contactsGridView.MultiSelect = false;
        contactsGridView.Name = "contactsGridView";
        contactsGridView.ReadOnly = true;
        contactsGridView.RowTemplate.Height = 28;
        contactsGridView.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        contactsGridView.Size = new Size(860, 480);
        contactsGridView.TabIndex = 0;
        contactsGridView.CellDoubleClick += ContactsGridView_CellDoubleClick;
        //
        // typeColumn
        //
        typeColumn.DataPropertyName = "Type";
        typeColumn.HeaderText = "Type";
        typeColumn.Name = "typeColumn";
        typeColumn.Width = 90;
        //
        // valueColumn
        //
        valueColumn.DataPropertyName = "Value";
        valueColumn.HeaderText = "Value";
        valueColumn.Name = "valueColumn";
        //
        // roleNameColumn
        //
        roleNameColumn.DataPropertyName = "RoleName";
        roleNameColumn.HeaderText = "Role";
        roleNameColumn.Name = "roleNameColumn";
        roleNameColumn.Width = 100;
        //
        // personNameColumn
        //
        personNameColumn.DataPropertyName = "PersonName";
        personNameColumn.HeaderText = "Person Name";
        personNameColumn.Name = "personNameColumn";
        personNameColumn.Width = 130;
        //
        // departmentColumn
        //
        departmentColumn.DataPropertyName = "Department";
        departmentColumn.HeaderText = "Department";
        departmentColumn.Name = "departmentColumn";
        departmentColumn.Width = 110;
        //
        // notesColumn
        //
        notesColumn.DataPropertyName = "Notes";
        notesColumn.HeaderText = "Notes";
        notesColumn.Name = "notesColumn";
        notesColumn.Width = 160;
        //
        // isPrimaryColumn
        //
        isPrimaryColumn.DataPropertyName = "IsPrimary";
        isPrimaryColumn.HeaderText = "Primary";
        isPrimaryColumn.Name = "isPrimaryColumn";
        isPrimaryColumn.Width = 60;
        //
        // createdAtColumn
        //
        createdAtColumn.DataPropertyName = "CreatedAt";
        createdAtColumn.HeaderText = "Created At";
        createdAtColumn.Name = "createdAtColumn";
        createdAtColumn.Width = 130;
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
        // MerchantContactListForm
        //
        AutoScaleDimensions = new SizeF(8F, 20F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(884, 550);
        Controls.Add(contactsGridView);
        Controls.Add(addButton);
        Controls.Add(editButton);
        Controls.Add(deleteButton);
        Controls.Add(refreshButton);
        Controls.Add(closeButton);
        MinimumSize = new Size(600, 400);
        Name = "MerchantContactListForm";
        StartPosition = FormStartPosition.CenterParent;
        ((System.ComponentModel.ISupportInitialize)contactsGridView).EndInit();
        ResumeLayout(false);
    }
}
