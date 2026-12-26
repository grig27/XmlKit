using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using XmlKit.Core;
using AvaloniaEdit;
using AvaloniaEdit.Highlighting;
using XmlKit.Schema;

namespace XmlKit.Controls;

/// <summary>Composable workbench view: source files, three tree modes, inspector and diagnostics.</summary>
public sealed class SchemaDocumentView : UserControl
{
    private readonly SchemaTreeView _tree = new();
    private readonly SchemaPropertyInspector _inspector = new();
    private readonly ListBox _sources = new();
    private readonly ListBox _diagnostics = new();
    private readonly TextEditor _source = new()
    {
        IsReadOnly = true, ShowLineNumbers = true, WordWrap = false,
        FontFamily = new FontFamily("monospace"), FontSize = 13,
        SyntaxHighlighting = HighlightingManager.Instance.GetDefinition("XML")
    };
    private readonly TextBox _annotation = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _path = new() { Watermark = "/record/metadata/author" };
    private readonly Button _go = new() { Content = "Go to path" };
    private readonly TextBlock _pathMessage = new() { FontSize = 11, Margin = new Thickness(8, 0, 8, 5), Opacity = .7 };
    private readonly TextBlock _sourceLabel = new() { TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 12 };
    private readonly TextBlock _summary = new() { FontSize = 12 };
    private readonly TabControl _lower = new();
    private readonly ComboBox _mode = new() { MinWidth = 140 };
    private readonly SchemaDiagramView _diagram = new();
    public SchemaDocumentViewModel Model { get; }

    public SchemaDocumentView(SchemaDocument document)
    {
        Model = new(document);
        _sources.ItemsSource = document.Sources.Select(s => System.IO.Path.GetFileName(s.Path)).ToArray();
        _sources.SelectedIndex = document.Sources.Count == 0 ? -1 : 0;
        _sources.SelectionChanged += (_, _) =>
        {
            if (_sources.SelectedIndex < 0 || _sources.SelectedIndex >= document.Sources.Count) return;
            Model.SelectSource(document.Sources[_sources.SelectedIndex]);
            ShowSource();
        };
        _mode.ItemsSource = new[] { "Raw schema", "Compiled schema", "Expanded tree" };
        _mode.SelectedIndex = (int)Model.View;
        _mode.SelectionChanged += (_, _) =>
        {
            if (_mode.SelectedIndex >= 0) ChangeMode((SchemaView)_mode.SelectedIndex);
        };
        _tree.SelectedNodeChanged += (_, _) => Select(_tree.SelectedNode);
        _diagram.NodeSelected += (_, n) => Select(n, updateDiagram: false);

        var collapse = new Button { Content = "Collapse all" };
        collapse.Click += (_, _) => _tree.CollapseAll();
        var treeHeadline = new DockPanel { LastChildFill = true, Margin = new Thickness(8) };
        DockPanel.SetDock(collapse, Dock.Right);
        treeHeadline.Children.Add(collapse);
        treeHeadline.Children.Add(_mode);

        var center = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(treeHeadline, Dock.Top); center.Children.Add(treeHeadline);
        var pathBar = new DockPanel { Margin = new Thickness(8, 4), LastChildFill = true };
        DockPanel.SetDock(_go, Dock.Right); _go.Margin = new Thickness(6, 0, 0, 0); pathBar.Children.Add(_go);
        pathBar.Children.Add(_path);
        var pathArea = new StackPanel();
        pathArea.Children.Add(pathBar); pathArea.Children.Add(_pathMessage);
        DockPanel.SetDock(pathArea, Dock.Bottom); center.Children.Add(pathArea);
        _go.Click += async (_, _) => await NavigatePath();
        _path.KeyDown += async (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter) { e.Handled = true; await NavigatePath(); }
        };
        center.Children.Add(_tree);

        var grid = new Grid { ColumnDefinitions = new("220,5,*,5,350"), RowDefinitions = new("*,5,240") };
        Place(grid, Pane("SCHEMA FILES", _sources), 0, 0);
        Place(grid, Splitter(GridResizeDirection.Columns), 1, 0);
        Place(grid, center, 2, 0);
        Place(grid, Splitter(GridResizeDirection.Columns), 3, 0);
        Place(grid, Pane("OBJECT INSPECTOR", _inspector), 4, 0);

        var sourcePanel = new DockPanel();
        DockPanel.SetDock(_sourceLabel, Dock.Top); _sourceLabel.Margin = new Thickness(8, 4);
        sourcePanel.Children.Add(_sourceLabel);
        sourcePanel.Children.Add(_source);
        _lower.Items.Add(new TabItem { Header = "Diagnostics", Content = _diagnostics });
        _lower.Items.Add(new TabItem { Header = "XSD source", Content = sourcePanel });
        _lower.Items.Add(new TabItem { Header = "Documentation", Content = _annotation });
        _lower.Items.Add(new TabItem { Header = "Diagram", Content = _diagram });
        _lower.SelectedIndex = 0;
        _lower.SelectionChanged += (_, _) =>
        {
            if (_lower.SelectedIndex == 3) _diagram.SetRoot(Model.SelectedNode);
        };
        var line = Splitter(GridResizeDirection.Rows); Grid.SetColumnSpan(line, 5); Place(grid, line, 0, 1);
        Grid.SetColumnSpan(_lower, 5); Place(grid, _lower, 0, 2);
        var shell = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_summary, Dock.Bottom); _summary.Margin = new Thickness(8, 4);
        shell.Children.Add(_summary); shell.Children.Add(grid);
        Content = shell;

        ChangeMode(Model.View);
        ShowSource();
        RefreshDiagnostics();
        _summary.Text = document.IsCompiled
            ? $"Compiled  •  {document.Sources.Count} file(s)  •  {document.Schemas.GlobalElements.Count} global elements  •  {document.Schemas.GlobalTypes.Count} global types"
            : "Compilation failed — raw schema and diagnostics remain available.";
        _summary.Foreground = document.IsCompiled ? Brushes.SeaGreen : Brushes.IndianRed;
        _diagnostics.DoubleTapped += (_, _) =>
        {
            if (_diagnostics.SelectedItem is Diagnostic d) NavigateDiagnostic(d);
        };
    }

    public void ShowValidation(IReadOnlyList<Diagnostic> diagnostics)
    {
        Model.SetValidation(diagnostics);
        RefreshDiagnostics();
        _lower.SelectedIndex = 0;
    }

    private void RefreshDiagnostics()
    {
        var entries = Model.Document.Diagnostics.Concat(Model.ValidationDiagnostics).ToArray();
        _diagnostics.ItemsSource = entries.Length > 0 ? entries
            : new[] { new Diagnostic(DiagnosticSeverity.Info, "Schema compilation completed without diagnostics.") };
    }

    private void ChangeMode(SchemaView mode)
    {
        _tree.SetRoots(Model.ChangeView(mode));
        Select(null);
    }

    private void Select(SchemaNode? node, bool updateDiagram = true)
    {
        Model.Select(node);
        _inspector.Inspect(node);
        _path.Text = node?.Path ?? "";
        _annotation.Text = SchemaInspector.Annotation(node);
        var index = Model.SelectedSource is { } source ? Model.Document.Sources.ToList().IndexOf(source) : -1;
        if (index >= 0) _sources.SelectedIndex = index;
        ShowSource(node?.Value?.LineNumber ?? 0);
        if (updateDiagram && _lower.SelectedIndex == 3) _diagram.SetRoot(node);
    }

    private async Task NavigatePath()
    {
        if (!_go.IsEnabled || string.IsNullOrWhiteSpace(_path.Text)) return;
        var path = _path.Text;
        if (!Model.Document.IsCompiled) { _pathMessage.Text = "Compile a valid schema first."; return; }
        if (Model.View != SchemaView.Expanded) _mode.SelectedIndex = (int)SchemaView.Expanded;
        var roots = _tree.Roots;
        _go.IsEnabled = false;
        try
        {
            var result = await Task.Run(() => SchemaPathSearch.Find(roots, path));
            if (!ReferenceEquals(roots, _tree.Roots)) return;
            if (result.LimitReached) _pathMessage.Text = "Path search limit reached.";
            else if (result.Matches.Count == 0) _pathMessage.Text = "Path not found (local names; no XPath predicates).";
            else if (result.Matches.Count > 1) _pathMessage.Text = "Ambiguous local-name path. Inspect namespaces in the tree.";
            else if (_tree.SelectPath(result.Matches[0])) _pathMessage.Text = "Path found.";
        }
        catch (Exception ex) { _pathMessage.Text = ex.Message; }
        finally { _go.IsEnabled = true; }
    }

    private void NavigateDiagnostic(Diagnostic diagnostic)
    {
        var location = diagnostic.Source;
        if (string.IsNullOrEmpty(location)) return;
        if (Uri.TryCreate(location, UriKind.Absolute, out var uri) && uri.IsFile) location = uri.LocalPath;
        var index = Model.Document.Sources.ToList().FindIndex(s => string.Equals(s.Path, location,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal));
        if (index < 0) return;
        _sources.SelectedIndex = index;
        ShowSource(diagnostic.Line);
        _lower.SelectedIndex = 1;
    }

    private void ShowSource(int line = 0)
    {
        var selected = Model.SelectedSource;
        _sourceLabel.Text = selected is null ? "No source available" : selected.Path + (line > 0 ? $"  ·  line {line}" : "");
        if (_source.Text != selected?.Text) _source.Text = selected?.Text ?? "";
        if (line <= 0 || selected is null) return;
        int offset = 0;
        for (int n = 1; n < line; n++)
        {
            var end = selected.Text.IndexOf('\n', offset);
            if (end < 0) return;
            offset = end + 1;
        }
        var stop = selected.Text.IndexOf('\n', offset);
        _source.Select(offset, (stop < 0 ? selected.Text.Length : stop) - offset);
        _source.ScrollToLine(line);
    }

    private static Control Pane(string title, Control body)
    {
        var pane = new DockPanel { LastChildFill = true };
        var label = new TextBlock { Text = title, FontSize = 11, FontWeight = FontWeight.SemiBold, Margin = new Thickness(12, 12, 8, 8), Opacity = .65 };
        DockPanel.SetDock(label, Dock.Top); pane.Children.Add(label); pane.Children.Add(body);
        return pane;
    }
    private static GridSplitter Splitter(GridResizeDirection direction) => new()
    {
        ResizeDirection = direction, ResizeBehavior = GridResizeBehavior.PreviousAndNext,
        Background = new SolidColorBrush(Color.FromArgb(55, 100, 116, 139))
    };
    private static void Place(Grid grid, Control control, int column, int row)
    {
        Grid.SetColumn(control, column); Grid.SetRow(control, row); grid.Children.Add(control);
    }
}
