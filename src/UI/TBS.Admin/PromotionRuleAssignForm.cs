using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models.Merchant;
using TBS.DataModel.Models.Rules;

namespace TBS.Admin;

/// <summary>
/// Manages the merchant and merchant-feed assignments for a single PromotionRule.
/// A rule with no assignments is a "general" rule that applies to every merchant/feed.
/// Built entirely in code (no .Designer.cs/.resx).
/// </summary>
public class PromotionRuleAssignForm : Form
{
    private readonly IPromotionRuleRepository _ruleRepository;
    private readonly PromotionRule _rule;
    private readonly IReadOnlyList<Merchant> _merchants;
    private readonly IReadOnlyList<MerchantFeed> _feeds;

    private CheckedListBox _merchantListBox = null!;
    private CheckedListBox _feedListBox = null!;
    private SplitContainer _splitContainer = null!;
    private Button _saveButton = null!;
    private Button _cancelButton = null!;

    public PromotionRuleAssignForm(
        IPromotionRuleRepository ruleRepository,
        PromotionRule rule,
        IReadOnlyList<Merchant> merchants,
        IReadOnlyList<MerchantFeed> feeds)
    {
        _ruleRepository = ruleRepository;
        _rule = rule;
        _merchants = merchants;
        _feeds = feeds;
        BuildUi();
        Load  += async (_, _) => await LoadAssignmentsAsync();
        Shown += (_, _) => _splitContainer.SplitterDistance = _splitContainer.Width / 2;
    }

    private void BuildUi()
    {
        Text = $"Assignments — {_rule.Name}";
        Width = 740;
        Height = 540;
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new System.Drawing.Size(600, 400);

        var hintLabel = new Label
        {
            Text = "Unchecked = not assigned. A rule with no assignments applies to all merchants and feeds (general rule).",
            AutoSize = false,
            Dock = DockStyle.Top,
            Height = 36,
            Padding = new Padding(8, 8, 8, 0),
            ForeColor = SystemColors.GrayText,
        };

        var merchantLabel = new Label { Text = "Merchants", AutoSize = true, Margin = new Padding(4) };
        _merchantListBox = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            DisplayMember = "Name",
        };
        foreach (var m in _merchants.OrderBy(m => m.Name))
            _merchantListBox.Items.Add(m, false);

        var feedLabel = new Label { Text = "Feeds", AutoSize = true, Margin = new Padding(4) };
        _feedListBox = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            DisplayMember = "Label",
        };
        foreach (var f in _feeds.OrderBy(f => f.MerchantId).ThenBy(f => f.Name ?? f.BaseUrl))
        {
            var merchantName = _merchants.FirstOrDefault(m => m.Id == f.MerchantId)?.Name ?? $"Merchant {f.MerchantId}";
            _feedListBox.Items.Add(new FeedItem(f, merchantName), false);
        }

        var leftPanel = new Panel { Dock = DockStyle.Fill };
        leftPanel.Controls.Add(_merchantListBox);
        leftPanel.Controls.Add(merchantLabel);

        var rightPanel = new Panel { Dock = DockStyle.Fill };
        rightPanel.Controls.Add(_feedListBox);
        rightPanel.Controls.Add(feedLabel);

        _splitContainer = new SplitContainer
        {
            Dock = DockStyle.Fill,
        };
        _splitContainer.Panel1.Controls.Add(leftPanel);
        _splitContainer.Panel2.Controls.Add(rightPanel);

        _saveButton = new Button { Text = "Save", Width = 100, Height = 34 };
        _saveButton.Click += async (_, _) => await SaveAsync();
        _cancelButton = new Button { Text = "Cancel", Width = 100, Height = 34, DialogResult = DialogResult.Cancel };

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Height = 50,
            Padding = new Padding(8),
        };
        buttonPanel.Controls.Add(_cancelButton);
        buttonPanel.Controls.Add(_saveButton);

        Controls.Add(_splitContainer);
        Controls.Add(buttonPanel);
        Controls.Add(hintLabel);
        AcceptButton = _saveButton;
        CancelButton = _cancelButton;
    }

    private async Task LoadAssignmentsAsync()
    {
        UseWaitCursor = true;
        try
        {
            var assignedMerchants = await _ruleRepository.GetByMerchantIdAssignmentsAsync(_rule.Id);
            var assignedFeeds     = await _ruleRepository.GetByFeedIdAssignmentsAsync(_rule.Id);

            for (var i = 0; i < _merchantListBox.Items.Count; i++)
            {
                var m = (Merchant)_merchantListBox.Items[i]!;
                _merchantListBox.SetItemChecked(i, assignedMerchants.Contains(m.Id));
            }

            for (var i = 0; i < _feedListBox.Items.Count; i++)
            {
                var f = ((FeedItem)_feedListBox.Items[i]!).Feed;
                _feedListBox.SetItemChecked(i, assignedFeeds.Contains(f.Id));
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to load assignments: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private async Task SaveAsync()
    {
        UseWaitCursor = true;
        _saveButton.Enabled = false;
        try
        {
            var currentMerchants = await _ruleRepository.GetByMerchantIdAssignmentsAsync(_rule.Id);
            var currentFeeds     = await _ruleRepository.GetByFeedIdAssignmentsAsync(_rule.Id);

            // Merchants: assign newly checked, unassign newly unchecked
            for (var i = 0; i < _merchantListBox.Items.Count; i++)
            {
                var m = (Merchant)_merchantListBox.Items[i]!;
                var isChecked = _merchantListBox.GetItemChecked(i);
                if (isChecked && !currentMerchants.Contains(m.Id))
                    await _ruleRepository.AssignToMerchantAsync(_rule.Id, m.Id);
                else if (!isChecked && currentMerchants.Contains(m.Id))
                    await _ruleRepository.UnassignFromMerchantAsync(_rule.Id, m.Id);
            }

            // Feeds: assign newly checked, unassign newly unchecked
            for (var i = 0; i < _feedListBox.Items.Count; i++)
            {
                var f = ((FeedItem)_feedListBox.Items[i]!).Feed;
                var isChecked = _feedListBox.GetItemChecked(i);
                if (isChecked && !currentFeeds.Contains(f.Id))
                    await _ruleRepository.AssignToMerchantFeedAsync(_rule.Id, f.Id);
                else if (!isChecked && currentFeeds.Contains(f.Id))
                    await _ruleRepository.UnassignFromMerchantFeedAsync(_rule.Id, f.Id);
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to save assignments: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            _saveButton.Enabled = true;
        }
    }
    private sealed record FeedItem(MerchantFeed Feed, string MerchantName)
    {
        public string Label => $"{MerchantName} — {Feed.Name ?? Feed.BaseUrl}";
    }
}
