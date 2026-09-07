namespace TBS.Admin;

partial class MerchantListForm
{
    private System.ComponentModel.IContainer components = null;

    private DataGridView merchantsGridView;
    private DataGridViewTextBoxColumn idColumn;
    private DataGridViewTextBoxColumn nameColumn;
    private DataGridViewTextBoxColumn countriesColumn;
    private DataGridViewCheckBoxColumn scrapingActiveColumn;
    private DataGridViewCheckBoxColumn publishingActiveColumn;
    private Button addButton;
    private Button editButton;
    private Button deleteButton;
    private Button feedsButton;
    private Button contactsButton;
    private Button manageRolesButton;
    private Button refreshButton;
    private Button closeButton;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components != null) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        merchantsGridView = new DataGridView();
        idColumn = new DataGridViewTextBoxColumn();
        nameColumn = new DataGridViewTextBoxColumn();
        countriesColumn = new DataGridViewTextBoxColumn();
        scrapingActiveColumn = new DataGridViewCheckBoxColumn();
        publishingActiveColumn = new DataGridViewCheckBoxColumn();
        addButton = new Button();
        editButton = new Button();
        deleteButton = new Button();
        feedsButton = new Button();
        contactsButton = new Button();
        manageRolesButton = new Button();
        refreshButton = new Button();
        closeButton = new Button();
        ((System.ComponentModel.ISupportInitialize)merchantsGridView).BeginInit();
        SuspendLayout();
        //
        // merchantsGridView
        //
        merchantsGridView.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        merchantsGridView.AllowUserToAddRows = false;
        merchantsGridView.AllowUserToDeleteRows = false;
        merchantsGridView.AutoGenerateColumns = false;
        merchantsGridView.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        merchantsGridView.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        merchantsGridView.Columns.AddRange(new DataGridViewColumn[] { idColumn, nameColumn, countriesColumn, scrapingActiveColumn, publishingActiveColumn });
        merchantsGridView.Location = new Point(12, 12);
        merchantsGridView.MultiSelect = false;
        merchantsGridView.Name = "merchantsGridView";
        merchantsGridView.ReadOnly = true;
        merchantsGridView.RowTemplate.Height = 28;
        merchantsGridView.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        merchantsGridView.Size = new Size(860, 480);
        merchantsGridView.TabIndex = 0;
        merchantsGridView.CellDoubleClick += MerchantsGridView_CellDoubleClick;
        //
        // idColumn
        //
        idColumn.DataPropertyName = "Id";
        idColumn.HeaderText = "Id";
        idColumn.Name = "idColumn";
        idColumn.Width = 50;
        //
        // nameColumn
        //
        nameColumn.DataPropertyName = "Name";
        nameColumn.HeaderText = "Name";
        nameColumn.Name = "nameColumn";
        //
        // countriesColumn
        //
        countriesColumn.DataPropertyName = "CountriesDisplay";
        countriesColumn.HeaderText = "Countries";
        countriesColumn.Name = "countriesColumn";
        //
        // scrapingActiveColumn
        //
        scrapingActiveColumn.DataPropertyName = "ScrapingActive";
        scrapingActiveColumn.HeaderText = "Scraping Active";
        scrapingActiveColumn.Name = "scrapingActiveColumn";
        //
        // publishingActiveColumn
        //
        publishingActiveColumn.DataPropertyName = "PublishingActive";
        publishingActiveColumn.HeaderText = "Publishing Active";
        publishingActiveColumn.Name = "publishingActiveColumn";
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
        // feedsButton
        //
        feedsButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        feedsButton.Location = new Point(306, 500);
        feedsButton.Name = "feedsButton";
        feedsButton.Size = new Size(90, 34);
        feedsButton.TabIndex = 4;
        feedsButton.Text = "Feeds";
        feedsButton.Click += FeedsButton_Click;
        //
        // contactsButton
        //
        contactsButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        contactsButton.Location = new Point(404, 500);
        contactsButton.Name = "contactsButton";
        contactsButton.Size = new Size(90, 34);
        contactsButton.TabIndex = 5;
        contactsButton.Text = "Contacts";
        contactsButton.Click += ContactsButton_Click;
        //
        // refreshButton
        //
        refreshButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        refreshButton.Location = new Point(502, 500);
        refreshButton.Name = "refreshButton";
        refreshButton.Size = new Size(90, 34);
        refreshButton.TabIndex = 6;
        refreshButton.Text = "Refresh";
        refreshButton.Click += RefreshButton_Click;
        //
        // manageRolesButton
        //
        manageRolesButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        manageRolesButton.Location = new Point(642, 500);
        manageRolesButton.Name = "manageRolesButton";
        manageRolesButton.Size = new Size(130, 34);
        manageRolesButton.TabIndex = 7;
        manageRolesButton.Text = "Manage Roles";
        manageRolesButton.Click += ManageRolesButton_Click;
        //
        // closeButton
        //
        closeButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        closeButton.DialogResult = DialogResult.Cancel;
        closeButton.Location = new Point(782, 500);
        closeButton.Name = "closeButton";
        closeButton.Size = new Size(90, 34);
        closeButton.TabIndex = 8;
        closeButton.Text = "Close";
        //
        // MerchantListForm
        //
        AutoScaleDimensions = new SizeF(8F, 20F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(884, 550);
        Controls.Add(merchantsGridView);
        Controls.Add(addButton);
        Controls.Add(editButton);
        Controls.Add(deleteButton);
        Controls.Add(feedsButton);
        Controls.Add(contactsButton);
        Controls.Add(refreshButton);
        Controls.Add(manageRolesButton);
        Controls.Add(closeButton);
        MinimumSize = new Size(600, 400);
        Name = "MerchantListForm";
        StartPosition = FormStartPosition.CenterParent;
        Text = "Merchant Management";
        ((System.ComponentModel.ISupportInitialize)merchantsGridView).EndInit();
        ResumeLayout(false);
    }
}
