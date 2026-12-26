using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using XmlKit.Schema;

namespace XmlKit.Controls;

/// <summary>Reusable schema browser. Materializes UI children only when a branch is opened.</summary>
public sealed partial class SchemaTreeView : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<SchemaNode>> RootsProperty =
        AvaloniaProperty.Register<SchemaTreeView, IReadOnlyList<SchemaNode>>(nameof(Roots), Array.Empty<SchemaNode>());
    public static readonly StyledProperty<SchemaNode?> SelectedNodeProperty =
        AvaloniaProperty.Register<SchemaTreeView, SchemaNode?>(nameof(SelectedNode), defaultBindingMode: BindingMode.TwoWay);

    public IReadOnlyList<SchemaNode> Roots { get => GetValue(RootsProperty); set => SetValue(RootsProperty, value); }
    public SchemaNode? SelectedNode { get => GetValue(SelectedNodeProperty); set => SetValue(SelectedNodeProperty, value); }
    public event EventHandler? SelectedNodeChanged;
    private bool _ready, _syncing;

    public SchemaTreeView()
    {
        InitializeComponent();
        _ready = true;
        Tree.SelectionChanged += (_, _) =>
        {
            if (_syncing) return;
            SetCurrentValue(SelectedNodeProperty, (Tree.SelectedItem as TreeViewItem)?.Tag as SchemaNode);
            SelectedNodeChanged?.Invoke(this, EventArgs.Empty);
        };
        Rebuild();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (!_ready || _syncing) return;
        if (change.Property == RootsProperty) Rebuild();
        else if (change.Property == SelectedNodeProperty) SyncSelection();
    }
    public void SetRoots(IEnumerable<SchemaNode> nodes) => SetCurrentValue(RootsProperty, nodes.ToArray());

    private void Rebuild()
    {
        _syncing = true;
        try
        {
            Tree.Items.Clear();
            foreach (var node in Roots) Tree.Items.Add(Create(node));
            Tree.SelectedItem = FindRealized(Tree.Items, SelectedNode);
        }
        finally { _syncing = false; }
    }
    private void SyncSelection()
    {
        var selected = FindRealized(Tree.Items, SelectedNode);
        _syncing = true;
        try { Tree.SelectedItem = selected; }
        finally { _syncing = false; }
    }
    private static TreeViewItem? FindRealized(IEnumerable<object?> items, SchemaNode? node)
    {
        if (node is null) return null;
        foreach (var item in items.OfType<TreeViewItem>())
        {
            if (ReferenceEquals(item.Tag, node)) return item;
            if (FindRealized(item.Items, node) is { } child) return child;
        }
        return null;
    }

    public bool SelectPath(IReadOnlyList<SchemaNode> ancestors)
    {
        if (ancestors.Count == 0) return false;
        IEnumerable<object?> items = Tree.Items;
        TreeViewItem? selected = null;
        for (int i = 0; i < ancestors.Count; i++)
        {
            selected = items.OfType<TreeViewItem>().FirstOrDefault(item =>
                ReferenceEquals(item.Tag, ancestors[i]));
            if (selected is null) return false;
            if (i < ancestors.Count - 1) selected.IsExpanded = true;
            items = selected.Items;
        }
        Tree.SelectedItem = selected;
        selected?.BringIntoView();
        return true;
    }

    public void CollapseAll()
    {
        foreach (var item in Tree.Items.OfType<TreeViewItem>()) Collapse(item);
        static void Collapse(TreeViewItem item)
        {
            item.IsExpanded = false;
            foreach (var child in item.Items.OfType<TreeViewItem>()) Collapse(child);
        }
    }

    private static TreeViewItem Create(SchemaNode node)
    {
        var item = new TreeViewItem { Header = node, Tag = node };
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
