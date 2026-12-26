using Avalonia;
using Avalonia.Controls;
using XmlKit.Controls.Presentation;
using XmlKit.Schema;

namespace XmlKit.Controls;

public sealed record InspectorGroup(string Title, IReadOnlyList<InspectorProperty> Properties);

public sealed class InspectorViewModel : ObservableObject
{
    private IReadOnlyList<InspectorGroup> _groups = [];
    public IReadOnlyList<InspectorGroup> Groups => _groups;
    public bool IsEmpty => Groups.Count == 0;
    public void Inspect(SchemaNode? node)
    {
        _groups = node is null ? [] : SchemaInspector.Describe(node).GroupBy(p => p.Category)
            .Select(g => new InspectorGroup(g.Key, g.ToArray())).ToArray();
        Notify(nameof(Groups)); Notify(nameof(IsEmpty));
    }
}

/// <summary>Read-only property grid for standard SOM objects, with copyable values.</summary>
public sealed partial class SchemaPropertyInspector : UserControl
{
    public static readonly StyledProperty<SchemaNode?> NodeProperty =
        AvaloniaProperty.Register<SchemaPropertyInspector, SchemaNode?>(nameof(Node));
    public SchemaNode? Node { get => GetValue(NodeProperty); set => SetValue(NodeProperty, value); }
    public InspectorViewModel Model { get; } = new();

    public SchemaPropertyInspector()
    {
        InitializeComponent();
        InspectorContent.DataContext = Model;
        Model.Inspect(Node);
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == NodeProperty) Model.Inspect(Node);
    }
    public void Inspect(SchemaNode? node) => SetCurrentValue(NodeProperty, node);
}
