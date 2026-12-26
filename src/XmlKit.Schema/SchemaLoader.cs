using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Schema;
using XmlKit.Core;

namespace XmlKit.Schema;

public sealed record SchemaLoadOptions(
    string? AllowedDirectory = null,
    long MaxFileBytes = 32 * 1024 * 1024,
    long MaxTotalBytes = 128 * 1024 * 1024,
    int MaxFiles = 512);

public sealed class SchemaLoader
{
    public Task<SchemaDocument> LoadAsync(string entryPath, SchemaLoadOptions? options = null,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => Load(entryPath, options, cancellationToken), cancellationToken);

    public SchemaDocument Load(string entryPath, SchemaLoadOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        entryPath = Path.GetFullPath(entryPath);
        options ??= new();
        var diagnostics = new List<Diagnostic>();
        var sources = new List<SchemaSource>();
        var set = new XmlSchemaSet();
        var resolver = new LocalSchemaResolver(
            options.AllowedDirectory ?? Path.GetDirectoryName(entryPath)!, options, cancellationToken, diagnostics);
        set.XmlResolver = resolver;
        void Record(ValidationEventArgs e)
        {
            var ex = e.Exception;
            diagnostics.Add(new(e.Severity == XmlSeverityType.Error
                ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning,
                e.Message, ex?.SourceUri, ex?.LineNumber ?? 0, ex?.LinePosition ?? 0));
        }

        set.ValidationEventHandler += (_, e) => Record(e);
        try
        {
            using var input = resolver.Open(entryPath);
            using var reader = XmlReader.Create(input, SafeSettings(), new Uri(entryPath).AbsoluteUri);
            set.Add(null, reader);
            cancellationToken.ThrowIfCancellationRequested();
            set.Compile();
        }
        catch (Exception ex) when (ex is XmlException or XmlSchemaException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            diagnostics.Add(FromException(ex, entryPath));
        }
        finally
        {
            set.XmlResolver = null;
        }

        // A separate read preserves the original, uncompiled SOM even when compilation fails.
        foreach (var (path, bytes) in resolver.Files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            XmlSchema? raw = null;
            try
            {
                using var input = new MemoryStream(bytes, writable: false);
                using var reader = XmlReader.Create(input, SafeSettings(), new Uri(path).AbsoluteUri);
                raw = XmlSchema.Read(reader, (_, e) => Record(e));
            }
            catch (Exception ex) when (ex is XmlException or XmlSchemaException)
            {
                diagnostics.Add(FromException(ex, path));
            }
            sources.Add(new(path, DecodeSource(bytes), raw));
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new(entryPath, set, sources.AsReadOnly(), diagnostics.Distinct().ToArray());
    }

    internal static XmlReaderSettings SafeSettings() => new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = 64 * 1024 * 1024,
        MaxCharactersFromEntities = 1024
    };

    internal static Diagnostic FromException(Exception ex, string path) => ex switch
    {
        XmlSchemaException s => new(DiagnosticSeverity.Error, s.Message, s.SourceUri ?? path, s.LineNumber, s.LinePosition),
        XmlException x => new(DiagnosticSeverity.Error, x.Message, x.SourceUri ?? path, x.LineNumber, x.LinePosition),
        _ => new(DiagnosticSeverity.Error, ex.Message, path)
    };

    private static string DecodeSource(byte[] bytes)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding encoding = Encoding.UTF8;
        if (bytes.AsSpan().StartsWith(new byte[] { 0, 0, 0, 60 })) encoding = new UTF32Encoding(true, false);
        else if (bytes.AsSpan().StartsWith(new byte[] { 60, 0, 0, 0 })) encoding = new UTF32Encoding(false, false);
        else if (bytes.AsSpan().StartsWith(new byte[] { 0, 60 })) encoding = Encoding.BigEndianUnicode;
        else if (bytes.AsSpan().StartsWith(new byte[] { 60, 0 })) encoding = Encoding.Unicode;
        else
        {
            var prefix = Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 512));
            var match = Regex.Match(prefix, "^<\\?xml\\s+[^?]*encoding\\s*=\\s*['\"]([^'\"]+)['\"]", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                try { encoding = Encoding.GetEncoding(match.Groups[1].Value); }
                catch (ArgumentException) { }
            }
        }
        using var stream = new MemoryStream(bytes, writable: false);
        using var reader = new StreamReader(stream, encoding, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}

internal sealed class LocalSchemaResolver : XmlResolver
{
    private readonly string _root;
    private readonly SchemaLoadOptions _options;
    private readonly CancellationToken _ct;
    private readonly Dictionary<string, byte[]> _files =
        new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    private readonly HashSet<string> _validated;
    private readonly List<Diagnostic> _diagnostics;
    private long _total;
    public IReadOnlyDictionary<string, byte[]> Files => _files;

    public LocalSchemaResolver(string allowedDirectory, SchemaLoadOptions options, CancellationToken ct, List<Diagnostic> diagnostics)
    {
        _root = Path.GetFullPath(allowedDirectory);
        _options = options;
        _ct = ct;
        _diagnostics = diagnostics;
        _validated = new(_files.Comparer);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxFiles);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxFileBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxTotalBytes);
    }

    public override ICredentials? Credentials { set { } }

    public override object GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
    {
        try
        {
            if (!absoluteUri.IsFile || absoluteUri.IsUnc || !string.IsNullOrEmpty(absoluteUri.Host))
                throw new XmlException($"External resource is not a local file: {absoluteUri}");
            if (ofObjectToReturn is not null && ofObjectToReturn != typeof(Stream) && ofObjectToReturn != typeof(object))
                throw new XmlException("Only stream resources are supported.");
            return Open(absoluteUri.LocalPath);
        }
        catch (Exception ex) when (ex is XmlException or IOException or UnauthorizedAccessException)
        {
            _diagnostics.Add(SchemaLoader.FromException(ex, absoluteUri.ToString()));
            throw;
        }
    }

    internal Stream Open(string path)
    {
        _ct.ThrowIfCancellationRequested();
        path = Path.GetFullPath(path);
        if (path.StartsWith(@"\\") || new Uri(path).IsUnc)
            throw new XmlException("UNC paths are not allowed.");
        var rel = Path.GetRelativePath(_root, path);
        if (Path.IsPathRooted(rel) || rel == ".." ||
            rel.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new XmlException($"Schema is outside the allowed directory: {path}");

        // Reject links/reparse points in the complete path, including the allowed directory.
        for (string? p = path; p is not null; p = Path.GetDirectoryName(p))
            if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                throw new XmlException($"Symbolic links and reparse points are not allowed: {p}");

        if (_files.TryGetValue(path, out var saved))
        {
            if (!_validated.Contains(path)) throw new XmlException($"Schema did not pass the safe XML read: {path}");
            return new MemoryStream(saved, writable: false);
        }
        if (_files.Count >= _options.MaxFiles) throw new XmlException("Schema file count limit exceeded.");
        using var file = File.OpenRead(path);
        if (file.Length > _options.MaxFileBytes || file.Length > _options.MaxTotalBytes - _total)
            throw new XmlException($"Schema size limit exceeded: {path}");
        using var memory = new MemoryStream();
        var buffer = new byte[81920];
        int n;
        while ((n = file.Read(buffer, 0, buffer.Length)) != 0)
        {
            _ct.ThrowIfCancellationRequested();
            if (memory.Length + n > _options.MaxFileBytes || memory.Length + n > _options.MaxTotalBytes - _total)
                throw new XmlException("Schema size limit exceeded.");
            memory.Write(buffer, 0, n);
        }
        var bytes = memory.ToArray();
        _files.Add(path, bytes);
        _total += bytes.Length;

        // Validate every dependency with the same DTD policy, before handing it to XmlSchemaSet.
        using (var safe = XmlReader.Create(new MemoryStream(bytes, writable: false), SchemaLoader.SafeSettings(), new Uri(path).AbsoluteUri))
            while (safe.Read()) _ct.ThrowIfCancellationRequested();

        _validated.Add(path);
        return new MemoryStream(bytes, writable: false);
    }
}
