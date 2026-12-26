using Avalonia.Controls;
using Avalonia.Media;
using XmlKit.Schema;

namespace XmlKit.Controls;

/// <summary>Reusable schema browser. Materializes UI children only when a branch is opened.</summary>
public sealed class SchemaTreeView : UserControl
{
    private readonly TreeView _tree = new();
    public IReadOnlyList<SchemaNode> Roots { get; private set; } = [];
    public SchemaNode? SelectedNode => (_tree.SelectedItem as TreeViewItem)?.Tag as SchemaNode;
    public event EventHandler? SelectedNodeChanged;

    public SchemaTreeView()
    {
        Content = _tree;
        _tree.SelectionChanged += (_, _) => SelectedNodeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetRoots(IEnumerable<SchemaNode> nodes)
    {
        Roots = nodes.ToArray();
        _tree.Items.Clear();
        foreach (var node in Roots) _tree.Items.Add(Create(node));
    }

    public bool SelectPath(IReadOnlyList<SchemaNode> ancestors)
    {
        if (ancestors.Count == 0) return false;
        IEnumerable<object?> items = _tree.Items;
        TreeViewItem? selected = null;
        for (int i = 0; i < ancestors.Count; i++)
        {
            selected = items.OfType<TreeViewItem>().FirstOrDefault(item =>
                ReferenceEquals(item.Tag, ancestors[i]));
            if (selected is null) return false;
            if (i < ancestors.Count - 1) selected.IsExpanded = true;
            items = selected.Items;
        }
        _tree.SelectedItem = selected;
        selected?.BringIntoView();
        return true;
    }

    public void CollapseAll()
    {
        foreach (var item in _tree.Items.OfType<TreeViewItem>()) Collapse(item);
        static void Collapse(TreeViewItem item)
        {
            item.IsExpanded = false;
            foreach (var child in item.Items.OfType<TreeViewItem>()) Collapse(child);
        }
    }

    private static TreeViewItem Create(SchemaNode node)
    {
        var label = new TextBlock { Text = node.Label, TextTrimming = TextTrimming.CharacterEllipsis };
        if (node.IsRecursive) label.Foreground = Brushes.DarkGoldenrod;
        var item = new TreeViewItem { Header = label, Tag = node };
        ToolTip.SetTip(item, node.Label);
        if (!node.CanExpand) return item;
        item.Items.Add(new TreeViewItem { Header = "…" });
        bool loaded = false;
        item.PropertyChanged += (_, e) =>
        {
            if (e.Property != TreeViewItem.IsExpandedProperty || !item.IsExpanded || loaded) return;
            loaded = true;
            item.Items.Clear();
            foreach (var child in node.Children) item.Items.Add(Create(child));
        };
        return item;
    }
}
