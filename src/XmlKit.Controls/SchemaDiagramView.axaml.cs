using Avalonia.Collections;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Controls.Shapes;
using XmlKit.Schema;

namespace XmlKit.Controls;

/// <summary>A bounded, interactive diagram of the selected subtree. Not a complete graph layout engine.</summary>
public sealed partial class SchemaDiagramView : UserControl
{
    public static readonly StyledProperty<SchemaNode?> RootProperty =
        AvaloniaProperty.Register<SchemaDiagramView, SchemaNode?>(nameof(Root));
    public SchemaNode? Root { get => GetValue(RootProperty); set => SetValue(RootProperty, value); }
    private bool _ready;
    private int _depth = 2;
    private const int MaxNodes = 80;
    private const double W = 220, H = 34, XStep = 260, YStep = 46;
    public event EventHandler<SchemaNode>? NodeSelected;

    public SchemaDiagramView()
    {
        InitializeComponent();
        _ready = true;
        Render();
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (_ready && change.Property == RootProperty) Render();
    }
    private void DecreaseDepth(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    { _depth = Math.Max(0, _depth - 1); Render(); }
    private void IncreaseDepth(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    { _depth = Math.Min(8, _depth + 1); Render(); }
    public void SetRoot(SchemaNode? node) => SetCurrentValue(RootProperty, node);
    private void Render()
    {
        DiagramCanvas.Children.Clear();
        Hint.Text = Root is null ? "Select a schema node." : $"Depth {_depth} · max {MaxNodes} blocks";
        if (Root is null) { DiagramCanvas.Width = DiagramCanvas.Height = 0; return; }
        int row = 0, deepest = 0;
        bool capped = false;
        void Draw(SchemaNode node, int depth, Point? parent)
        {
            if (row >= MaxNodes) { capped = true; return; }
            var x = 12 + depth * XStep;
            var y = 12 + row++ * YStep;
            deepest = Math.Max(deepest, depth);
            if (parent is Point p)
            {
                var line = new Polyline
                {
                    Points = new AvaloniaList<Point> { p, new(p.X + 20, p.Y), new(p.X + 20, y + H / 2), new(x, y + H / 2) },
                    Stroke = Brushes.SlateGray, StrokeThickness = 1.2
                };
                DiagramCanvas.Children.Add(line);
            }

            var color = node.Value switch
            {
                System.Xml.Schema.XmlSchemaElement => Color.Parse("#D9F0E7"),
                System.Xml.Schema.XmlSchemaGroupBase => Color.Parse("#E2E9F8"),
                System.Xml.Schema.XmlSchemaAttribute => Color.Parse("#FFF0CF"),
                _ => Color.Parse("#EFF0F3")
            };
            var box = new Button
            {
                Width = W, Height = H, Background = new SolidColorBrush(color), Foreground = Brushes.Black,
                Padding = new Thickness(8, 2),
                Content = new TextBlock { Text = node.Label, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 12 }
            };
            ToolTip.SetTip(box, node.Label);
            box.Click += (_, _) => NodeSelected?.Invoke(this, node);
            Canvas.SetLeft(box, x); Canvas.SetTop(box, y);
            DiagramCanvas.Children.Add(box);
            if (depth >= _depth || !node.CanExpand) return;
            foreach (var child in node.Children)
            {
                if (row >= MaxNodes) { capped = true; break; }
                Draw(child, depth + 1, new Point(x + W, y + H / 2));
            }
        }
        Draw(Root!, 0, null);
        DiagramCanvas.Width = 24 + deepest * XStep + W;
        DiagramCanvas.Height = 24 + row * YStep;
        if (capped) Hint.Text += " · truncated";
    }
}
