using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using GhTray.GitHub;
using GhTray.Models;

namespace GhTray.UI;

/// <summary>
/// Shows how a repository's branches stack on each other, derived from open pull requests
/// (each PR places its head branch under its base branch).
/// </summary>
internal sealed class BranchTreeView : Grid
{
    private static readonly string[] RowBackgroundResources =
    [
        "ListBoxItemBackground",
        "ListBoxItemBackgroundPointerOver",
        "ListBoxItemBackgroundPressed",
        "ListBoxItemBackgroundSelected",
        "ListBoxItemBackgroundSelectedPointerOver",
        "ListBoxItemBackgroundSelectedPressed",
        "ListBoxItemBackgroundSelectedUnfocused",
    ];

    private readonly GitHubClient _gitHub;
    private readonly ComboBox _repositoryPicker = new() { Width = 340, FontSize = Palette.BodyFontSize };
    private readonly ComboBox _basePicker = new() { Width = 300, FontSize = Palette.BodyFontSize };
    private readonly TextBlock _status = new() { Foreground = Palette.Muted, VerticalAlignment = VerticalAlignment.Center };
    private readonly ListBox _rows = new();
    private readonly TextBlock _emptyMessage = new();
    private readonly Dictionary<string, string> _chosenBaseByRepository = new(StringComparer.OrdinalIgnoreCase);

    private List<string> _knownRepositories = [];
    private List<string> _recentRepositories = [];
    private IReadOnlyList<string> _bases = [];
    private IReadOnlyList<BranchPullRequest> _pullRequests = [];
    private bool _hasRequestedRecentRepositories;
    private bool _isPopulatingPickers;
    private int _loadVersion;

    public BranchTreeView(GitHubClient gitHub)
    {
        _gitHub = gitHub;

        RowDefinitions = new RowDefinitions { new(GridLength.Auto), new(1, GridUnitType.Star) };
        Background = Palette.Window;

        var toolbar = CreateToolbar();
        ConfigureRows();
        ConfigureEmptyMessage();

        SetRow(_rows, 1);
        SetRow(_emptyMessage, 1);
        Children.Add(toolbar);
        Children.Add(_rows);
        Children.Add(_emptyMessage);
        ShowMessage("Pick a repository to see its branch tree");
    }

    public event Action<string>? OpenRequested;

    private string? SelectedRepository => _repositoryPicker.SelectedItem as string;

    private string? SelectedBase => _basePicker.SelectedItem as string;

    private BranchTreeRow? SelectedRow => _rows.SelectedItem as BranchTreeRow;

    public void FocusRows() => _rows.Focus();

    /// <summary>Repositories from the assigned work items; listed first because they are the likeliest picks.</summary>
    public void SetKnownRepositories(IEnumerable<string> repositories)
    {
        var known = repositories.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (known.SequenceEqual(_knownRepositories, StringComparer.OrdinalIgnoreCase)) return;

        _knownRepositories = known;
        PopulateRepositoryPicker();
    }

    /// <summary>Called when the tab becomes visible: fetch the wider repository list once, lazily.</summary>
    public async void OnShown()
    {
        if (_hasRequestedRecentRepositories) return;

        _hasRequestedRecentRepositories = true;
        try
        {
            _recentRepositories = (await _gitHub.GetRecentRepositoriesAsync()).ToList();
            PopulateRepositoryPicker();
        }
        catch (Exception ex)
        {
            _hasRequestedRecentRepositories = false;
            if (SelectedRepository is null) ShowMessage($"Could not list repositories: {ex.Message}");
        }
    }

    public async void Reload()
    {
        if (SelectedRepository is { } repository) await LoadAsync(repository);
    }

    private Control CreateToolbar()
    {
        var reloadButton = new Button { Content = "Reload", Padding = new Thickness(10, 2), FontSize = Palette.SmallFontSize + 1 };
        reloadButton.Click += (_, _) => Reload();

        _repositoryPicker.SelectionChanged += async (_, _) =>
        {
            if (!_isPopulatingPickers && SelectedRepository is { } repository) await LoadAsync(repository);
        };
        _basePicker.SelectionChanged += (_, _) =>
        {
            if (_isPopulatingPickers || SelectedRepository is not { } repository || SelectedBase is not { } baseBranch) return;

            _chosenBaseByRepository[repository] = baseBranch;
            ShowTree(baseBranch);
        };

        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        panel.Children.Add(Caption("Repository"));
        panel.Children.Add(_repositoryPicker);
        panel.Children.Add(Caption("Base branch", leftMargin: 12));
        panel.Children.Add(_basePicker);
        panel.Children.Add(reloadButton);
        panel.Children.Add(_status);

        return new Border
        {
            Background = Palette.HeaderFill,
            BorderBrush = Palette.HeaderBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(12, 6),
            Child = panel,
        };
    }

    private static TextBlock Caption(string text, double leftMargin = 0) => new()
    {
        Text = text,
        Foreground = Palette.Muted,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(leftMargin, 0, 0, 0),
    };

    private void ConfigureRows()
    {
        _rows.Background = Palette.Window;
        _rows.BorderThickness = new Thickness(0);
        _rows.SelectionMode = SelectionMode.Single;
        _rows.ItemTemplate = new FuncDataTemplate<BranchTreeRow>((row, _) => row is null ? null : new BranchTreeRowView(row));
        _rows.Styles.Add(new Style(selector => selector.OfType<ListBoxItem>())
        {
            Setters =
            {
                new Setter(TemplatedControl.PaddingProperty, new Thickness(0)),
                new Setter(MinHeightProperty, 0.0),
            },
        });
        foreach (var resource in RowBackgroundResources) _rows.Resources[resource] = Brushes.Transparent;

        _rows.SelectionChanged += (_, e) =>
        {
            foreach (var removed in e.RemovedItems.OfType<BranchTreeRow>()) removed.IsSelected = false;
            foreach (var added in e.AddedItems.OfType<BranchTreeRow>()) added.IsSelected = true;
        };
        _rows.DoubleTapped += (_, e) =>
        {
            var isOnRow = (e.Source as Visual)?.GetSelfAndVisualAncestors().OfType<ListBoxItem>().Any() ?? false;
            if (isOnRow) OpenSelected();
        };
        _rows.KeyDown += (_, e) =>
        {
            switch (e.Key)
            {
                case Key.Enter:
                    OpenSelected();
                    e.Handled = true;
                    break;
                case Key.F5:
                    Reload();
                    e.Handled = true;
                    break;
            }
        };

        ConfigureContextMenu();
    }

    private void ConfigureContextMenu()
    {
        var openItem = new MenuItem { Header = "Open pull request" };
        openItem.Click += (_, _) => OpenSelected();

        var useAsBaseItem = new MenuItem { Header = "Use as base branch" };
        useAsBaseItem.Click += (_, _) =>
        {
            if (SelectedRow is { } row) _basePicker.SelectedItem = row.Node.Name;
        };

        var copyNameItem = new MenuItem { Header = "Copy branch name" };
        copyNameItem.Click += async (_, _) => await CopyAsync(SelectedRow?.Node.Name);

        var copyLinkItem = new MenuItem { Header = "Copy pull request link" };
        copyLinkItem.Click += async (_, _) => await CopyAsync(SelectedRow?.Node.PullRequest?.Url);

        var menu = new ContextMenu { ItemsSource = new[] { openItem, useAsBaseItem, copyNameItem, copyLinkItem } };
        menu.Opening += (_, _) =>
        {
            var row = SelectedRow;
            var hasPullRequest = row?.Node.PullRequest is not null;
            openItem.IsEnabled = hasPullRequest;
            copyLinkItem.IsEnabled = hasPullRequest;
            copyNameItem.IsEnabled = row is not null;
            useAsBaseItem.IsEnabled = row is { IsRoot: false } && _bases.Contains(row.Node.Name);
        };
        _rows.ContextMenu = menu;
    }

    private void ConfigureEmptyMessage()
    {
        _emptyMessage.Foreground = Palette.Muted;
        _emptyMessage.HorizontalAlignment = HorizontalAlignment.Center;
        _emptyMessage.VerticalAlignment = VerticalAlignment.Top;
        _emptyMessage.TextWrapping = TextWrapping.Wrap;
        _emptyMessage.Margin = new Thickness(20, 40, 20, 0);
    }

    private void PopulateRepositoryPicker()
    {
        var repositories = _knownRepositories.Concat(_recentRepositories).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var selected = SelectedRepository;

        _isPopulatingPickers = true;
        _repositoryPicker.ItemsSource = repositories;
        _repositoryPicker.SelectedItem = repositories.FirstOrDefault(name => string.Equals(name, selected, StringComparison.OrdinalIgnoreCase));
        _isPopulatingPickers = false;

        // First fill: pick the top repository so the tab shows something right away.
        if (selected is null && repositories.Count > 0) _repositoryPicker.SelectedIndex = 0;
    }

    private async Task LoadAsync(string repository)
    {
        var version = ++_loadVersion;
        _status.Text = "Loading...";

        try
        {
            var pullRequests = await _gitHub.GetOpenPullRequestBranchesAsync(repository);
            if (version != _loadVersion) return;

            _pullRequests = pullRequests;
            _status.Text = $"{pullRequests.Count} open pull request{(pullRequests.Count == 1 ? "" : "s")} · refreshed {DateTime.Now:HH:mm}";
            PopulateBasePicker(repository);
        }
        catch (Exception ex)
        {
            if (version != _loadVersion) return;

            _status.Text = "";
            _pullRequests = [];
            _bases = [];
            _basePicker.ItemsSource = null;
            ShowMessage($"Could not load pull requests for {repository}: {ex.Message}");
        }
    }

    private void PopulateBasePicker(string repository)
    {
        _bases = BranchTreeBuilder.CandidateBases(_pullRequests);
        var preferred = _chosenBaseByRepository.TryGetValue(repository, out var chosen) && _bases.Contains(chosen)
            ? chosen
            : _bases.FirstOrDefault();

        _isPopulatingPickers = true;
        _basePicker.ItemsSource = _bases;
        _basePicker.SelectedItem = preferred;
        _isPopulatingPickers = false;

        if (preferred is null) ShowMessage($"{repository} has no open pull requests, so there is no branch tree to show");
        else ShowTree(preferred);
    }

    private void ShowTree(string baseBranch)
    {
        var selectedName = SelectedRow?.Node.Name;
        var rows = BranchTreeRow.Flatten(BranchTreeBuilder.Build(baseBranch, _pullRequests));

        _rows.ItemsSource = rows;
        _rows.SelectedItem = rows.FirstOrDefault(row => row.Node.Name == selectedName);
        _emptyMessage.IsVisible = false;
        _rows.IsVisible = true;
    }

    private void ShowMessage(string message)
    {
        _rows.ItemsSource = null;
        _emptyMessage.Text = message;
        _emptyMessage.IsVisible = true;
        _rows.IsVisible = false;
    }

    private void OpenSelected()
    {
        if (SelectedRow?.Node.PullRequest is { } pullRequest) OpenRequested?.Invoke(pullRequest.Url);
    }

    private async Task CopyAsync(string? text)
    {
        if (text is null) return;

        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is not null) await clipboard.SetTextAsync(text);
    }
}
