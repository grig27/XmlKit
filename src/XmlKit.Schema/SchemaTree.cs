using System.Xml;
using System.Xml.Schema;

namespace XmlKit.Schema;

public enum SchemaView { Raw, Compiled, Expanded }

/// <summary>Lazy navigation projection referencing SOM objects, never copying the schema graph.</summary>
public sealed class SchemaNode
{
    private readonly Lazy<IReadOnlyList<SchemaNode>> _children;
    public string Label { get; }
    public XmlSchemaObject? Value { get; }
    public string Path { get; }
    public bool CanExpand { get; }
    public bool IsRecursive { get; }
    public string? SourcePath { get; }
    public IReadOnlyList<SchemaNode> Children => _children.Value;
    internal SchemaNode(string label, XmlSchemaObject? value, string path,
        Func<IReadOnlyList<SchemaNode>>? children = null, bool recursive = false, string? sourcePath = null)
    {
        Label = label; Value = value; Path = path; IsRecursive = recursive;
        CanExpand = children is not null;
        SourcePath = sourcePath;
        _children = new(children ?? (() => []), LazyThreadSafetyMode.ExecutionAndPublication);
    }
    public override string ToString() => Label;
}

public static class SchemaTree
{
    public static IReadOnlyList<SchemaNode> Create(SchemaDocument document, SchemaView view)
    {
        if (view == SchemaView.Raw)
            return document.Sources.Select(s => s.RawSchema is not null
                ? Node(s.RawSchema, view, "", [], Path.GetFileName(s.Path), s.Path)
                : new SchemaNode(Path.GetFileName(s.Path) + " (unparsed)", null, "", sourcePath: s.Path)).ToArray();
        if (!document.IsCompiled) return [];
        var set = document.Schemas;
        if (view == SchemaView.Expanded)
            return Table(set.GlobalElements).Select(o => Node(o, view, "", [])).ToArray();

        var schemas = set.Schemas().Cast<XmlSchema>().ToArray();
        return [
            Folder("Global elements", Table(set.GlobalElements), view),
            Folder("Global types", Table(set.GlobalTypes), view),
            Folder("Global attributes", Table(set.GlobalAttributes), view),
            Folder("Model groups", schemas.SelectMany(s => Table(s.Groups)), view),
            Folder("Attribute groups", schemas.SelectMany(s => Table(s.AttributeGroups)), view),
            Folder("Schemas / namespaces", schemas, view)
        ];
    }

    private static SchemaNode Folder(string name, IEnumerable<XmlSchemaObject> items, SchemaView view)
    {
        var list = items.ToArray();
        return new($"{name} ({list.Length})", null, "", list.Length == 0 ? null
            : () => list.Select(o => Node(o, view, "", [])).ToArray());
    }

    private static IEnumerable<XmlSchemaObject> Table(XmlSchemaObjectTable table) =>
        table.Values.Cast<XmlSchemaObject>().OrderBy(Label, StringComparer.Ordinal);

    private static SchemaNode Node(XmlSchemaObject value, SchemaView view, string path,
        XmlSchemaObject[] ancestors, string? label = null, string? sourcePath = null)
    {
        path = AppendPath(path, value);
        var recursive = ancestors.Any(a => ReferenceEquals(a, value));
        if (recursive) return new((label ?? Label(value)) + " ↻ recursive reference", value, path, recursive: true);
        var next = ancestors.Append(value).ToArray();
        // Types themselves can be shared. The ancestor list belongs to this occurrence, not a global visited set.
        return new(label ?? Label(value), value, path,
            MayHaveChildren(value) ? () => Children(value, view, path, next) : null,
            sourcePath: sourcePath);
    }

    private static bool MayHaveChildren(XmlSchemaObject o) => o is
        XmlSchema or XmlSchemaExternal or XmlSchemaElement or XmlSchemaAttribute or XmlSchemaType or
        XmlSchemaGroupBase or XmlSchemaGroup or XmlSchemaGroupRef or XmlSchemaAttributeGroup or
        XmlSchemaComplexContent or XmlSchemaSimpleContent or XmlSchemaComplexContentExtension or
        XmlSchemaComplexContentRestriction or XmlSchemaSimpleContentExtension or XmlSchemaSimpleContentRestriction or
        XmlSchemaSimpleTypeRestriction or XmlSchemaSimpleTypeList or XmlSchemaSimpleTypeUnion or
        XmlSchemaIdentityConstraint or XmlSchemaAnnotation;

    private static string AppendPath(string path, XmlSchemaObject o)
    {
        // Display path uses local names; QName is available in inspector. Not an executable XPath.
        return o switch
        {
            XmlSchemaElement e => path + "/" + Name(e.QualifiedName, e.Name, e.RefName),
            XmlSchemaAttribute a => path + "/@" + Name(a.QualifiedName, a.Name, a.RefName),
            _ => path
        };
    }

    private static IReadOnlyList<SchemaNode> Children(XmlSchemaObject o, SchemaView view,
        string path, XmlSchemaObject[] ancestry)
    {
        var result = new List<SchemaNode>();
        bool compiled = view != SchemaView.Raw;
        void Add(XmlSchemaObject? obj, string? label = null)
        {
            if (obj is not null) result.Add(Node(obj, view, path, ancestry, label));
        }
        void AddAll(IEnumerable<XmlSchemaObject> items) { foreach (var item in items) Add(item); }
        void Collection(XmlSchemaObjectCollection objects) => AddAll(objects.Cast<XmlSchemaObject>());
        void Complex(XmlSchemaComplexType type)
        {
            if (compiled)
            {
                AddAll(Table(type.AttributeUses));
                Add(type.AttributeWildcard);
                if (type.ContentTypeParticle is XmlSchemaElement or XmlSchemaGroupBase or XmlSchemaGroupRef or XmlSchemaAny)
                    Add(type.ContentTypeParticle);
            }
            else
            {
                Add(type.ContentModel); Add(type.Particle);
                Collection(type.Attributes); Add(type.AnyAttribute);
            }
        }
        switch (o)
        {
            case XmlSchema schema:
                Collection(schema.Includes);
                Collection(schema.Items);
                break;
            case XmlSchemaRedefine redefine:
                Collection(redefine.Items);
                if (compiled) Add(redefine.Schema, "Resolved schema");
                break;
            case XmlSchemaExternal external:
                // The raw model intentionally doesn't resolve links; compiled external.Schema may be populated.
                if (compiled) Add(external.Schema, "Resolved schema");
                break;
            case XmlSchemaElement element:
                var type = compiled ? element.ElementSchemaType : element.SchemaType;
                if (view == SchemaView.Expanded && type is XmlSchemaComplexType ct)
                {
                    if (ancestry.Any(a => ReferenceEquals(a, ct)))
                        result.Add(new("↻ " + Label(ct) + " (recursive type)", ct, path, recursive: true));
                    else
                    {
                        var typeAncestry = ancestry.Append(ct).ToArray();
                        foreach (var a in Table(ct.AttributeUses))
                            result.Add(Node(a, view, path, typeAncestry));
                        if (ct.AttributeWildcard is { } aw) result.Add(Node(aw, view, path, typeAncestry));
                        if (ct.ContentTypeParticle is XmlSchemaElement or XmlSchemaGroupBase or XmlSchemaGroupRef or XmlSchemaAny)
                            result.Add(Node(ct.ContentTypeParticle, view, path, typeAncestry));
                    }
                }
                else Add(type, type is null ? null : "Type: " + Label(type));
                Collection(element.Constraints);
                break;
            case XmlSchemaAttribute attribute:
                Add(compiled ? attribute.AttributeSchemaType : attribute.SchemaType);
                break;
            case XmlSchemaComplexType complex:
                Complex(complex); break;
            case XmlSchemaSimpleType simple:
                Add(simple.Content);
                if (compiled && simple.BaseXmlSchemaType is { } bt && !ReferenceEquals(bt, simple))
                    Add(bt, "Base: " + Label(bt));
                break;
            case XmlSchemaGroupBase group:
                Collection(group.Items); break;
            case XmlSchemaGroup group:
                Add(group.Particle); break;
            case XmlSchemaGroupRef reference when compiled:
                Add(reference.Particle); break;
            case XmlSchemaAttributeGroup group:
                Collection(group.Attributes);
                Add(group.AnyAttribute); break;
            case XmlSchemaComplexContent content:
                Add(content.Content); break;
            case XmlSchemaSimpleContent content:
                Add(content.Content); break;
            case XmlSchemaComplexContentExtension extension:
                Add(extension.Particle); Collection(extension.Attributes); Add(extension.AnyAttribute); break;
            case XmlSchemaComplexContentRestriction restriction:
                Add(restriction.Particle); Collection(restriction.Attributes); Add(restriction.AnyAttribute); break;
            case XmlSchemaSimpleContentExtension extension:
                Collection(extension.Attributes); Add(extension.AnyAttribute); break;
            case XmlSchemaSimpleContentRestriction restriction:
                Add(restriction.BaseType); Collection(restriction.Facets); Collection(restriction.Attributes); Add(restriction.AnyAttribute); break;
            case XmlSchemaSimpleTypeRestriction restriction:
                Add(restriction.BaseType); Collection(restriction.Facets); break;
            case XmlSchemaSimpleTypeList list:
                Add(compiled ? list.BaseItemType : list.ItemType); break;
            case XmlSchemaSimpleTypeUnion union:
                if (compiled && union.BaseMemberTypes is { } members) AddAll(members);
                else Collection(union.BaseTypes);
                break;
            case XmlSchemaIdentityConstraint constraint:
                Add(constraint.Selector, "Selector: " + constraint.Selector?.XPath);
                Collection(constraint.Fields); break;
            case XmlSchemaAnnotation annotation:
                Collection(annotation.Items); break;
        }
        if (o is XmlSchemaAnnotated { Annotation: { } note } && o is not XmlSchemaAnnotation)
            Add(note, "Annotation");
        return result.AsReadOnly();
    }

    private static string Name(XmlQualifiedName q, string? fallback, XmlQualifiedName reference) =>
        !q.IsEmpty ? q.Name : !reference.IsEmpty ? reference.Name : fallback ?? "(anonymous)";
    internal static string QName(XmlQualifiedName? q) =>
        q is null || q.IsEmpty ? "—" : q.Namespace.Length == 0 ? q.Name : $"{q.Name}  [{q.Namespace}]";
    internal static string Occurs(XmlSchemaParticle p) =>
        $"{p.MinOccurs}..{(p.MaxOccurs == decimal.MaxValue ? "∞" : p.MaxOccurs.ToString())}";
    internal static string Label(XmlSchemaObject o) => o switch
    {
        XmlSchemaElement e => $"{Name(e.QualifiedName, e.Name, e.RefName)}  [{Occurs(e)}]",
        XmlSchemaAttribute a => $"@{Name(a.QualifiedName, a.Name, a.RefName)}  ({a.Use})",
        XmlSchemaComplexType t => $"complexType {Name(t.QualifiedName, t.Name, XmlQualifiedName.Empty)}",
        XmlSchemaSimpleType t => $"simpleType {Name(t.QualifiedName, t.Name, XmlQualifiedName.Empty)}",
        XmlSchemaSequence p => $"sequence [{Occurs(p)}]",
        XmlSchemaChoice p => $"choice [{Occurs(p)}]",
        XmlSchemaAll p => $"all [{Occurs(p)}]",
        XmlSchemaGroup g => $"group {g.Name}",
        XmlSchemaGroupRef g => $"group ref {QName(g.RefName)} [{Occurs(g)}]",
        XmlSchemaAttributeGroup g => $"attributeGroup {g.Name}",
        XmlSchemaAttributeGroupRef g => $"attributeGroup ref {QName(g.RefName)}",
        XmlSchemaAny a => $"any ({a.Namespace}) [{Occurs(a)}]",
        XmlSchemaAnyAttribute a => $"anyAttribute ({a.Namespace})",
        XmlSchemaFacet facet => $"{facet.GetType().Name.Replace("XmlSchema", "").Replace("Facet", "")}: {facet.Value}",
        XmlSchemaDocumentation d => $"documentation {d.Language}",
        XmlSchemaAppInfo => "appInfo",
        XmlSchemaImport i => $"import {i.Namespace} → {i.SchemaLocation}",
        XmlSchemaExternal e => $"{e.GetType().Name.Replace("XmlSchema", "")} {e.SchemaLocation}",
        XmlSchema s => $"schema [{s.TargetNamespace ?? "no namespace"}]",
        XmlSchemaXPath x => x.XPath ?? "XPath",
        XmlSchemaIdentityConstraint c => $"{c.GetType().Name.Replace("XmlSchema", "")} {c.Name}",
        _ => o.GetType().Name.Replace("XmlSchema", "")
    };
}
