using System.Linq;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models.Merchant;

namespace TBS.Admin;

public partial class MerchantEditForm : Form
{
    private readonly ISiteVersionRepository _siteVersionRepository;

    public Merchant Merchant { get; private set; }

    public MerchantEditForm(ISiteVersionRepository siteVersionRepository, Merchant? merchant = null)
    {
        _siteVersionRepository = siteVersionRepository;
        InitializeComponent();
        WindowState = FormWindowState.Maximized;

        Merchant = merchant is null ? new Merchant() : Clone(merchant);
        Text = merchant is null ? "Add Merchant" : "Edit Merchant";

        nameTextBox.Text = Merchant.Name;
        sloganTextBox.Text = Merchant.Slogan;
        websiteUrlTextBox.Text = Merchant.WebsiteUrl;
        logoUrlTextBox.Text = Merchant.LogoUrl;
        scrapingActiveCheckBox.Checked = Merchant.ScrapingActive;
        publishingActiveCheckBox.Checked = Merchant.PublishingActive;
        notesTextBox.Text = Merchant.Notes;
        tagsTextBox.Text = string.Join(", ", Merchant.Tags);

        Load += async (_, _) => await LoadCountriesAsync();
    }

    private static Merchant Clone(Merchant merchant) => new()
    {
        Id = merchant.Id,
        Name = merchant.Name,
        Slogan = merchant.Slogan,
        WebsiteUrl = merchant.WebsiteUrl,
        LogoUrl = merchant.LogoUrl,
        Countries = [.. merchant.Countries],
        ScrapingActive = merchant.ScrapingActive,
        PublishingActive = merchant.PublishingActive,
        Notes = merchant.Notes,
        Tags = merchant.Tags,
        CreatedAt = merchant.CreatedAt,
        UpdatedAt = merchant.UpdatedAt,
    };

    private bool _updatingCountriesCheckState;

    private async Task LoadCountriesAsync()
    {
        countriesCheckedListBox.Enabled = false;
        UseWaitCursor = true;
        try
        {
            var siteVersions = await _siteVersionRepository.GetAllAsync();

            countriesCheckedListBox.Items.Clear();
            countriesCheckedListBox.Items.Add("All");
            foreach (var siteVersion in siteVersions.OrderBy(v => v.Code))
                countriesCheckedListBox.Items.Add(siteVersion.Code);

            var isAll = Merchant.Countries.Contains("All", StringComparer.OrdinalIgnoreCase);
            _updatingCountriesCheckState = true;
            try
            {
                for (var i = 0; i < countriesCheckedListBox.Items.Count; i++)
                {
                    var item = (string)countriesCheckedListBox.Items[i];
                    var isChecked = isAll
                        ? item == "All"
                        : Merchant.Countries.Contains(item, StringComparer.OrdinalIgnoreCase);
                    countriesCheckedListBox.SetItemChecked(i, isChecked);
                }
            }
            finally
            {
                _updatingCountriesCheckState = false;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to load countries: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            countriesCheckedListBox.Enabled = true;
            UseWaitCursor = false;
        }
    }

    private void CountriesCheckedListBox_ItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (_updatingCountriesCheckState)
            return;

        var item = (string)countriesCheckedListBox.Items[e.Index];
        var willBeChecked = e.NewValue == CheckState.Checked;

        _updatingCountriesCheckState = true;
        try
        {
            if (item == "All" && willBeChecked)
            {
                for (var i = 0; i < countriesCheckedListBox.Items.Count; i++)
                {
                    if ((string)countriesCheckedListBox.Items[i] != "All")
                        countriesCheckedListBox.SetItemChecked(i, false);
                }
            }
            else if (item != "All" && willBeChecked)
            {
                var allIndex = countriesCheckedListBox.Items.IndexOf("All");
                if (allIndex >= 0)
                    countriesCheckedListBox.SetItemChecked(allIndex, false);
            }
        }
        finally
        {
            _updatingCountriesCheckState = false;
        }
    }

    private void OkButton_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(nameTextBox.Text))
        {
            MessageBox.Show(this, "Name is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        if (countriesCheckedListBox.CheckedItems.Count == 0)
        {
            MessageBox.Show(this, "Select at least one country, or 'All'.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        Merchant.Name = nameTextBox.Text.Trim();
        Merchant.Slogan = NullIfEmpty(sloganTextBox.Text);
        Merchant.WebsiteUrl = NullIfEmpty(websiteUrlTextBox.Text);
        Merchant.LogoUrl = NullIfEmpty(logoUrlTextBox.Text);
        Merchant.Countries = countriesCheckedListBox.CheckedItems.Cast<string>().ToArray();
        Merchant.ScrapingActive = scrapingActiveCheckBox.Checked;
        Merchant.PublishingActive = publishingActiveCheckBox.Checked;
        Merchant.Notes = NullIfEmpty(notesTextBox.Text);
        Merchant.Tags = tagsTextBox.Text
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
