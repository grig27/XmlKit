using System.Xml.Schema;
using XmlKit.Core;

namespace XmlKit.Schema;

public sealed record SchemaSource(string Path, string Text, XmlSchema? RawSchema);

/// <summary>One load snapshot. Do not mutate the exposed SOM objects after compilation.</summary>
public sealed record SchemaDocument(string EntryPath, XmlSchemaSet Schemas,
    IReadOnlyList<SchemaSource> Sources, IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsCompiled => Schemas.IsCompiled &&
        !Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
}
