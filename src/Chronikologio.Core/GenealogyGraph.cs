namespace Chronikologio.Core;

/// <summary>A bounded visual projection of the existing private GEDCOM document.
/// Edges are explicit recorded family relationships, never inferred biological parentage.</summary>
public static class GenealogyGraph
{
    public const int MaximumNodes=60, MaximumDepth=4;
    public sealed record Node(GedcomPreview.Person Person,int Generation);
    public sealed record Edge(string ParentId,string ChildId);
    public sealed record Projection(IReadOnlyList<Node> Nodes,IReadOnlyList<Edge> Edges,int ReachablePeople,int OmittedPeople,bool Ancestors);
    public static Projection Build(GedcomPreview.Document document,string rootId,bool ancestors,int depth=3,int limit=MaximumNodes)
    {
        ArgumentNullException.ThrowIfNull(document);
        if(depth<1||depth>MaximumDepth)throw new ArgumentOutOfRangeException(nameof(depth));
        if(limit<1||limit>MaximumNodes)throw new ArgumentOutOfRangeException(nameof(limit));
        var root=document.People.FirstOrDefault(p=>p.Id==rootId)??throw new ArgumentException("Unknown root.",nameof(rootId));
        var all=document.Generations(rootId,ancestors);
        // Keep BFS generation order; ordinal IDs make same-generation truncation stable.
        var nodes=new[]{new Node(root,0)}.Concat(all.Where(n=>n.Generation<=depth)
            .OrderBy(n=>n.Generation).ThenBy(n=>n.Person.Id,StringComparer.Ordinal)
            .Take(limit-1).Select(n=>new Node(n.Person,n.Generation))).ToArray();
        var visible=nodes.Select(n=>n.Person.Id).ToHashSet(StringComparer.Ordinal);
        var edges=new HashSet<Edge>();
        foreach(var family in document.Families)
            foreach(var parent in family.Parents)
            {
                if(!visible.Contains(parent))continue;
                foreach(var child in family.Children)
                    if(visible.Contains(child))edges.Add(new(parent,child));
            }
        return new(Array.AsReadOnly(nodes),Array.AsReadOnly(edges.OrderBy(e=>e.ParentId,StringComparer.Ordinal).ThenBy(e=>e.ChildId,StringComparer.Ordinal).ToArray()),all.Count+1,all.Count+1-nodes.Length,ancestors);
    }
}
