using System.Net.Http;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models.Merchant;

namespace TBS.Admin;

public partial class MerchantListForm : Form
{
    private readonly IMerchantRepository _merchantRepository;
    private readonly ISiteVersionRepository _siteVersionRepository;
    private readonly IMerchantFeedRepository _merchantFeedRepository;
    private readonly IMerchantContactRepository _merchantContactRepository;
    private readonly IContactRoleRepository _contactRoleRepository;
    private readonly ICorrelationSettingsRepository _correlationSettingsRepository;
    private readonly IPromotionRuleRepository _promotionRuleRepository;
    private readonly IFeedSchemaRepository _schemaRepository;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly BindingSource _bindingSource = new();

    public MerchantListForm(
        IMerchantRepository merchantRepository,
        ISiteVersionRepository siteVersionRepository,
        IMerchantFeedRepository merchantFeedRepository,
        IMerchantContactRepository merchantContactRepository,
        IContactRoleRepository contactRoleRepository,
        ICorrelationSettingsRepository correlationSettingsRepository,
        IPromotionRuleRepository promotionRuleRepository,
        IFeedSchemaRepository schemaRepository,
        IHttpClientFactory httpClientFactory)
    {
        _merchantRepository = merchantRepository;
        _siteVersionRepository = siteVersionRepository;
        _merchantFeedRepository = merchantFeedRepository;
        _merchantContactRepository = merchantContactRepository;
        _contactRoleRepository = contactRoleRepository;
        _correlationSettingsRepository = correlationSettingsRepository;
        _promotionRuleRepository = promotionRuleRepository;
        _schemaRepository = schemaRepository;
        _httpClientFactory = httpClientFactory;
        InitializeComponent();
        WindowState = FormWindowState.Maximized;
        merchantsGridView.DataSource = _bindingSource;

        var filterRulesButton = new Button
        {
            AutoSize = true,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
            Location = new System.Drawing.Point(600, 500),
            Size = new System.Drawing.Size(120, 34),
            Text = "Filter Rules",
        };
        filterRulesButton.Click += FilterRulesButton_Click;
        Controls.Add(filterRulesButton);

        Load += async (_, _) => await LoadMerchantsAsync();
    }

    private async Task LoadMerchantsAsync()
    {
        try
        {
            UseWaitCursor = true;
            Cursor.Current = Cursors.WaitCursor;
            var merchants = await _merchantRepository.GetAllAsync();
            _bindingSource.DataSource = merchants.OrderBy(m => m.Id).ToList();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to load merchants: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            Cursor.Current = Cursors.Default;
        }
    }

    private Merchant? GetSelectedMerchant() =>
        merchantsGridView.CurrentRow?.DataBoundItem as Merchant;

    private async void AddButton_Click(object? sender, EventArgs e)
    {
        using var editForm = new MerchantEditForm(_siteVersionRepository);
        while (editForm.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                await _merchantRepository.InsertAsync(editForm.Merchant);
                await LoadMerchantsAsync();
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to create merchant: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private async void EditButton_Click(object? sender, EventArgs e) => await EditSelectedMerchantAsync();

    private async void MerchantsGridView_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0)
            return;

        await EditSelectedMerchantAsync();
    }

    private async Task EditSelectedMerchantAsync()
    {
        var merchant = GetSelectedMerchant();
        if (merchant is null)
        {
            MessageBox.Show(this, "Select a merchant to edit.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var editForm = new MerchantEditForm(_siteVersionRepository, merchant);
        while (editForm.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                await _merchantRepository.UpdateAsync(editForm.Merchant);
                await LoadMerchantsAsync();
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to update merchant: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private async void DeleteButton_Click(object? sender, EventArgs e)
    {
        var merchant = GetSelectedMerchant();
        if (merchant is null)
        {
            MessageBox.Show(this, "Select a merchant to delete.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show(this, $"Delete merchant '{merchant.Name}'? This cannot be undone.",
            "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes)
            return;

        try
        {
            await _merchantRepository.DeleteAsync(merchant.Id);
            await LoadMerchantsAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to delete merchant: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void RefreshButton_Click(object? sender, EventArgs e) => await LoadMerchantsAsync();

    private void FeedsButton_Click(object? sender, EventArgs e)
    {
        var merchant = GetSelectedMerchant();
        if (merchant is null)
        {
            MessageBox.Show(this, "Select a merchant to manage its feeds.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var form = new MerchantFeedListForm(_merchantFeedRepository, _promotionRuleRepository, _schemaRepository, _httpClientFactory, merchant.Id, merchant.Name);
        form.ShowDialog(this);
    }

    private void FilterRulesButton_Click(object? sender, EventArgs e)
    {
        var merchant = GetSelectedMerchant();
        if (merchant is null)
        {
            MessageBox.Show(this, "Select a merchant to manage its promotion rule assignments.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var form = new PromotionRulePickerForm(_promotionRuleRepository, TargetScope.Merchant, merchant.Id, merchant.Name);
        form.ShowDialog(this);
    }

    private void ContactsButton_Click(object? sender, EventArgs e)
    {
        var merchant = GetSelectedMerchant();
        if (merchant is null)
        {
            MessageBox.Show(this, "Select a merchant to manage its contacts.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var form = new MerchantContactListForm(_merchantContactRepository, _contactRoleRepository, merchant.Id, merchant.Name);
        form.ShowDialog(this);
    }

    private void ManageRolesButton_Click(object? sender, EventArgs e)
    {
        using var form = new ContactRoleListForm(_contactRoleRepository);
        form.ShowDialog(this);
    }
}
