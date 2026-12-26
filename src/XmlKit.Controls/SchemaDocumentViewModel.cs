using XmlKit.Core;
using XmlKit.Schema;

namespace XmlKit.Controls;

/// <summary>Document-scoped presentation state independent of controls.</summary>
public sealed class SchemaDocumentViewModel
{
    public SchemaDocument Document { get; }
    public SchemaView View { get; private set; }
    public SchemaNode? SelectedNode { get; private set; }
    public SchemaSource? SelectedSource { get; private set; }
    public IReadOnlyList<Diagnostic> ValidationDiagnostics { get; private set; } = [];

    public SchemaDocumentViewModel(SchemaDocument document)
    {
        Document = document;
        View = document.IsCompiled ? SchemaView.Expanded : SchemaView.Raw;
        SelectedSource = document.Sources.FirstOrDefault();
    }

    public IReadOnlyList<SchemaNode> ChangeView(SchemaView view)
    {
        View = view;
        SelectedNode = null;
        return SchemaTree.Create(Document, view);
    }

    public void Select(SchemaNode? node)
    {
        SelectedNode = node;
        if (node is null) return;
        var location = node.SourcePath ?? node.Value?.SourceUri;
        if (string.IsNullOrEmpty(location)) return;
        if (Uri.TryCreate(location, UriKind.Absolute, out var uri) && uri.IsFile)
            location = uri.LocalPath;
        var match = Document.Sources.FirstOrDefault(s => string.Equals(s.Path, location,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal));
        if (match is not null) SelectedSource = match;
    }

    public void SelectSource(SchemaSource source) => SelectedSource = source;
    public void SetValidation(IReadOnlyList<Diagnostic> diagnostics) => ValidationDiagnostics = diagnostics;
}
