using Chronikologio.Core;
using Opsis.UI;

namespace Chronikologio.UI;

/// <summary>
/// The settings window: the look (theme), the country and language and, in the stand-alone app, the updates, in cards in the colours of the theme. Every change is applied at once
/// through the window and saved; there is no OK button to forget. "Reset" returns the look to its defaults, "Shortcuts" lists the keys.
/// </summary>
public sealed class SettingsDialog : Form
{
    private readonly MainWindow _window;
    private readonly FlatComboBox _theme = NewCombo(), _region = NewCombo(), _language = NewCombo(), _astronomySite = NewCombo();
    private readonly FlatCheckBox _animations = new() { AutoSize = true };
    private readonly Label _animationsLabel = new();
    private readonly FlatCheckBox _autoUpdate = new() { AutoSize = true };
    private readonly Opsis.UI.FlatButton _checkNow = new() { Width = 220, Height = 32 };
    private readonly Opsis.UI.FlatButton _install = new() { Width = 220, Height = 32, Enabled = false };
    private readonly Opsis.UI.FlatButton _notes = new() { Width = 220, Height = 32, Enabled = false };
    private readonly Label _updateStatus = new() { Width = 300, Height = 44, AutoEllipsis = true };
    private CancellationTokenSource? _releaseCheck;
    private UpdateInfo? _updateOffer;
    private bool _installing;
    private string _updateStatusKey = "upd.current";
    private readonly Label _note = new() { AutoSize = false, Height = 34, Dock = DockStyle.Bottom, Tag = "muted" };
    private readonly Opsis.UI.FlatButton _reset = new() { Width = 190, Height = 34 };
    private readonly Opsis.UI.FlatButton _shortcuts = new() { Width = 170, Height = 34 };
    private readonly Opsis.UI.FlatButton _close = new() { Width = 110, Height = 34 };
    private readonly List<(Panel Card, Label Head)> _cards = new();
    private readonly List<Label> _labels = new();
    private readonly Label _lookLabel = new(), _regionLabel = new(), _languageLabel = new(), _siteLabel = new();
    private bool _filling;

    private readonly Dictionary<FlatComboBox, List<Choice>> _choices = new();

    // the combo boxes of Opsis.UI: drawn in the colours of the theme, no white boxes
    private static FlatComboBox NewCombo() => new() { Width = 300, Height = 32 };

    public SettingsDialog(MainWindow window)
    {
        _window = window;
        Font = new Font("Segoe UI", 10f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        Padding = new Padding(16);
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };

        var look = AddCard(Loc.T("settings.group.look"), (_lookLabel, _theme), (_animationsLabel, _animations));
        var calendar = AddCard(Loc.T("settings.group.calendar"), (_regionLabel, _region), (_languageLabel, _language), (_siteLabel, _astronomySite));
        var updates = window.UpdatesEnabled ? AddCard(Loc.T("settings.group.updates"), (new Label(), _autoUpdate), (new Label(), _checkNow), (new Label(), _install), (new Label(), _notes), (new Label(), _updateStatus)) : null;
        ClientSize = new Size(560, Math.Min(472 + (updates is null ? 0 : 278), Math.Max(400, Screen.FromControl(window).WorkingArea.Height - 100)));

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 10, 0, 0) };
        buttons.Controls.Add(_close);
        buttons.Controls.Add(_reset);
        buttons.Controls.Add(_shortcuts);
        // dock order: the last added is laid out first, so the card that must be on top is added last
        var stack = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        look.Dock = DockStyle.Top; calendar.Dock = DockStyle.Top;
        if (updates is not null) { updates.Dock = DockStyle.Top; stack.Controls.Add(updates); stack.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12 }); }
        stack.Controls.Add(calendar);
        stack.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12 });   // the gap between the cards
        stack.Controls.Add(look);
        Controls.Add(stack);
        Controls.Add(_note);
        Controls.Add(buttons);

        Fill();
        _theme.SelectedIndexChanged += (_, _) => { if (!_filling && Chosen(_theme) is { } c) _window.ChooseTheme(c.Key); };
        _region.SelectedIndexChanged += (_, _) => { if (!_filling && Chosen(_region) is { } c) { _window.ChooseRegion(c.Key); Fill(); } };
        _language.SelectedIndexChanged += (_, _) => { if (!_filling && Chosen(_language) is { } c) { _window.ChooseLanguage(c.Key); } };
        _astronomySite.SelectedIndexChanged += (_, _) => { if (!_filling && Chosen(_astronomySite) is { } c) _window.AstronomySiteSetting = c.Key; };
        _animations.CheckedChanged += (_, _) => { if (!_filling) _window.Animations = _animations.Checked; };
        _autoUpdate.CheckedChanged += (_, _) => { if (!_filling) _window.AutoUpdateCheck = _autoUpdate.Checked; };
        _checkNow.Click += async (_, _) => await CheckUpdateAsync();
        _install.Click += async (_, _) => await InstallUpdateAsync();
        _notes.Click += (_, _) => OpenReleaseNotes();
        FormClosing += (_, e) => { if (_installing) e.Cancel = true; else _releaseCheck?.Cancel(); };
        _reset.Click += (_, _) => { _window.ResetLook(); Fill(); };
        _shortcuts.Click += (_, _) => _window.ShowShortcuts();
        _close.Click += (_, _) => Close();
        ActiveControl = _close;   // no combo box starts with its text selected
        Loc.Changed += ApplyTexts;
        ChronikologioTheme.Changed += Restyle;
        FormClosed += (_, _) => { Loc.Changed -= ApplyTexts; ChronikologioTheme.Changed -= Restyle; };
        ApplyTexts();
        Restyle();
    }

    private sealed record Choice(string Key, string Text)
    {
        public override string ToString() => Text;
    }

    private Panel AddCard(string heading, params (Label Label, Control Control)[] rows)
    {
        var card = new Panel { Height = 28 + 12 + 10 + rows.Length * 46 + 4, Padding = new Padding(16, 12, 16, 10), Tag = "card" };   // the heading, the padding and the full height of every row (the combo boxes were cut at the bottom)
        var head = new Label { Text = heading, AutoSize = false, Dock = DockStyle.Top, Height = 28, Font = new Font("Segoe UI", 11f, FontStyle.Bold) };
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = rows.Length };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < rows.Length; i++)
        {
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            var label = rows[i].Label;
            label.AutoSize = false; label.Dock = DockStyle.Fill; label.TextAlign = ContentAlignment.MiddleLeft;
            _labels.Add(label);
            table.Controls.Add(label, 0, i);
            rows[i].Control.Anchor = AnchorStyles.Left;
            table.Controls.Add(rows[i].Control, 1, i);
        }
        card.Controls.Add(table);
        card.Controls.Add(head);
        _cards.Add((card, head));
        card.Margin = new Padding(0, 0, 0, 12);
        return card;
    }

    private Choice? Chosen(FlatComboBox box) =>
        _choices.TryGetValue(box, out var list) && box.SelectedIndex >= 0 && box.SelectedIndex < list.Count ? list[box.SelectedIndex] : null;

    private void Choices(FlatComboBox box, IEnumerable<Choice> choices, string current)
    {
        var list = choices.ToList();
        _choices[box] = list;
        var index = Math.Max(0, list.FindIndex(c => c.Key == current));
        box.SetItems(list.Select(c => c.Text), index);
    }

    private void Fill()
    {
        _filling = true;
        try
        {
            Choices(_theme, ChronikologioTheme.Names.Select(n => new Choice(n, ChronikologioTheme.DisplayName(n))), ChronikologioTheme.Name);
            Choices(_region, Countries.All.Select(c => new Choice(c.Region, Loc.T("region." + c.Region))), _window.Region);
            Choices(_language, new[] { "auto", "el", "en" }.Select(c => new Choice(c, Loc.T("language." + c))), _window.LanguageSetting);
            Choices(_astronomySite, new[] { new Choice("auto", Loc.Language == "en" ? "By country" : "Ανά χώρα") }.Concat(SkyCalendar.Sites.Select(s => new Choice(s.Id, AstronomyPage.SiteName(s.Id)))), _window.AstronomySiteSetting);
            _animations.Checked = _window.Animations;
            _autoUpdate.Checked = _window.AutoUpdateCheck;
        }
        finally { _filling = false; }
    }

    private void ApplyTexts()
    {
        Text = Loc.T("settings.title");
        _cards[0].Head.Text = Loc.T("settings.group.look");
        _cards[1].Head.Text = Loc.T("settings.group.calendar");
        if (_cards.Count > 2) _cards[2].Head.Text = Loc.T("settings.group.updates");
        _lookLabel.Text = Loc.T("settings.theme");
        _animationsLabel.Text = Loc.Language == "en" ? "Animation" : "Κίνηση";
        _animations.Text = Loc.Language == "en" ? "Decorative animation (more CPU)" : "Κινούμενα γραφικά (περισσότερη CPU)";
        _regionLabel.Text = Loc.T("settings.region");
        _languageLabel.Text = Loc.T("settings.language");
        _siteLabel.Text = Loc.Language == "en" ? "Astronomy site" : "Τόπος αστρονομίας";
        _autoUpdate.Text = Loc.T("upd.menu.auto");
        RefreshUpdateControls();
        _note.Text = Loc.T("settings.note");
        _reset.Text = Loc.T("settings.reset");
        _shortcuts.Text = Loc.T("menu.shortcuts");
        _close.Text = Loc.T("settings.close");
        Fill();
    }

    private void RefreshUpdateControls()
    {
        _checkNow.Text = Loc.T(_releaseCheck is null ? "upd.menu.check" : "upd.cancel");
        _checkNow.Enabled = !_installing && _window.UpdatesEnabled;
        _install.Text = Loc.T("upd.install");
        _notes.Text = Loc.T("upd.notes");
        _install.Enabled = !_installing && _releaseCheck is null && _updateOffer is not null;
        _notes.Enabled = !_installing && _releaseCheck is null && _updateOffer is { } info && UpdateChecker.IsTrustedReleasePage(info.PageUrl);
        _updateStatus.Text = _updateStatusKey switch
        {
            "upd.current" or "upd.uptodate" => string.Format(Loc.T(_updateStatusKey), UpdateChecker.Norm(UpdateChecker.Current)),
            "upd.heading" when _updateOffer is { } offer => string.Format(Loc.T(_updateStatusKey), offer.Version.ToString(3)),
            _ => Loc.T(_updateStatusKey)
        };
        _updateStatus.AccessibleName = _updateStatus.Text;
    }

    private async Task CheckUpdateAsync()
    {
        if (!_window.UpdatesEnabled || _installing) return;
        if (_releaseCheck is { } pending) { pending.Cancel(); return; }
        using var cts = new CancellationTokenSource();
        _releaseCheck = cts;
        _updateOffer = null;
        _updateStatusKey = "upd.checking";
        RefreshUpdateControls();
        try
        {
            var result = await _window.CheckUpdatesInSettingsAsync(cts.Token);
            if (IsDisposed || Disposing) return;
            cts.Token.ThrowIfCancellationRequested();
            _updateOffer = result.Outcome == UpdateOutcome.Available ? result.Update : null;
            _updateStatusKey = result.Outcome switch
            {
                UpdateOutcome.Available when _updateOffer is not null => "upd.heading",
                UpdateOutcome.UpToDate => "upd.uptodate",
                UpdateOutcome.NoNetwork => "upd.nonet",
                UpdateOutcome.NoInstaller => "upd.noinstaller",
                UpdateOutcome.TooSoon => "upd.busy",
                _ => "upd.bad"
            };
        }
        catch (OperationCanceledException) { _updateStatusKey = "upd.cancelled"; }
        finally
        {
            _releaseCheck = null;
            if (!IsDisposed && !Disposing) RefreshUpdateControls();
        }
    }

    private async Task InstallUpdateAsync()
    {
        if (_installing || _releaseCheck is not null || _updateOffer is not { } offer) return;
        _installing = true;
        RefreshUpdateControls();
        bool launched = false;
        try { launched = await _window.InstallUpdateInSettingsAsync(this, offer); }
        finally
        {
            _installing = false;
            if (!IsDisposed && !Disposing) RefreshUpdateControls();
        }
        if (launched && !IsDisposed && !Disposing) { Close(); _window.Close(); }
    }

    private void OpenReleaseNotes()
    {
        if (_updateOffer is not { } offer || !UpdateChecker.IsTrustedReleasePage(offer.PageUrl)) return;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(offer.PageUrl) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { _updateStatusKey = "upd.notes.failed"; RefreshUpdateControls(); }
    }

    private void Restyle()
    {
        var p = ChronikologioTheme.Palette;
        BackColor = p.Background;
        ForeColor = p.Text;
        foreach (var (card, head) in _cards) { card.BackColor = p.Surface; card.ForeColor = p.Text; head.BackColor = p.Surface; head.ForeColor = p.Accent; }
        foreach (var l in _labels) { l.BackColor = p.Surface; l.ForeColor = p.Text; }
        _animations.BackColor = p.Surface; _animations.ForeColor = p.Text;
        _autoUpdate.BackColor = p.Surface; _autoUpdate.ForeColor = p.Text;
        _note.BackColor = p.Background; _note.ForeColor = p.TextMuted;
        _updateStatus.BackColor = p.Surface; _updateStatus.ForeColor = p.Text;
        foreach (var table in _cards.SelectMany(c => c.Card.Controls.OfType<TableLayoutPanel>())) table.BackColor = p.Surface;
        Invalidate(true);
    }

    /// <summary>Opens the window over its owner and returns when it is closed.</summary>
    public static void ShowFor(MainWindow owner)
    {
        using var dialog = new SettingsDialog(owner);
        AppIcon.Inherit(dialog, owner); dialog.ShowDialog(owner);
    }

    // test helpers
    public IReadOnlyList<string> Themes => _choices[_theme].Select(c => c.Key).ToList();
    public void Pick(string which, string key)
    {
        FlatComboBox box = which switch { "theme" => _theme, "region" => _region, "astronomy-site" => _astronomySite, _ => _language };
        box.SelectedIndex = _choices[box].FindIndex(c => c.Key == key);
    }
    public void Reset() => _reset.PerformClick();
}
