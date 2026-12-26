using System.Xml;
using System.Xml.Schema;
using XmlKit.Core;
using XmlKit.Schema;
using Xunit;

namespace XmlKit.Schema.Tests;

public sealed class SchemaTests
{
    private static string Sample(string file) => Path.Combine(AppContext.BaseDirectory, "samples", file);
    private static SchemaDocument Demo() => new SchemaLoader().Load(Sample("demo.xsd"));
    private static IEnumerable<SchemaNode> Walk(IEnumerable<SchemaNode> nodes, int remaining = 20)
    {
        foreach (var node in nodes)
        {
            yield return node;
            if (remaining > 0) foreach (var child in Walk(node.Children, remaining - 1)) yield return child;
        }
    }

    [Fact]
    public void CompilesIncludeAndImport()
    {
        var document = Demo();
        Assert.True(document.IsCompiled, string.Join("\n", document.Diagnostics));
        Assert.Equal(3, document.Sources.Count);
        Assert.NotNull(document.Schemas.GlobalElements[new XmlQualifiedName("reference", "urn:xmlkit:external")]);
        Assert.NotNull(document.Schemas.GlobalTypes[new XmlQualifiedName("StatusType", "urn:xmlkit:demo")]);
    }

    [Fact]
    public void RawAndCompiledModelsAreDistinct()
    {
        var document = Demo();
        var raw = document.Sources.Single(s => s.Path == document.EntryPath).RawSchema!;
        var rawElement = raw.Items.OfType<XmlSchemaElement>().Single();
        var compiled = (XmlSchemaElement)document.Schemas.GlobalElements[new XmlQualifiedName("record", "urn:xmlkit:demo")]!;
        Assert.NotSame(rawElement, compiled);
        Assert.Null(rawElement.ElementSchemaType);
        Assert.NotNull(compiled.ElementSchemaType);
        Assert.Equal(2, raw.Includes.Count);
    }

    [Fact]
    public void CompiledTypeIncludesInheritedAttributes()
    {
        var d = Demo();
        var t = (XmlSchemaComplexType)d.Schemas.GlobalTypes[new XmlQualifiedName("RecordType", "urn:xmlkit:demo")]!;
        Assert.Equal(2, t.AttributeUses.Count);
        Assert.NotNull(t.AttributeUses[new XmlQualifiedName("id")]);
    }

    [Fact]
    public void ExpandedTreePreservesChoiceAllAndPaths()
    {
        var nodes = Walk(SchemaTree.Create(Demo(), SchemaView.Expanded)).ToArray();
        Assert.Contains(nodes, n => n.Value is XmlSchemaChoice);
        Assert.Contains(nodes, n => n.Value is XmlSchemaAll);
        Assert.Contains(nodes, n => n.Path == "/record/@id");
        Assert.Contains(nodes, n => n.Path == "/record/code");
        Assert.Contains(nodes, n => n.Path == "/record/x");
        Assert.Contains(nodes, n => n.Value is XmlSchemaElement e && e.QualifiedName.Namespace == "urn:xmlkit:external");
    }

    [Fact]
    public void FindsUniqueOccurrenceByPath()
    {
        var roots = SchemaTree.Create(Demo(), SchemaView.Expanded);
        var result = SchemaPathSearch.Find(roots, "/record/metadata/author");
        Assert.False(result.LimitReached);
        var match = Assert.Single(result.Matches);
        Assert.Equal("/record/metadata/author", match.Last().Path);
        Assert.IsType<XmlSchemaElement>(match.Last().Value);
        Assert.Empty(SchemaPathSearch.Find(roots, "/record/does-not-exist").Matches);
        Assert.Single(SchemaPathSearch.Find(roots, "/record/@id").Matches);
    }

    [Fact]
    public void LocalPathDetectsNamespaceAmbiguity()
    {
        using var temp = new TemporaryFolder();
        temp.Write("other.xsd", "<xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema' targetNamespace='urn:other'><xs:element name='same' type='xs:string'/></xs:schema>");
        var root = temp.Write("root.xsd", "<xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema' targetNamespace='urn:main'><xs:import namespace='urn:other' schemaLocation='other.xsd'/><xs:element name='same' type='xs:string'/></xs:schema>");
        var document = new SchemaLoader().Load(root);
        Assert.True(document.IsCompiled);
        var result = SchemaPathSearch.Find(SchemaTree.Create(document, SchemaView.Expanded), "/same");
        Assert.Equal(2, result.Matches.Count);
    }

    [Fact]
    public void ExplicitPackageRootAllowsSiblingInclude()
    {
        using var temp = new TemporaryFolder();
        Directory.CreateDirectory(Path.Combine(temp.DirectoryPath, "sub"));
        temp.Write("shared.xsd", "<xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema'><xs:element name='shared' type='xs:string'/></xs:schema>");
        var root = temp.Write("sub/root.xsd", "<xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema'><xs:include schemaLocation='../shared.xsd'/></xs:schema>");
        Assert.False(new SchemaLoader().Load(root).IsCompiled);
        Assert.True(new SchemaLoader().Load(root, new(AllowedDirectory: temp.DirectoryPath)).IsCompiled);
    }

    [Fact]
    public void ReadsDeclaredWindows1251Encoding()
    {
        using var temp = new TemporaryFolder();
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        var path = Path.Combine(temp.DirectoryPath, "russian.xsd");
        File.WriteAllText(path, "<?xml version='1.0' encoding='windows-1251'?><xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema'><xs:annotation><xs:documentation>Кадастр</xs:documentation></xs:annotation></xs:schema>", System.Text.Encoding.GetEncoding(1251));
        var document = new SchemaLoader().Load(path);
        Assert.True(document.IsCompiled, string.Join("\n", document.Diagnostics));
        Assert.Contains("Кадастр", Assert.Single(document.Sources).Text);
    }

    [Fact]
    public void RecursionTerminatesAndIsExplicit()
    {
        var nodes = Walk(SchemaTree.Create(Demo(), SchemaView.Expanded)).ToArray();
        Assert.Contains(nodes, n => n.IsRecursive);
        Assert.All(nodes.Where(n => n.IsRecursive), n => Assert.Empty(n.Children));
        Assert.InRange(nodes.Length, 5, 400);
    }

    [Fact]
    public void CompiledIncludesGlobalGroups()
    {
        var roots = SchemaTree.Create(Demo(), SchemaView.Compiled);
        Assert.Contains(roots, n => n.Label.StartsWith("Model groups") && n.Children.Count > 0);
        Assert.Contains(roots, n => n.Label.StartsWith("Attribute groups") && n.Children.Count > 0);
    }

    [Fact]
    public void EnumerationAndDocumentationAreInspectable()
    {
        var nodes = Walk(SchemaTree.Create(Demo(), SchemaView.Raw)).ToArray();
        var facet = nodes.First(n => n.Value is XmlSchemaEnumerationFacet f && f.Value == "active");
        Assert.Equal("Действующий", SchemaInspector.Annotation(facet));
        Assert.Contains(SchemaInspector.Describe(facet), p => p.Name == "Value" && p.Value == "active");
        Assert.Contains(nodes, n => n.Value is XmlSchemaPatternFacet);
    }

    [Fact]
    public async Task ValidatesXmlAndReportsErrors()
    {
        var document = Demo();
        var valid = await SchemaValidator.ValidateAsync(document, Sample("valid.xml"));
        var invalid = await SchemaValidator.ValidateAsync(document, Sample("invalid.xml"));
        Assert.DoesNotContain(valid, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(invalid, d => d.Severity == DiagnosticSeverity.Error && d.Line > 0);
    }

    [Theory]
    [InlineData("https://example.invalid/a.xsd")]
    [InlineData("../outside.xsd")]
    [InlineData("missing.xsd")]
    public void RejectsExternalAndMissingResources(string location)
    {
        using var temp = new TemporaryFolder();
        var path = temp.Write("root.xsd", $"<xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema'><xs:include schemaLocation='{location}'/></xs:schema>");
        var d = new SchemaLoader().Load(path);
        Assert.False(d.IsCompiled);
        Assert.NotEmpty(d.Diagnostics);
    }

    [Fact]
    public void RejectsDtdInDependency()
    {
        using var temp = new TemporaryFolder();
        temp.Write("dependency.xsd", "<!DOCTYPE xs:schema [<!ENTITY x 'test'>]><xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema'/>");
        var root = temp.Write("root.xsd", "<xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema'><xs:include schemaLocation='dependency.xsd'/></xs:schema>");
        Assert.False(new SchemaLoader().Load(root).IsCompiled);
    }

    [Fact]
    public void RejectsDtdInRoot()
    {
        using var temp = new TemporaryFolder();
        var root = temp.Write("root.xsd", "<!DOCTYPE xs:schema><xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema'/>");
        Assert.False(new SchemaLoader().Load(root).IsCompiled);
    }

    [Fact]
    public void MalformedSourceRemainsAvailable()
    {
        using var temp = new TemporaryFolder();
        var root = temp.Write("root.xsd", "<xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema'>");
        var d = new SchemaLoader().Load(root);
        Assert.False(d.IsCompiled);
        Assert.Single(d.Sources);
        Assert.NotEmpty(d.Sources[0].Text);
        Assert.Contains(d.Diagnostics, x => x.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void SizeLimitIsEnforced()
    {
        var result = new SchemaLoader().Load(Sample("demo.xsd"), new(MaxFileBytes: 16));
        Assert.False(result.IsCompiled);
        Assert.NotEmpty(result.Diagnostics);
    }

    [Fact]
    public async Task HonorsCancellation()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new SchemaLoader().LoadAsync(Sample("demo.xsd"), cancellationToken: new CancellationToken(true)));
    }

    [Fact]
    public void RejectsSymbolicLinkDependency()
    {
        if (OperatingSystem.IsWindows()) return; // Windows link creation may require privileges.
        using var temp = new TemporaryFolder();
        var target = temp.Write("target.xsd", "<xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema'/>");
        File.CreateSymbolicLink(Path.Combine(temp.DirectoryPath, "link.xsd"), target);
        var root = temp.Write("root.xsd", "<xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema'><xs:include schemaLocation='link.xsd'/></xs:schema>");
        Assert.False(new SchemaLoader().Load(root).IsCompiled);
    }

    private sealed class TemporaryFolder : IDisposable
    {
        public string DirectoryPath { get; } = Path.Combine(Path.GetTempPath(), "xmlkit-" + Guid.NewGuid().ToString("N"));
        public TemporaryFolder() => Directory.CreateDirectory(DirectoryPath);
        public string Write(string name, string text)
        {
            var path = Path.Combine(DirectoryPath, name); File.WriteAllText(path, text); return path;
        }
        public void Dispose() => Directory.Delete(DirectoryPath, true);
    }
}
