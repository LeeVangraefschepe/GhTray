using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace GhTray.UI;

internal sealed class BranchTreeRowView : Border
{
    private const double RowHeight = 26;
    private static readonly FontFamily Monospace = new("Cascadia Mono, Consolas, DejaVu Sans Mono, Liberation Mono, monospace");

    private readonly BranchTreeRow _row;

    public BranchTreeRowView(BranchTreeRow row)
    {
        _row = row;
        Height = RowHeight;
        Padding = new Thickness(12, 0);
        Child = CreateContent();
        UpdateBackground();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _row.SelectionChanged += UpdateBackground;
        UpdateBackground();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _row.SelectionChanged -= UpdateBackground;
        base.OnDetachedFromVisualTree(e);
    }

    private Control CreateContent()
    {
        var panel = new DockPanel { VerticalAlignment = VerticalAlignment.Center };

        AddLeft(panel, new TextBlock { Text = _row.Prefix, FontFamily = Monospace, Foreground = Palette.Muted });
        AddLeft(panel, new TextBlock
        {
            Text = _row.Node.Name,
            FontFamily = Monospace,
            FontWeight = _row.IsRoot ? FontWeight.Bold : FontWeight.Normal,
            Foreground = _row.Node.PullRequest?.IsDraft == true ? Palette.Muted : Palette.Text,
        });

        if (_row.Node.PullRequest is { } pullRequest)
        {
            AddLeft(panel, new TextBlock { Text = "#" + pullRequest.Number, Foreground = Palette.Accent, Margin = new Thickness(14, 0, 8, 0) });
            if (pullRequest.IsDraft) AddLeft(panel, CreateDraftPill());

            panel.Children.Add(new TextBlock
            {
                Text = string.IsNullOrEmpty(pullRequest.Author) ? pullRequest.Title : $"{pullRequest.Title}  ·  {pullRequest.Author}",
                Foreground = Palette.Muted,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
        }
        else
        {
            panel.Children.Add(new TextBlock());
        }

        foreach (var child in panel.Children) child.VerticalAlignment = VerticalAlignment.Center;
        return panel;
    }

    private static Border CreateDraftPill() => new()
    {
        Width = 44,
        Height = 16,
        Background = Palette.PillFill,
        CornerRadius = new CornerRadius(2),
        Margin = new Thickness(0, 0, 8, 0),
        Child = new TextBlock
        {
            Text = "DRAFT",
            FontSize = Palette.PillFontSize,
            FontWeight = FontWeight.Bold,
            Foreground = Palette.Muted,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        },
    };

    private static void AddLeft(DockPanel panel, Control control)
    {
        DockPanel.SetDock(control, Dock.Left);
        panel.Children.Add(control);
    }

    private void UpdateBackground()
    {
        Background = _row.IsSelected ? Palette.Selection
            : _row.IsStriped ? Palette.Stripe
            : Palette.Window;
    }
}
