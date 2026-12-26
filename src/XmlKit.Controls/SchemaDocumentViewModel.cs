using XmlKit.Core;
using XmlKit.Schema;
using XmlKit.Controls.Presentation;

namespace XmlKit.Controls;

/// <summary>Document-scoped presentation state independent of Avalonia controls.</summary>
public sealed class SchemaDocumentViewModel : ObservableObject
{
    private SchemaView _view;
    private IReadOnlyList<SchemaNode> _roots;
    private SchemaNode? _selectedNode, _diagramRoot;
    private int _sourceIndex, _sourceLine, _lowerTabIndex;
    private string _pathText = "", _pathMessage = "";
    public SchemaDocument Document { get; }
    public string Title => System.IO.Path.GetFileName(Document.EntryPath);
    public string EntryPath => Document.EntryPath;
    public string[] Modes { get; } = ["Raw schema", "Compiled schema", "Expanded tree"];
    public string[] SourceNames { get; }
    public SchemaView View => _view;
    public IReadOnlyList<SchemaNode> Roots => _roots;
    public int ModeIndex
    {
        get => (int)_view;
        set { if (value >= 0 && value < Modes.Length) ChangeView((SchemaView)value); }
    }
    public SchemaNode? SelectedNode { get => _selectedNode; set => Select(value); }
    public int SourceIndex
    {
        get => _sourceIndex;
        set { if (value >= 0 && value < Document.Sources.Count && value != _sourceIndex) SelectSource(value, 0); }
    }
    public SchemaSource? SelectedSource => _sourceIndex >= 0 ? Document.Sources[_sourceIndex] : null;
    public string SourceText => SelectedSource?.Text ?? "";
    public int SourceLine => _sourceLine;
    public string SourceLabel => SelectedSource is { } source
        ? source.Path + (_sourceLine > 0 ? $"  ·  line {_sourceLine}" : "") : "No source available";
    public string Annotation => SchemaInspector.Annotation(SelectedNode);
    public IReadOnlyList<Diagnostic> ValidationDiagnostics { get; private set; } = [];
    public IReadOnlyList<Diagnostic> DiagnosticEntries
    {
        get
        {
            var entries = Document.Diagnostics.Concat(ValidationDiagnostics).ToArray();
            return entries.Length > 0 ? entries
                : [new Diagnostic(DiagnosticSeverity.Info, "Schema compilation completed without diagnostics.")];
        }
    }
    public bool IsCompiled => Document.IsCompiled;
    public string Summary => IsCompiled
        ? $"Compiled  •  {Document.Sources.Count} file(s)  •  {Document.Schemas.GlobalElements.Count} global elements  •  {Document.Schemas.GlobalTypes.Count} global types"
        : "Compilation failed — raw schema and diagnostics remain available.";
    public int LowerTabIndex
    {
        get => _lowerTabIndex;
        set { if (value >= 0 && Set(ref _lowerTabIndex, value) && value == 3) DiagramRoot = SelectedNode; }
    }
    public SchemaNode? DiagramRoot { get => _diagramRoot; private set => Set(ref _diagramRoot, value); }
    public string PathText { get => _pathText; set { if (Set(ref _pathText, value)) NavigatePathCommand.Refresh(); } }
    public string PathMessage { get => _pathMessage; private set => Set(ref _pathMessage, value); }
    public AsyncUiCommand NavigatePathCommand { get; }
    public event EventHandler<IReadOnlyList<SchemaNode>>? PathFound;

    public SchemaDocumentViewModel(SchemaDocument document)
    {
        Document = document;
        _view = document.IsCompiled ? SchemaView.Expanded : SchemaView.Raw;
        _roots = SchemaTree.Create(document, _view);
        SourceNames = document.Sources.Select(s => System.IO.Path.GetFileName(s.Path)).ToArray();
        _sourceIndex = document.Sources.Count == 0 ? -1 : 0;
        NavigatePathCommand = new(NavigatePathAsync, () => !string.IsNullOrWhiteSpace(PathText));
    }

    public IReadOnlyList<SchemaNode> ChangeView(SchemaView view)
    {
        if (_view == view) return Roots;
        _view = view;
        Select(null);
        _roots = SchemaTree.Create(Document, view);
        Notify(nameof(View)); Notify(nameof(ModeIndex)); Notify(nameof(Roots));
        PathMessage = "";
        return Roots;
    }

    public void Select(SchemaNode? node) => Select(node, true);
    public void SelectFromDiagram(SchemaNode node) => Select(node, false);

    private void Select(SchemaNode? node, bool updateDiagram)
    {
        if (ReferenceEquals(_selectedNode, node)) return;
        _selectedNode = node;
        Notify(nameof(SelectedNode)); Notify(nameof(Annotation));
        PathText = node?.Path ?? "";
        var index = FindSource(node?.SourcePath ?? node?.Value?.SourceUri);
        SelectSource(index >= 0 ? index : _sourceIndex, index >= 0 ? node?.Value?.LineNumber ?? 0 : 0);
        if (updateDiagram && LowerTabIndex == 3) DiagramRoot = node;
    }

    private int FindSource(string? location)
    {
        if (string.IsNullOrEmpty(location)) return -1;
        if (Uri.TryCreate(location, UriKind.Absolute, out var uri) && uri.IsFile) location = uri.LocalPath;
        for (int i = 0; i < Document.Sources.Count; i++)
            if (string.Equals(Document.Sources[i].Path, location,
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) return i;
        return -1;
    }

    public void SelectSource(SchemaSource source) => SelectSource(Document.Sources.ToList().IndexOf(source), 0);
    private void SelectSource(int index, int line)
    {
        if (index < 0 || index >= Document.Sources.Count) return;
        bool sourceChanged = _sourceIndex != index;
        _sourceIndex = index; _sourceLine = line;
        if (sourceChanged)
        {
            Notify(nameof(SourceIndex)); Notify(nameof(SelectedSource)); Notify(nameof(SourceText));
        }
        Notify(nameof(SourceLabel)); Notify(nameof(SourceLine));
    }

    public void SetValidation(IReadOnlyList<Diagnostic> diagnostics)
    {
        ValidationDiagnostics = diagnostics;
        Notify(nameof(ValidationDiagnostics)); Notify(nameof(DiagnosticEntries));
        LowerTabIndex = 0;
    }

    public void NavigateDiagnostic(Diagnostic diagnostic)
    {
        int index = FindSource(diagnostic.Source);
        if (index < 0) return;
        SelectSource(index, diagnostic.Line);
        LowerTabIndex = 1;
    }

    private async Task NavigatePathAsync()
    {
        var path = PathText;
        if (!IsCompiled) { PathMessage = "Compile a valid schema first."; return; }
        if (View != SchemaView.Expanded) { ChangeView(SchemaView.Expanded); PathText = path; }
        var roots = Roots;
        try
        {
            var result = await Task.Run(() => SchemaPathSearch.Find(roots, path));
            if (!ReferenceEquals(roots, Roots)) return;
            if (result.LimitReached) PathMessage = "Path search limit reached.";
            else if (result.Matches.Count == 0) PathMessage = "Path not found (local names; no XPath predicates).";
            else if (result.Matches.Count > 1) PathMessage = "Ambiguous local-name path. Inspect namespaces in the tree.";
            else
            {
                Select(result.Matches[0][^1]);
                PathFound?.Invoke(this, result.Matches[0]);
                PathMessage = "Path found.";
            }
        }
        catch (Exception ex) { PathMessage = ex.Message; }
    }
}
