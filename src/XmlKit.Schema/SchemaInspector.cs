using System.Globalization;
using System.Xml;
using System.Xml.Schema;

namespace XmlKit.Schema;

public sealed record InspectorProperty(string Category, string Name, string Value);

/// <summary>Explicit, read-only descriptors for the SOM; no reflection or dynamic code generation.</summary>
public static class SchemaInspector
{
    public static IReadOnlyList<InspectorProperty> Describe(SchemaNode node)
    {
        var v = node.Value;
        var rows = new List<InspectorProperty>();
        void P(string category, string name, object? value) => rows.Add(new(category, name,
            value switch { null => "—", XmlQualifiedName q => SchemaTree.QName(q),
                XmlSchemaObject o => SchemaTree.Label(o),
                IFormattable f => f.ToString(null, CultureInfo.InvariantCulture), _ => value.ToString() ?? "—" }));
        void General(string name, object? value) => P("General", name, value);
        void Type(string name, object? value) => P("Type / compiled", name, value);
        void Occurrence(string name, object? value) => P("Occurrence", name, value);
        General("Node", node.Label);
        General("Path (local names)", string.IsNullOrEmpty(node.Path) ? null : node.Path);
        if (node.IsRecursive) General("Recursive reference", true);
        if (v is null) return rows;
        General("CLR class", v.GetType().Name);
        General("Parent", v.Parent is null ? null : SchemaTree.Label(v.Parent));
        if (v is XmlSchemaAnnotated annotated)
        {
            General("Id", annotated.Id);
            General("Unhandled attributes", annotated.UnhandledAttributes?.Length ?? 0);
        }
        foreach (var ns in v.Namespaces.ToArray())
            P("Namespaces", string.IsNullOrEmpty(ns.Name) ? "(default)" : ns.Name, ns.Namespace);
        if (v is XmlSchemaParticle p)
        {
            Occurrence("MinOccurs", p.MinOccurs);
            Occurrence("MaxOccurs", p.MaxOccurs == decimal.MaxValue ? "unbounded" : p.MaxOccurs);
        }
        if (v is XmlSchemaType t)
        {
            General("Name", t.Name); General("QualifiedName", t.QualifiedName);
            Type("BaseXmlSchemaType", t.BaseXmlSchemaType);
            Type("Datatype", t.Datatype?.TypeCode); Type("ValueType", t.Datatype?.ValueType.FullName);
            Type("DerivedBy", t.DerivedBy); Type("Final", t.Final);
            Type("FinalResolved", t.FinalResolved);
        }
        switch (v)
        {
            case XmlSchemaElement e:
                General("Name", e.Name); General("QualifiedName", e.QualifiedName);
                General("RefName", e.RefName); General("Form", e.Form);
                General("Abstract", e.IsAbstract); General("Nillable", e.IsNillable);
                General("SubstitutionGroup", e.SubstitutionGroup);
                Type("SchemaTypeName", e.SchemaTypeName);
                Type("ElementSchemaType", e.ElementSchemaType);
                Type("Datatype", e.ElementSchemaType?.Datatype?.TypeCode);
                General("Default", e.DefaultValue); General("Fixed", e.FixedValue);
                General("Block", e.Block); General("Final", e.Final);
                Type("BlockResolved", e.BlockResolved); Type("FinalResolved", e.FinalResolved);
                General("Constraints", e.Constraints.Count);
                break;
            case XmlSchemaAttribute a:
                General("Name", a.Name); General("QualifiedName", a.QualifiedName);
                General("RefName", a.RefName); General("Form", a.Form);
                Occurrence("Use", a.Use); Type("SchemaTypeName", a.SchemaTypeName);
                Type("AttributeSchemaType", a.AttributeSchemaType);
                Type("Datatype", a.AttributeSchemaType?.Datatype?.TypeCode);
                General("Default", a.DefaultValue); General("Fixed", a.FixedValue);
                break;
            case XmlSchemaComplexType c:
                Type("ContentType", c.ContentType); Type("ContentTypeParticle", c.ContentTypeParticle);
                Type("AttributeUses", c.AttributeUses.Count); Type("AttributeWildcard", c.AttributeWildcard);
                General("Mixed", c.IsMixed); General("Abstract", c.IsAbstract);
                break;
            case XmlSchemaSimpleType s: Type("Content", s.Content); break;
            case XmlSchema s:
                General("TargetNamespace", s.TargetNamespace); General("Version", s.Version);
                General("ElementFormDefault", s.ElementFormDefault); General("AttributeFormDefault", s.AttributeFormDefault);
                General("Items", s.Items.Count); General("Includes", s.Includes.Count);
                General("BlockDefault", s.BlockDefault); General("FinalDefault", s.FinalDefault); break;
            case XmlSchemaGroupBase g: General("Items", g.Items.Count); break;
            case XmlSchemaGroup g: General("Name", g.Name); General("QualifiedName", g.QualifiedName); break;
            case XmlSchemaGroupRef g: General("RefName", g.RefName); break;
            case XmlSchemaAttributeGroup g: General("Name", g.Name); General("QualifiedName", g.QualifiedName); General("Attributes", g.Attributes.Count); break;
            case XmlSchemaAttributeGroupRef g: General("RefName", g.RefName); break;
            case XmlSchemaImport i: General("Namespace", i.Namespace); General("SchemaLocation", i.SchemaLocation); break;
            case XmlSchemaExternal e: General("SchemaLocation", e.SchemaLocation); break;
            case XmlSchemaAny a: General("Namespace", a.Namespace); General("ProcessContents", a.ProcessContents); break;
            case XmlSchemaAnyAttribute a: General("Namespace", a.Namespace); General("ProcessContents", a.ProcessContents); break;
            case XmlSchemaFacet f: General("Value", f.Value); General("Fixed", f.IsFixed); break;
            case XmlSchemaSimpleTypeRestriction r: Type("BaseTypeName", r.BaseTypeName); General("Facets", r.Facets.Count); break;
            case XmlSchemaComplexContentExtension e: Type("BaseTypeName", e.BaseTypeName); break;
            case XmlSchemaComplexContentRestriction r: Type("BaseTypeName", r.BaseTypeName); break;
            case XmlSchemaSimpleContentExtension e: Type("BaseTypeName", e.BaseTypeName); break;
            case XmlSchemaSimpleContentRestriction r: Type("BaseTypeName", r.BaseTypeName); break;
            case XmlSchemaSimpleTypeList l: Type("ItemTypeName", l.ItemTypeName); break;
            case XmlSchemaSimpleTypeUnion u: Type("MemberTypes", string.Join(", ", (u.MemberTypes ?? []).Select(SchemaTree.QName))); break;
            case XmlSchemaIdentityConstraint c:
                General("Name", c.Name); General("QualifiedName", c.QualifiedName);
                General("Selector", c.Selector?.XPath); General("Fields", c.Fields.Count);
                if (c is XmlSchemaKeyref k) General("Refer", k.Refer);
                break;
            case XmlSchemaXPath x: General("XPath", x.XPath); break;
            case XmlSchemaDocumentation d: General("Language", d.Language); General("Source", d.Source); break;
            case XmlSchemaAppInfo a: General("Source", a.Source); break;
        }
        P("Source", "Uri", v.SourceUri);
        P("Source", "Line", v.LineNumber);
        P("Source", "Column", v.LinePosition);
        return rows.AsReadOnly();
    }

    public static string Annotation(SchemaNode? node)
    {
        var v = node?.Value;
        static string Text(XmlNode?[]? nodes) => nodes is null ? "" : string.Join(" ", nodes.Select(n => n?.InnerText)).Trim();
        if (v is XmlSchemaDocumentation doc) return Text(doc.Markup);
        if (v is XmlSchemaAppInfo info) return Text(info.Markup);
        var annotation = v as XmlSchemaAnnotation ?? (v as XmlSchemaAnnotated)?.Annotation;
        return annotation is null ? "" : string.Join(Environment.NewLine,
            annotation.Items.Cast<XmlSchemaObject>().Select(i => i switch
            {
                XmlSchemaDocumentation d => Text(d.Markup),
                XmlSchemaAppInfo a => Text(a.Markup),
                _ => ""
            }).Where(s => s.Length > 0));
    }
}
