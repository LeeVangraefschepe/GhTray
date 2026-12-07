using Avalonia;
using Avalonia.Controls;
using GhTray.GitHub;
using GhTray.Models;

namespace GhTray.UI;

public sealed class ItemsWindow : Window
{
    private const string PullRequestsTitle = "Pull requests";
    private const string IssuesTitle = "Issues";
    private const string BranchesTitle = "Branches";
    private const int ScreenMargin = 12;

    private readonly TabItem _pullRequestsTab = new() { Header = PullRequestsTitle, FontSize = Palette.TabFontSize };
    private readonly TabItem _issuesTab = new() { Header = IssuesTitle, FontSize = Palette.TabFontSize };
    private readonly TabItem _branchesTab = new() { Header = BranchesTitle, FontSize = Palette.TabFontSize };
    private readonly ItemListView _pullRequestList = new(isPullRequestList: true);
    private readonly ItemListView _issueList = new(isPullRequestList: false);
    private readonly BranchTreeView _branchTree;
    private readonly RefreshStatusBar _statusBar = new();
    private readonly TabControl _tabs = new() { Padding = new Thickness(0) };

    public ItemsWindow(GitHubClient gitHub)
    {
        _branchTree = new BranchTreeView(gitHub);

        ConfigureWindow();
        ConfigureTabs();

        _statusBar.RefreshRequested += OnRefreshRequested;
        DockPanel.SetDock(_statusBar, Dock.Bottom);
        Content = new DockPanel { Children = { _statusBar, _tabs } };
    }

    public event Action? RefreshRequested;

    public event Action? Revealed;

    public void ShowItems(IReadOnlyList<WorkItem> items, DateTime refreshedAt)
    {
        var pullRequests = items.Where(item => item.IsPullRequest).ToList();
        var issues = items.Where(item => !item.IsPullRequest).ToList();

        _pullRequestList.SetItems(pullRequests);
        _issueList.SetItems(issues);
        _pullRequestsTab.Header = $"{PullRequestsTitle} ({pullRequests.Count})";
        _issuesTab.Header = $"{IssuesTitle} ({issues.Count})";
        _branchTree.SetKnownRepositories(pullRequests.Concat(issues).Select(item => item.Repository));
        _statusBar.ShowRefreshed(refreshedAt);
    }

    public void ShowBusy() => _statusBar.ShowBusy();

    public void ShowError(string message) => _statusBar.ShowError(message);

    public void RepaintRelativeTimes()
    {
        _pullRequestList.RebuildRows();
        _issueList.RebuildRows();
    }

    public void ShowNearTray()
    {
        if (!IsVisible) PositionNearTray();

        Show();
        WindowState = WindowState.Normal;
        Activate();
        Revealed?.Invoke();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (e.CloseReason == WindowCloseReason.WindowClosing)
        {
            e.Cancel = true;
            Hide();
        }

        base.OnClosing(e);
    }

    private void ConfigureWindow()
    {
        Title = "GitHub - assigned to me";
        Width = 1260;
        Height = 560;
        MinWidth = 640;
        MinHeight = 300;
        WindowStartupLocation = WindowStartupLocation.Manual;
        ShowInTaskbar = false;
        FontSize = Palette.BodyFontSize;
        Background = Palette.Window;
    }

    private void ConfigureTabs()
    {
        _pullRequestsTab.Content = _pullRequestList;
        _issuesTab.Content = _issueList;
        _branchesTab.Content = _branchTree;
        _tabs.Items.Add(_pullRequestsTab);
        _tabs.Items.Add(_issuesTab);
        _tabs.Items.Add(_branchesTab);

        _branchTree.OpenRequested += Platform.BrowserLauncher.Open;

        foreach (var list in new[] { _pullRequestList, _issueList })
        {
            list.OpenRequested += Platform.BrowserLauncher.Open;
            list.RefreshRequested += () => RefreshRequested?.Invoke();
        }

        _tabs.SelectionChanged += (_, e) =>
        {
            // Ignore selection changes bubbling up from the branch tab's own list and pickers.
            if (e.Source != _tabs) return;

            if (_tabs.SelectedItem == _pullRequestsTab) _pullRequestList.FocusRows();
            else if (_tabs.SelectedItem == _issuesTab) _issueList.FocusRows();
            else
            {
                _branchTree.OnShown();
                _branchTree.FocusRows();
            }
        };
    }

    private void OnRefreshRequested()
    {
        RefreshRequested?.Invoke();
        if (_tabs.SelectedItem == _branchesTab) _branchTree.Reload();
    }

    private void PositionNearTray()
    {
        var screen = Screens.Primary;
        if (screen is null) return;

        var area = screen.WorkingArea;
        var widthInPixels = (int)(Width * screen.Scaling);
        var heightInPixels = (int)(Height * screen.Scaling);
        var margin = (int)(ScreenMargin * screen.Scaling);

        // Windows keeps its tray at the bottom; Linux panels (GNOME, KDE default) are usually at the top.
        var top = OperatingSystem.IsWindows() ? area.Bottom - heightInPixels - margin : area.Y + margin;
        Position = new PixelPoint(area.Right - widthInPixels - margin, top);
    }
}
