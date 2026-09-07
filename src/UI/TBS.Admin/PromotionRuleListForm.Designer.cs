namespace TBS.Admin;

partial class PromotionRuleListForm
{
    private System.ComponentModel.IContainer components = null;

    private DataGridView rulesGridView;
    private DataGridViewTextBoxColumn nameColumn;
    private DataGridViewTextBoxColumn kindColumn;
    private DataGridViewCheckBoxColumn includeColumn;
    private DataGridViewTextBoxColumn textValueColumn;
    private DataGridViewTextBoxColumn numericValueColumn;
    private DataGridViewCheckBoxColumn isActiveColumn;
    private DataGridViewTextBoxColumn createdAtColumn;
    private Button addButton;
    private Button editButton;
    private Button deleteButton;
    private Button assignButton;
    private Button refreshButton;
    private Button closeButton;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components != null) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        rulesGridView = new DataGridView();
        nameColumn = new DataGridViewTextBoxColumn();
        kindColumn = new DataGridViewTextBoxColumn();
        includeColumn = new DataGridViewCheckBoxColumn();
        textValueColumn = new DataGridViewTextBoxColumn();
        numericValueColumn = new DataGridViewTextBoxColumn();
        isActiveColumn = new DataGridViewCheckBoxColumn();
        createdAtColumn = new DataGridViewTextBoxColumn();
        addButton = new Button();
        editButton = new Button();
        deleteButton = new Button();
        assignButton = new Button();
        refreshButton = new Button();
        closeButton = new Button();
        ((System.ComponentModel.ISupportInitialize)rulesGridView).BeginInit();
        SuspendLayout();
        //
        // rulesGridView
        //
        rulesGridView.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        rulesGridView.AllowUserToAddRows = false;
        rulesGridView.AllowUserToDeleteRows = false;
        rulesGridView.AutoGenerateColumns = false;
        rulesGridView.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        rulesGridView.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        rulesGridView.Columns.AddRange(nameColumn, kindColumn, includeColumn, textValueColumn, numericValueColumn, isActiveColumn, createdAtColumn);
        rulesGridView.Location = new Point(12, 12);
        rulesGridView.MultiSelect = false;
        rulesGridView.Name = "rulesGridView";
        rulesGridView.ReadOnly = true;
        rulesGridView.RowTemplate.Height = 28;
        rulesGridView.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        rulesGridView.Size = new Size(1160, 480);
        rulesGridView.TabIndex = 0;
        rulesGridView.CellDoubleClick += RulesGridView_CellDoubleClick;
        //
        // nameColumn
        //
        nameColumn.DataPropertyName = "Name";
        nameColumn.HeaderText = "Name";
        nameColumn.Name = "nameColumn";
        nameColumn.FillWeight = 220;
        //
        // kindColumn
        //
        kindColumn.DataPropertyName = "Kind";
        kindColumn.HeaderText = "Kind";
        kindColumn.Name = "kindColumn";
        kindColumn.FillWeight = 130;
        //
        // includeColumn
        //
        includeColumn.DataPropertyName = "Include";
        includeColumn.HeaderText = "Include";
        includeColumn.Name = "includeColumn";
        includeColumn.FillWeight = 70;
        //
        // textValueColumn
        //
        textValueColumn.DataPropertyName = "TextValue";
        textValueColumn.HeaderText = "Text Value";
        textValueColumn.Name = "textValueColumn";
        textValueColumn.FillWeight = 200;
        //
        // numericValueColumn
        //
        numericValueColumn.DataPropertyName = "NumericValue";
        numericValueColumn.HeaderText = "Numeric Value";
        numericValueColumn.Name = "numericValueColumn";
        numericValueColumn.FillWeight = 110;
        //
        // isActiveColumn
        //
        isActiveColumn.DataPropertyName = "IsActive";
        isActiveColumn.HeaderText = "Active";
        isActiveColumn.Name = "isActiveColumn";
        isActiveColumn.FillWeight = 70;
        //
        // createdAtColumn
        //
        createdAtColumn.DataPropertyName = "CreatedAt";
        createdAtColumn.HeaderText = "Created At";
        createdAtColumn.Name = "createdAtColumn";
        createdAtColumn.FillWeight = 140;
        //
        // addButton
        //
        addButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        addButton.Location = new Point(12, 508);
        addButton.Name = "addButton";
        addButton.Size = new Size(90, 34);
        addButton.TabIndex = 1;
        addButton.Text = "Add";
        addButton.Click += AddButton_Click;
        //
        // editButton
        //
        editButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        editButton.Location = new Point(110, 508);
        editButton.Name = "editButton";
        editButton.Size = new Size(90, 34);
        editButton.TabIndex = 2;
        editButton.Text = "Edit";
        editButton.Click += EditButton_Click;
        //
        // deleteButton
        //
        deleteButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        deleteButton.Location = new Point(208, 508);
        deleteButton.Name = "deleteButton";
        deleteButton.Size = new Size(90, 34);
        deleteButton.TabIndex = 3;
        deleteButton.Text = "Delete";
        deleteButton.Click += DeleteButton_Click;
        //
        // assignButton
        //
        assignButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        assignButton.Location = new Point(306, 508);
        assignButton.Name = "assignButton";
        assignButton.Size = new Size(120, 34);
        assignButton.TabIndex = 4;
        assignButton.Text = "Assignments";
        assignButton.Click += AssignButton_Click;
        //
        // refreshButton
        //
        refreshButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        refreshButton.Location = new Point(434, 508);
        refreshButton.Name = "refreshButton";
        refreshButton.Size = new Size(90, 34);
        refreshButton.TabIndex = 5;
        refreshButton.Text = "Refresh";
        refreshButton.Click += RefreshButton_Click;
        //
        // closeButton
        //
        closeButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        closeButton.DialogResult = DialogResult.Cancel;
        closeButton.Location = new Point(1082, 508);
        closeButton.Name = "closeButton";
        closeButton.Size = new Size(90, 34);
        closeButton.TabIndex = 6;
        closeButton.Text = "Close";
        //
        // PromotionRuleListForm
        //
        AutoScaleDimensions = new SizeF(8F, 20F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1184, 558);
        Controls.Add(rulesGridView);
        Controls.Add(addButton);
        Controls.Add(editButton);
        Controls.Add(deleteButton);
        Controls.Add(assignButton);
        Controls.Add(refreshButton);
        Controls.Add(closeButton);
        MinimumSize = new Size(900, 500);
        Name = "PromotionRuleListForm";
        StartPosition = FormStartPosition.CenterParent;
        Text = "Promotion Rules";
        ((System.ComponentModel.ISupportInitialize)rulesGridView).EndInit();
        ResumeLayout(false);
    }
}
