using System.Net.Http;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models.Merchant;

namespace TBS.Admin;

public partial class MerchantFeedListForm : Form
{
    private readonly IMerchantFeedRepository _merchantFeedRepository;
    private readonly IPromotionRuleRepository _promotionRuleRepository;
    private readonly IFeedSchemaRepository _schemaRepository;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly int _merchantId;
    private readonly BindingSource _bindingSource = new();

    public MerchantFeedListForm(IMerchantFeedRepository merchantFeedRepository, IPromotionRuleRepository promotionRuleRepository, IFeedSchemaRepository schemaRepository, IHttpClientFactory httpClientFactory, int merchantId, string merchantName)
    {
        _merchantFeedRepository = merchantFeedRepository;
        _promotionRuleRepository = promotionRuleRepository;
        _schemaRepository = schemaRepository;
        _httpClientFactory = httpClientFactory;
        _merchantId = merchantId;
        InitializeComponent();
        WindowState = FormWindowState.Maximized;
        Text = $"Feeds - {merchantName}";
        feedsGridView.DataSource = _bindingSource;

        var filterRulesButton = new Button
        {
            AutoSize = true,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
            Location = new System.Drawing.Point(404, 500),
            Size = new System.Drawing.Size(120, 34),
            Text = "Filter Rules",
        };
        filterRulesButton.Click += FilterRulesButton_Click;
        Controls.Add(filterRulesButton);

        Load += async (_, _) => await LoadFeedsAsync();
    }

    private async Task LoadFeedsAsync()
    {
        try
        {
            UseWaitCursor = true;
            Cursor.Current = Cursors.WaitCursor;
            var feeds = await _merchantFeedRepository.GetByMerchantIdAsync(_merchantId);
            _bindingSource.DataSource = feeds.OrderBy(f => f.Id).ToList();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to load feeds: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            Cursor.Current = Cursors.Default;
        }
    }

    private MerchantFeed? GetSelectedFeed() =>
        feedsGridView.CurrentRow?.DataBoundItem as MerchantFeed;

    private async void AddButton_Click(object? sender, EventArgs e)
    {
        using var editForm = new MerchantFeedEditForm(_httpClientFactory, _schemaRepository, _merchantId);
        while (editForm.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                await _merchantFeedRepository.InsertAsync(editForm.Feed);
                await LoadFeedsAsync();
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to create feed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private async void EditButton_Click(object? sender, EventArgs e) => await EditSelectedFeedAsync();

    private async void FeedsGridView_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0)
            return;

        await EditSelectedFeedAsync();
    }

    private async Task EditSelectedFeedAsync()
    {
        var feed = GetSelectedFeed();
        if (feed is null)
        {
            MessageBox.Show(this, "Select a feed to edit.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var editForm = new MerchantFeedEditForm(_httpClientFactory, _schemaRepository, _merchantId, feed);
        while (editForm.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                await _merchantFeedRepository.UpdateAsync(editForm.Feed);
                await LoadFeedsAsync();
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to update feed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private async void DeleteButton_Click(object? sender, EventArgs e)
    {
        var feed = GetSelectedFeed();
        if (feed is null)
        {
            MessageBox.Show(this, "Select a feed to delete.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show(this, $"Delete feed '{feed.Name ?? feed.BaseUrl}'? This cannot be undone.",
            "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes)
            return;

        try
        {
            await _merchantFeedRepository.DeleteAsync(feed.Id);
            await LoadFeedsAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to delete feed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void RefreshButton_Click(object? sender, EventArgs e) => await LoadFeedsAsync();

    private void FilterRulesButton_Click(object? sender, EventArgs e)
    {
        var feed = GetSelectedFeed();
        if (feed is null)
        {
            MessageBox.Show(this, "Select a feed to manage its promotion rule assignments.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (feed.Id == 0)
        {
            MessageBox.Show(this, "Save the feed before configuring its promotion rule assignments.", "Not Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var form = new PromotionRulePickerForm(_promotionRuleRepository, TargetScope.MerchantFeed, feed.Id, feed.Name ?? feed.BaseUrl);
        form.ShowDialog(this);
    }
}
