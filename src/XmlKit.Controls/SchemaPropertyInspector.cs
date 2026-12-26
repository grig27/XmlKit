using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using XmlKit.Schema;

namespace XmlKit.Controls;

/// <summary>Read-only property grid for standard SOM objects, with copyable values.</summary>
public sealed class SchemaPropertyInspector : UserControl
{
    private readonly StackPanel _rows = new() { Spacing = 2, Margin = new Thickness(8) };

    public SchemaPropertyInspector() => Content = new ScrollViewer
    {
        Content = _rows, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
    };

    public void Inspect(SchemaNode? node)
    {
        _rows.Children.Clear();
        if (node is null)
        {
            _rows.Children.Add(new TextBlock { Text = "Select an object to inspect its properties.", TextWrapping = TextWrapping.Wrap, Opacity = .7 });
            return;
        }

        foreach (var group in SchemaInspector.Describe(node).GroupBy(p => p.Category))
        {
            var heading = new Border
            {
                Padding = new Thickness(8, 5), Margin = new Thickness(0, 7, 0, 3),
                Background = new SolidColorBrush(Color.FromArgb(25, 100, 116, 139)),
                CornerRadius = new CornerRadius(3),
                Child = new TextBlock { Text = group.Key, FontWeight = FontWeight.SemiBold }
            };
            _rows.Children.Add(heading);
            foreach (var property in group)
            {
                var row = new Grid();
                row.ColumnDefinitions = new("1.1*,1.5*");
                var name = new TextBlock { Text = property.Name, FontSize = 12, Margin = new Thickness(5, 6), TextWrapping = TextWrapping.Wrap };
                var value = new SelectableTextBlock { Text = property.Value, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(5, 6), VerticalAlignment = VerticalAlignment.Center };
                ToolTip.SetTip(value, property.Value);
                Grid.SetColumn(value, 1);
                row.Children.Add(name); row.Children.Add(value);
                _rows.Children.Add(row);
                _rows.Children.Add(new Separator { Opacity = .25, Margin = new Thickness(0) });
            }
        }
    }
}
