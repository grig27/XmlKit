using System.Xml.Schema;

namespace XmlKit.Schema;

public sealed record SchemaPathSearchResult(IReadOnlyList<IReadOnlyList<SchemaNode>> Matches, bool LimitReached);

/// <summary>Finds context-specific element or attribute occurrences by local-name path.
/// This is intentionally not an XPath evaluator; namespaces are shown in the inspector.</summary>
public static class SchemaPathSearch
{
    public static SchemaPathSearchResult Find(IEnumerable<SchemaNode> roots, string path,
        int maxVisited = 50_000, CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxVisited);
        path = path.Trim();
        if (!path.StartsWith('/')) path = "/" + path;
        path = path.TrimEnd('/');
        var matches = new List<IReadOnlyList<SchemaNode>>();
        var stack = new Stack<(SchemaNode Node, SchemaNode[] Parents)>();
        foreach (var root in roots.Reverse()) stack.Push((root, []));
        int visited = 0;
        while (stack.Count > 0 && matches.Count < 2)
        {
            ct.ThrowIfCancellationRequested();
            if (++visited > maxVisited) return new(matches, true);
            var (node, parents) = stack.Pop();
            if (node.Path.Length > 0 && node.Path != path &&
                !path.StartsWith(node.Path + "/", StringComparison.Ordinal)) continue;
            var ancestry = parents.Append(node).ToArray();
            if (node.Path == path && node.Value is XmlSchemaElement or XmlSchemaAttribute)
            {
                matches.Add(ancestry);
                continue;
            }
            if (ancestry.Length >= 128 && node.CanExpand) return new(matches, true);
            foreach (var child in node.Children.Reverse()) stack.Push((child, ancestry));
        }
        return new(matches, false);
    }
}
