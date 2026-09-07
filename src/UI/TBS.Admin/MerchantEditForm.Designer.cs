namespace TBS.Admin;

partial class MerchantEditForm
{
    private System.ComponentModel.IContainer components = null;

    private Label nameLabel;
    private TextBox nameTextBox;
    private Label sloganLabel;
    private TextBox sloganTextBox;
    private Label websiteUrlLabel;
    private TextBox websiteUrlTextBox;
    private Label logoUrlLabel;
    private TextBox logoUrlTextBox;
    private Label countriesLabel;
    private CheckedListBox countriesCheckedListBox;
    private CheckBox scrapingActiveCheckBox;
    private CheckBox publishingActiveCheckBox;
    private Label notesLabel;
    private TextBox notesTextBox;
    private Label tagsLabel;
    private TextBox tagsTextBox;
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
        sloganLabel = new Label();
        sloganTextBox = new TextBox();
        websiteUrlLabel = new Label();
        websiteUrlTextBox = new TextBox();
        logoUrlLabel = new Label();
        logoUrlTextBox = new TextBox();
        countriesLabel = new Label();
        countriesCheckedListBox = new CheckedListBox();
        scrapingActiveCheckBox = new CheckBox();
        publishingActiveCheckBox = new CheckBox();
        notesLabel = new Label();
        notesTextBox = new TextBox();
        tagsLabel = new Label();
        tagsTextBox = new TextBox();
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
        nameTextBox.Location = new Point(190, 15);
        nameTextBox.Name = "nameTextBox";
        nameTextBox.Size = new Size(320, 27);
        nameTextBox.TabIndex = 1;
        //
        // sloganLabel
        //
        sloganLabel.AutoSize = true;
        sloganLabel.Location = new Point(16, 58);
        sloganLabel.Name = "sloganLabel";
        sloganLabel.Size = new Size(48, 20);
        sloganLabel.TabIndex = 2;
        sloganLabel.Text = "Slogan";
        //
        // sloganTextBox
        //
        sloganTextBox.Location = new Point(190, 55);
        sloganTextBox.Name = "sloganTextBox";
        sloganTextBox.Size = new Size(320, 27);
        sloganTextBox.TabIndex = 3;
        //
        // websiteUrlLabel
        //
        websiteUrlLabel.AutoSize = true;
        websiteUrlLabel.Location = new Point(16, 98);
        websiteUrlLabel.Name = "websiteUrlLabel";
        websiteUrlLabel.Size = new Size(84, 20);
        websiteUrlLabel.TabIndex = 4;
        websiteUrlLabel.Text = "Website URL";
        //
        // websiteUrlTextBox
        //
        websiteUrlTextBox.Location = new Point(190, 95);
        websiteUrlTextBox.Name = "websiteUrlTextBox";
        websiteUrlTextBox.Size = new Size(320, 27);
        websiteUrlTextBox.TabIndex = 5;
        //
        // logoUrlLabel
        //
        logoUrlLabel.AutoSize = true;
        logoUrlLabel.Location = new Point(16, 138);
        logoUrlLabel.Name = "logoUrlLabel";
        logoUrlLabel.Size = new Size(68, 20);
        logoUrlLabel.TabIndex = 6;
        logoUrlLabel.Text = "Logo URL";
        //
        // logoUrlTextBox
        //
        logoUrlTextBox.Location = new Point(190, 135);
        logoUrlTextBox.Name = "logoUrlTextBox";
        logoUrlTextBox.Size = new Size(320, 27);
        logoUrlTextBox.TabIndex = 7;
        //
        // countriesLabel
        //
        countriesLabel.AutoSize = true;
        countriesLabel.Location = new Point(16, 178);
        countriesLabel.Name = "countriesLabel";
        countriesLabel.Size = new Size(75, 20);
        countriesLabel.TabIndex = 8;
        countriesLabel.Text = "Countries";
        //
        // countriesCheckedListBox
        //
        countriesCheckedListBox.CheckOnClick = true;
        countriesCheckedListBox.Location = new Point(190, 175);
        countriesCheckedListBox.Name = "countriesCheckedListBox";
        countriesCheckedListBox.Size = new Size(320, 110);
        countriesCheckedListBox.TabIndex = 9;
        countriesCheckedListBox.ItemCheck += CountriesCheckedListBox_ItemCheck;
        //
        // scrapingActiveCheckBox
        //
        scrapingActiveCheckBox.AutoSize = true;
        scrapingActiveCheckBox.Location = new Point(190, 300);
        scrapingActiveCheckBox.Name = "scrapingActiveCheckBox";
        scrapingActiveCheckBox.Size = new Size(115, 24);
        scrapingActiveCheckBox.TabIndex = 10;
        scrapingActiveCheckBox.Text = "Scraping Active";
        //
        // publishingActiveCheckBox
        //
        publishingActiveCheckBox.AutoSize = true;
        publishingActiveCheckBox.Location = new Point(340, 300);
        publishingActiveCheckBox.Name = "publishingActiveCheckBox";
        publishingActiveCheckBox.Size = new Size(122, 24);
        publishingActiveCheckBox.TabIndex = 11;
        publishingActiveCheckBox.Text = "Publishing Active";
        //
        // notesLabel
        //
        notesLabel.AutoSize = true;
        notesLabel.Location = new Point(16, 340);
        notesLabel.Name = "notesLabel";
        notesLabel.Size = new Size(46, 20);
        notesLabel.TabIndex = 12;
        notesLabel.Text = "Notes";
        //
        // notesTextBox
        //
        notesTextBox.Location = new Point(190, 337);
        notesTextBox.Multiline = true;
        notesTextBox.Name = "notesTextBox";
        notesTextBox.Size = new Size(320, 70);
        notesTextBox.TabIndex = 13;
        //
        // tagsLabel
        //
        tagsLabel.AutoSize = true;
        tagsLabel.Location = new Point(16, 422);
        tagsLabel.Name = "tagsLabel";
        tagsLabel.Size = new Size(154, 20);
        tagsLabel.TabIndex = 14;
        tagsLabel.Text = "Tags (comma-separated)";
        //
        // tagsTextBox
        //
        tagsTextBox.Location = new Point(190, 419);
        tagsTextBox.Name = "tagsTextBox";
        tagsTextBox.Size = new Size(320, 27);
        tagsTextBox.TabIndex = 15;
        //
        // okButton
        //
        okButton.DialogResult = DialogResult.OK;
        okButton.Location = new Point(340, 467);
        okButton.Name = "okButton";
        okButton.Size = new Size(90, 34);
        okButton.TabIndex = 16;
        okButton.Text = "OK";
        okButton.Click += OkButton_Click;
        //
        // cancelButton
        //
        cancelButton.DialogResult = DialogResult.Cancel;
        cancelButton.Location = new Point(438, 467);
        cancelButton.Name = "cancelButton";
        cancelButton.Size = new Size(90, 34);
        cancelButton.TabIndex = 17;
        cancelButton.Text = "Cancel";
        //
        // MerchantEditForm
        //
        AcceptButton = okButton;
        AutoScaleDimensions = new SizeF(8F, 20F);
        AutoScaleMode = AutoScaleMode.Font;
        CancelButton = cancelButton;
        ClientSize = new Size(548, 522);
        Controls.Add(nameLabel);
        Controls.Add(nameTextBox);
        Controls.Add(sloganLabel);
        Controls.Add(sloganTextBox);
        Controls.Add(websiteUrlLabel);
        Controls.Add(websiteUrlTextBox);
        Controls.Add(logoUrlLabel);
        Controls.Add(logoUrlTextBox);
        Controls.Add(countriesLabel);
        Controls.Add(countriesCheckedListBox);
        Controls.Add(scrapingActiveCheckBox);
        Controls.Add(publishingActiveCheckBox);
        Controls.Add(notesLabel);
        Controls.Add(notesTextBox);
        Controls.Add(tagsLabel);
        Controls.Add(tagsTextBox);
        Controls.Add(okButton);
        Controls.Add(cancelButton);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = "MerchantEditForm";
        StartPosition = FormStartPosition.CenterParent;
        ResumeLayout(false);
        PerformLayout();
    }
}
