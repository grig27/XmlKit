using System.Xml;
using System.Xml.Schema;
using XmlKit.Core;

namespace XmlKit.Schema;

public static class SchemaValidator
{
    public static Task<IReadOnlyList<Diagnostic>> ValidateAsync(SchemaDocument document, string path,
        CancellationToken ct = default) => Task.Run<IReadOnlyList<Diagnostic>>(() =>
    {
        if (!document.IsCompiled)
            return [new(DiagnosticSeverity.Error, "Compile a valid schema before validation.")];

        var result = new List<Diagnostic>();
        var settings = SchemaLoader.SafeSettings();
        settings.MaxCharactersInDocument = 0; // streaming XML can exceed the XSD-size limit
        settings.Schemas = document.Schemas;
        settings.ValidationType = ValidationType.Schema;
        settings.ValidationFlags = XmlSchemaValidationFlags.ReportValidationWarnings |
            XmlSchemaValidationFlags.ProcessIdentityConstraints;
        settings.ValidationEventHandler += (_, e) => result.Add(new(
            e.Severity == XmlSeverityType.Error ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning,
            e.Message, path, e.Exception?.LineNumber ?? 0, e.Exception?.LinePosition ?? 0));
        try
        {
            using var reader = XmlReader.Create(path, settings);
            while (reader.Read()) ct.ThrowIfCancellationRequested();
        }
        catch (Exception ex) when (ex is XmlException or XmlSchemaException or IOException or UnauthorizedAccessException)
        {
            result.Add(SchemaLoader.FromException(ex, path));
        }
        if (result.Count == 0) result.Add(new(DiagnosticSeverity.Info, "XML is valid.", path));
        return result.AsReadOnly();
    }, ct);
}
