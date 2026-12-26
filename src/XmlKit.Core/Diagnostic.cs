namespace XmlKit.Core;

public enum DiagnosticSeverity { Info, Warning, Error }

public sealed record Diagnostic(DiagnosticSeverity Severity, string Message,
    string? Source = null, int Line = 0, int Column = 0)
{
    public override string ToString() =>
        $"{Severity}: {Message}" + (string.IsNullOrEmpty(Source) ? "" : $" [{Source}:{Line}:{Column}]");
}
