using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Settings;

namespace TBS.Admin;

/// <summary>
/// Edits the single global correlation_settings row (thresholds for the TBS.Services.Correlation engine).
/// Built entirely in code (no .Designer.cs/.resx split) since its layout is simple and static.
/// </summary>
public class GlobalFilterSettingsForm : Form
{
    private readonly ICorrelationSettingsRepository _repository;

    private NumericUpDown _correlationAutoThresholdNumericUpDown = null!;
    private NumericUpDown _newCoreProductThresholdNumericUpDown = null!;
    private NumericUpDown _candidateAutoPromoteMerchantCountNumericUpDown = null!;
    private Button _saveButton = null!;
    private Button _cancelButton = null!;

    private CorrelationSettings _settings = new();

    public GlobalFilterSettingsForm(ICorrelationSettingsRepository repository)
    {
        _repository = repository;
        BuildUi();
        Load += async (_, _) => await LoadAsync();
    }

    private void BuildUi()
    {
        Text = "Global Correlation Settings";
        Width = 560;
        Height = 260;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            Padding = new Padding(16),
            AutoSize = true,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));

        _correlationAutoThresholdNumericUpDown = new NumericUpDown { Minimum = 0, Maximum = 1, DecimalPlaces = 2, Increment = 0.01M, Width = 260 };
        _newCoreProductThresholdNumericUpDown = new NumericUpDown { Minimum = 0, Maximum = 1, DecimalPlaces = 2, Increment = 0.01M, Width = 260 };
        _candidateAutoPromoteMerchantCountNumericUpDown = new NumericUpDown { Minimum = 1, Maximum = 1_000, Width = 260 };

        AddRow(layout, "Correlation Auto Threshold", _correlationAutoThresholdNumericUpDown);
        AddRow(layout, "New Core Product Threshold", _newCoreProductThresholdNumericUpDown);
        AddRow(layout, "Candidate Auto-Promote Count", _candidateAutoPromoteMerchantCountNumericUpDown);

        _saveButton = new Button { Text = "Save", DialogResult = DialogResult.OK, Width = 100 };
        _saveButton.Click += async (_, _) => await SaveAsync();
        _cancelButton = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 100 };

        var buttonPanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 48, Padding = new Padding(8) };
        buttonPanel.Controls.Add(_cancelButton);
        buttonPanel.Controls.Add(_saveButton);

        Controls.Add(layout);
        Controls.Add(buttonPanel);
        AcceptButton = _saveButton;
        CancelButton = _cancelButton;
    }

    private static void AddRow(TableLayoutPanel layout, string label, Control control)
    {
        var row = layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 3, 3) }, 0, row);
        layout.Controls.Add(control, 1, row);
    }

    private async Task LoadAsync()
    {
        UseWaitCursor = true;
        try
        {
            _settings = await _repository.GetGlobalAsync();
            _correlationAutoThresholdNumericUpDown.Value = (decimal)_settings.CorrelationAutoThreshold;
            _newCoreProductThresholdNumericUpDown.Value = (decimal)_settings.NewCoreProductThreshold;
            _candidateAutoPromoteMerchantCountNumericUpDown.Value = _settings.CandidateAutoPromoteMerchantCount;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to load global correlation settings: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private async Task SaveAsync()
    {
        _settings.CorrelationAutoThreshold = (double)_correlationAutoThresholdNumericUpDown.Value;
        _settings.NewCoreProductThreshold = (double)_newCoreProductThresholdNumericUpDown.Value;
        _settings.CandidateAutoPromoteMerchantCount = (int)_candidateAutoPromoteMerchantCountNumericUpDown.Value;

        try
        {
            await _repository.UpsertGlobalAsync(_settings);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to save global correlation settings: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            DialogResult = DialogResult.None;
        }
    }
}
