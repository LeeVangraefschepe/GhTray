using GhTray.Models;

namespace GhTray.UI;

internal sealed class BranchTreeRow(string prefix, BranchNode node, int index)
{
    private bool _isSelected;

    public event Action? SelectionChanged;

    /// <summary>Box-drawing guide lines (e.g. "│   ├── ") drawn before the branch name.</summary>
    public string Prefix { get; } = prefix;

    public BranchNode Node { get; } = node;

    public bool IsRoot { get; } = index == 0;

    public bool IsStriped { get; } = index % 2 == 1;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;

            _isSelected = value;
            SelectionChanged?.Invoke();
        }
    }

    public static List<BranchTreeRow> Flatten(BranchNode root)
    {
        var rows = new List<BranchTreeRow>();
        Add(root, "", "");
        return rows;

        void Add(BranchNode node, string prefix, string childPrefix)
        {
            rows.Add(new BranchTreeRow(prefix, node, rows.Count));
            for (var i = 0; i < node.Children.Count; i++)
            {
                var isLast = i == node.Children.Count - 1;
                Add(node.Children[i], childPrefix + (isLast ? "└── " : "├── "), childPrefix + (isLast ? "    " : "│   "));
            }
        }
    }
}
