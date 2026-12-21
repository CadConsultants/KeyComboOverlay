namespace KeyComboOverlay;

/// <summary>Property-grid settings editor with live preview.</summary>
internal sealed class SettingsForm : Form
{
    private readonly AppSettings _original;
    private AppSettings _working;
    private readonly PropertyGrid _grid;
    private readonly Action<AppSettings> _apply;
    private readonly Action _preview;
    private bool _saved;

    public SettingsForm(AppSettings current, Action<AppSettings> apply, Action preview)
    {
        _original = current;
        _working = current.Clone();
        _apply = apply;
        _preview = preview;

        Text = "Key Combo Overlay – Settings";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(520, 680);
        MinimumSize = new Size(420, 400);
        ShowIcon = false;

        _grid = new PropertyGrid
        {
            Dock = DockStyle.Fill,
            SelectedObject = _working,
            PropertySort = PropertySort.Categorized,
            ToolbarVisible = false,
        };
        _grid.PropertyValueChanged += (_, _) => { ApplyWorking(); _preview(); };

        var path = new LinkLabel
        {
            Text = AppSettings.FilePath,
            Dock = DockStyle.Top,
            AutoEllipsis = true,
            Padding = new Padding(6, 6, 6, 0),
            Height = 26,
        };
        path.LinkClicked += (_, _) => TrayContext.OpenInEditor(AppSettings.FilePath);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(6),
        };
        var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
        var save = new Button { Text = "Save", AutoSize = true };
        var previewButton = new Button { Text = "Preview", AutoSize = true };
        var reset = new Button { Text = "Reset to defaults", AutoSize = true };
        save.Click += (_, _) => Save();
        previewButton.Click += (_, _) => { ApplyWorking(); _preview(); };
        reset.Click += (_, _) =>
        {
            _working = new AppSettings();
            _grid.SelectedObject = _working;
            ApplyWorking();
            _preview();
        };
        buttons.Controls.AddRange([cancel, save, previewButton, reset]);

        Controls.Add(_grid);
        Controls.Add(path);
        Controls.Add(buttons);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private void ApplyWorking()
    {
        _working.Normalize();
        _grid.Refresh();
        _apply(_working);
    }

    private void Save()
    {
        try
        {
            _working.Normalize();
            _working.Save();
            _saved = true;
            _apply(_working);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Could not save settings:\n{ex.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (!_saved) _apply(_original); // revert live preview changes
        base.OnFormClosed(e);
    }
}
