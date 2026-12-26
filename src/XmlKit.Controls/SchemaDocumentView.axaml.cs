using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using AvaloniaEdit.Highlighting;
using XmlKit.Core;
using XmlKit.Schema;

namespace XmlKit.Controls;

/// <summary>View-only adapters for lazy-tree navigation and AvaloniaEdit selection/scrolling.</summary>
public sealed partial class SchemaDocumentView : UserControl
{
    private SchemaDocumentViewModel? _subscribed;
    private bool _attached;
    public SchemaDocumentViewModel Model => (SchemaDocumentViewModel)DataContext!;

    public SchemaDocumentView()
    {
        InitializeComponent();
        SourceEditor.SyntaxHighlighting = HighlightingManager.Instance.GetDefinition("XML");
        DataContextChanged += (_, _) => { if (_attached) ConnectModel(); };
        AttachedToVisualTree += (_, _) => { _attached = true; ConnectModel(); };
        DetachedFromVisualTree += (_, _) => { _attached = false; DisconnectModel(); };
        SourceEditor.AttachedToVisualTree += (_, _) => UpdateSource();
    }
    public SchemaDocumentView(SchemaDocument document) : this() => DataContext = new SchemaDocumentViewModel(document);

    private void ConnectModel()
    {
        DisconnectModel();
        if (DataContext is not SchemaDocumentViewModel model) return;
        _subscribed = model;
        model.PropertyChanged += ModelChanged;
        model.PathFound += PathFound;
        UpdateSource();
    }

    private void DisconnectModel()
    {
        if (_subscribed is not { } model) return;
        model.PropertyChanged -= ModelChanged;
        model.PathFound -= PathFound;
        _subscribed = null;
    }
    private void ModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SchemaDocumentViewModel.SourceText) or nameof(SchemaDocumentViewModel.SourceLine))
            UpdateSource();
    }

    private void UpdateSource()
    {
        if (_subscribed is not { } model) return;
        if (SourceEditor.Text != model.SourceText) SourceEditor.Text = model.SourceText;
        int line = model.SourceLine;
        if (line <= 0 || line > SourceEditor.Document.LineCount)
        {
            SourceEditor.Select(0, 0);
            return;
        }
        var entry = SourceEditor.Document.GetLineByNumber(line);
        SourceEditor.Select(entry.Offset, entry.Length);
        Dispatcher.UIThread.Post(() =>
        {
            if (ReferenceEquals(_subscribed, model) && model.SourceLine == line)
                SourceEditor.ScrollToLine(line);
        }, DispatcherPriority.Loaded);
    }

    private void PathFound(object? sender, IReadOnlyList<SchemaNode> nodes) => SchemaTree.SelectPath(nodes);
    private void CollapseAll(object? sender, RoutedEventArgs e) => SchemaTree.CollapseAll();
    private void DiagnosticDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is ListBox { SelectedItem: Diagnostic diagnostic }) Model.NavigateDiagnostic(diagnostic);
    }
    private void DiagramSelected(object? sender, SchemaNode node) => Model.SelectFromDiagram(node);
    public void ShowValidation(IReadOnlyList<Diagnostic> diagnostics) => Model.SetValidation(diagnostics);
}
