using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models;

namespace TBS.Admin;

/// <summary>
/// Operator view over cover image rights state.
///
/// Two tabs answering two different questions:
///   Takedowns  - which covers have been suppressed at a merchant's request, and undo.
///   Copyright  - which covers were imported despite carrying copyright metadata, via the
///                ingestion failsafe that fires when no metadata-free candidate exists.
///
/// Flagging a takedown here only sets the database flag. Stored bytes are removed by
/// TBS.Services.Images, which owns the storage volume; the admin tool has no access to it.
/// </summary>
public class CoverImageManagementForm : Form
{
    private readonly ICoverCandidateRepository _repository;

    private readonly BindingSource _takedownBinding = new();
    private readonly BindingSource _copyrightBinding = new();
    private readonly DataGridView _takedownGrid = new();
    private readonly DataGridView _copyrightGrid = new();
    private readonly TabControl _tabs = new();

    public CoverImageManagementForm(ICoverCandidateRepository repository)
    {
        _repository = repository;

        Text = "The Book Saver - Cover Image Management";
        Size = new System.Drawing.Size(1500, 900);
        WindowState = FormWindowState.Maximized;

        BuildLayout();

        Load += async (_, _) => await ReloadAsync();
    }

    private void BuildLayout()
    {
        _tabs.Dock = DockStyle.Fill;

        var takedownPage = new TabPage("Takedowns");
        ConfigureGrid(_takedownGrid, _takedownBinding);
        takedownPage.Controls.Add(_takedownGrid);
        takedownPage.Controls.Add(BuildTakedownToolbar());
        _tabs.TabPages.Add(takedownPage);

        var copyrightPage = new TabPage("Imported with copyright metadata");
        ConfigureGrid(_copyrightGrid, _copyrightBinding);
        copyrightPage.Controls.Add(_copyrightGrid);
        copyrightPage.Controls.Add(BuildCopyrightToolbar());
        _tabs.TabPages.Add(copyrightPage);

        Controls.Add(_tabs);
    }

    private static void ConfigureGrid(DataGridView grid, BindingSource binding)
    {
        grid.Dock = DockStyle.Fill;
        grid.DataSource = binding;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
    }

    private Control BuildTakedownToolbar()
    {
        var panel = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(6) };

        var restore = new Button { Text = "Restore (clear takedown)", AutoSize = true, Height = 30 };
        restore.Click += async (_, _) => await SetTakedownForSelectionAsync(_takedownGrid, takenDown: false);

        var refresh = new Button { Text = "Refresh", AutoSize = true, Height = 30 };
        refresh.Click += async (_, _) => await ReloadAsync();

        panel.Controls.Add(restore);
        panel.Controls.Add(refresh);
        return panel;
    }

    private Control BuildCopyrightToolbar()
    {
        var panel = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(6) };

        var takedown = new Button { Text = "Flag takedown", AutoSize = true, Height = 30 };
        takedown.Click += async (_, _) => await SetTakedownForSelectionAsync(_copyrightGrid, takenDown: true);

        var refresh = new Button { Text = "Refresh", AutoSize = true, Height = 30 };
        refresh.Click += async (_, _) => await ReloadAsync();

        panel.Controls.Add(takedown);
        panel.Controls.Add(refresh);
        return panel;
    }

    private async Task ReloadAsync()
    {
        try
        {
            UseWaitCursor = true;
            Cursor.Current = Cursors.WaitCursor;

            _takedownBinding.DataSource = (await _repository.GetTakenDownAsync()).ToList();
            _copyrightBinding.DataSource = (await _repository.GetCopyrightImportedAsync()).ToList();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to load cover image data: {ex.Message}", "Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            Cursor.Current = Cursors.Default;
        }
    }

    private async Task SetTakedownForSelectionAsync(DataGridView grid, bool takenDown)
    {
        if (grid.CurrentRow?.DataBoundItem is not CoreProductCoverView row)
        {
            MessageBox.Show(this, "Select a row first.", "No selection",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string? reason = null;
        if (takenDown)
        {
            reason = PromptForReason();
            if (reason is null) return; // cancelled
        }
        else
        {
            var confirm = MessageBox.Show(this,
                $"Clear the takedown for '{row.ProductName}' ({row.MerchantName})?\n\n" +
                "The image will become eligible for re-acquisition on the next cycle.",
                "Confirm restore", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;
        }

        try
        {
            await _repository.SetTakedownAsync(row.CoverCandidateId, takenDown, reason);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to update takedown: {ex.Message}", "Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>Minimal prompt. Returns null when cancelled, so an empty reason stays distinguishable.</summary>
    private string? PromptForReason()
    {
        using var dialog = new Form
        {
            Text = "Takedown reason",
            Size = new System.Drawing.Size(520, 190),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
        };

        var label = new Label
        {
            Text = "Who requested this, and on what grounds?",
            Dock = DockStyle.Top,
            Height = 28,
            Padding = new Padding(10, 8, 0, 0),
        };

        var input = new TextBox { Dock = DockStyle.Top, Margin = new Padding(10) };
        var ok = new Button { Text = "Flag takedown", DialogResult = DialogResult.OK, Dock = DockStyle.Right, Width = 130 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Dock = DockStyle.Right, Width = 100 };

        var buttons = new Panel { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(10) };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);

        dialog.Controls.Add(input);
        dialog.Controls.Add(label);
        dialog.Controls.Add(buttons);
        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;

        return dialog.ShowDialog(this) == DialogResult.OK ? input.Text : null;
    }
}
