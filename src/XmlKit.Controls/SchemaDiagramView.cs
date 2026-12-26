using Avalonia.Collections;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Controls.Shapes;
using XmlKit.Schema;

namespace XmlKit.Controls;

/// <summary>A bounded, interactive diagram of the selected subtree. Not a complete graph layout engine.</summary>
public sealed class SchemaDiagramView : UserControl
{
    private readonly Canvas _canvas = new();
    private readonly TextBlock _hint = new() { Margin = new Thickness(8) };
    private SchemaNode? _root;
    private int _depth = 2;
    private const int MaxNodes = 80;
    private const double W = 220, H = 34, XStep = 260, YStep = 46;
    public event EventHandler<SchemaNode>? NodeSelected;

    public SchemaDiagramView()
    {
        var bar = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8, Margin = new Thickness(6) };
        var less = new Button { Content = "− Depth" };
        var more = new Button { Content = "+ Depth" };
        less.Click += (_, _) => { _depth = Math.Max(0, _depth - 1); Render(); };
        more.Click += (_, _) => { _depth = Math.Min(8, _depth + 1); Render(); };
        bar.Children.Add(less); bar.Children.Add(more); bar.Children.Add(_hint);
        var content = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top); content.Children.Add(bar);
        content.Children.Add(new ScrollViewer { Content = _canvas,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto });
        Content = content;
        Render();
    }

    public void SetRoot(SchemaNode? node) { _root = node; Render(); }
    private void Render()
    {
        _canvas.Children.Clear();
        _hint.Text = _root is null ? "Select a schema node." : $"Depth {_depth} · max {MaxNodes} blocks";
        if (_root is null) return;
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
                _canvas.Children.Add(line);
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
            _canvas.Children.Add(box);
            if (depth >= _depth || !node.CanExpand) return;
            foreach (var child in node.Children)
            {
                if (row >= MaxNodes) { capped = true; break; }
                Draw(child, depth + 1, new Point(x + W, y + H / 2));
            }
        }
        Draw(_root, 0, null);
        _canvas.Width = 24 + deepest * XStep + W;
        _canvas.Height = 24 + row * YStep;
        if (capped) _hint.Text += " · truncated";
    }
}
