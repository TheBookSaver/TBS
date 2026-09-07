using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Settings;

namespace TBS.Admin;

/// <summary>
/// Scope for per-merchant or per-feed settings overrides.
/// Used by both <see cref="CorrelationSettingsOverrideForm"/> and <see cref="PromotionRulePickerForm"/>.
/// </summary>
public enum TargetScope
{
    Merchant,
    MerchantFeed,
}

/// <summary>
/// Edits a nullable correlation-settings override row for either a merchant or a merchant-feed.
/// Each field has an "Override" checkbox: unchecked means the field is null (inherits from the
/// global correlation_settings baseline); checked enables the input and its value is saved.
/// Built entirely in code (no .Designer.cs/.resx split).
/// </summary>
public class CorrelationSettingsOverrideForm : Form
{
    private readonly ICorrelationSettingsRepository _repository;
    private readonly TargetScope _scope;
    private readonly int _targetId;

    private CheckBox _correlationAutoThresholdCheckBox = null!;
    private NumericUpDown _correlationAutoThresholdNumericUpDown = null!;
    private CheckBox _newCoreProductThresholdCheckBox = null!;
    private NumericUpDown _newCoreProductThresholdNumericUpDown = null!;
    private CheckBox _candidateAutoPromoteMerchantCountCheckBox = null!;
    private NumericUpDown _candidateAutoPromoteMerchantCountNumericUpDown = null!;
    private Button _saveButton = null!;
    private Button _cancelButton = null!;

    public CorrelationSettingsOverrideForm(ICorrelationSettingsRepository repository, TargetScope scope, int targetId, string targetLabel)
    {
        _repository = repository;
        _scope = scope;
        _targetId = targetId;
        BuildUi(targetLabel);
        Load += async (_, _) => await LoadAsync();
    }

    private void BuildUi(string targetLabel)
    {
        Text = $"Correlation Settings Overrides — {targetLabel}";
        Width = 640;
        Height = 260;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            Padding = new Padding(16),
            AutoSize = true,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));

        _correlationAutoThresholdCheckBox = new CheckBox { Text = "Override" };
        _correlationAutoThresholdNumericUpDown = new NumericUpDown { Minimum = 0, Maximum = 1, DecimalPlaces = 2, Increment = 0.01M, Width = 260, Enabled = false };
        _correlationAutoThresholdCheckBox.CheckedChanged += (_, _) => _correlationAutoThresholdNumericUpDown.Enabled = _correlationAutoThresholdCheckBox.Checked;

        _newCoreProductThresholdCheckBox = new CheckBox { Text = "Override" };
        _newCoreProductThresholdNumericUpDown = new NumericUpDown { Minimum = 0, Maximum = 1, DecimalPlaces = 2, Increment = 0.01M, Width = 260, Enabled = false };
        _newCoreProductThresholdCheckBox.CheckedChanged += (_, _) => _newCoreProductThresholdNumericUpDown.Enabled = _newCoreProductThresholdCheckBox.Checked;

        _candidateAutoPromoteMerchantCountCheckBox = new CheckBox { Text = "Override" };
        _candidateAutoPromoteMerchantCountNumericUpDown = new NumericUpDown { Minimum = 1, Maximum = 1_000, Width = 260, Enabled = false };
        _candidateAutoPromoteMerchantCountCheckBox.CheckedChanged += (_, _) => _candidateAutoPromoteMerchantCountNumericUpDown.Enabled = _candidateAutoPromoteMerchantCountCheckBox.Checked;

        AddRow(layout, "Correlation Auto Threshold", _correlationAutoThresholdCheckBox, _correlationAutoThresholdNumericUpDown);
        AddRow(layout, "New Core Product Threshold", _newCoreProductThresholdCheckBox, _newCoreProductThresholdNumericUpDown);
        AddRow(layout, "Candidate Auto-Promote Count", _candidateAutoPromoteMerchantCountCheckBox, _candidateAutoPromoteMerchantCountNumericUpDown);

        var hintLabel = new Label
        {
            Text = "Unchecked fields inherit from the global correlation_settings baseline.",
            AutoSize = false,
            Dock = DockStyle.Top,
            Height = 36,
            ForeColor = SystemColors.GrayText,
        };

        _saveButton = new Button { Text = "Save", DialogResult = DialogResult.OK, Width = 100 };
        _saveButton.Click += async (_, _) => await SaveAsync();
        _cancelButton = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 100 };

        var buttonPanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 48, Padding = new Padding(8) };
        buttonPanel.Controls.Add(_cancelButton);
        buttonPanel.Controls.Add(_saveButton);

        Controls.Add(layout);
        Controls.Add(hintLabel);
        Controls.Add(buttonPanel);
        AcceptButton = _saveButton;
        CancelButton = _cancelButton;
    }

    private static void AddRow(TableLayoutPanel layout, string label, Control checkBox, Control control)
    {
        var row = layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(checkBox, 0, row);
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 3, 3) }, 1, row);
        layout.Controls.Add(control, 2, row);
    }

    private async Task LoadAsync()
    {
        UseWaitCursor = true;
        try
        {
            var overrideSettings = _scope == TargetScope.Merchant
                ? await _repository.GetByMerchantIdAsync(_targetId)
                : await _repository.GetByMerchantFeedIdAsync(_targetId);

            if (overrideSettings is null)
                return;

            ApplyToUi(_correlationAutoThresholdCheckBox, _correlationAutoThresholdNumericUpDown, overrideSettings.CorrelationAutoThreshold);
            ApplyToUi(_newCoreProductThresholdCheckBox, _newCoreProductThresholdNumericUpDown, overrideSettings.NewCoreProductThreshold);
            ApplyToUi(_candidateAutoPromoteMerchantCountCheckBox, _candidateAutoPromoteMerchantCountNumericUpDown, overrideSettings.CandidateAutoPromoteMerchantCount);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to load correlation overrides: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private static void ApplyToUi(CheckBox checkBox, NumericUpDown numericUpDown, int? value)
    {
        if (value is null) return;
        checkBox.Checked = true;
        numericUpDown.Value = value.Value;
    }

    private static void ApplyToUi(CheckBox checkBox, NumericUpDown numericUpDown, double? value)
    {
        if (value is null) return;
        checkBox.Checked = true;
        numericUpDown.Value = (decimal)value.Value;
    }

    private async Task SaveAsync()
    {
        var overrideSettings = new CorrelationSettingsOverride
        {
            CorrelationAutoThreshold = _correlationAutoThresholdCheckBox.Checked ? (double)_correlationAutoThresholdNumericUpDown.Value : null,
            NewCoreProductThreshold = _newCoreProductThresholdCheckBox.Checked ? (double)_newCoreProductThresholdNumericUpDown.Value : null,
            CandidateAutoPromoteMerchantCount = _candidateAutoPromoteMerchantCountCheckBox.Checked ? (int)_candidateAutoPromoteMerchantCountNumericUpDown.Value : null,
        };

        try
        {
            if (_scope == TargetScope.Merchant)
                await _repository.UpsertMerchantOverrideAsync(_targetId, overrideSettings);
            else
                await _repository.UpsertMerchantFeedOverrideAsync(_targetId, overrideSettings);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to save correlation overrides: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            DialogResult = DialogResult.None;
        }
    }
}
