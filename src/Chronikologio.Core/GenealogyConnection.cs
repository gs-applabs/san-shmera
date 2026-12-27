namespace Chronikologio.Core;

/// <summary>Shortest chain of explicitly recorded family memberships. Not a biological
/// relationship or inferred kinship. Each family is expanded once, even for large sibships.</summary>
public static class GenealogyConnection
{
    public const int MaximumDisplayedHops=40;
    public sealed record Hop(GedcomPreview.Person From,GedcomPreview.Person To,string FamilyId,bool FromParent,bool ToParent);
    public sealed record Result(bool Found,int Distance,IReadOnlyList<Hop> Hops);
    public static Result Find(GedcomPreview.Document document,string startId,string endId)
    {
        ArgumentNullException.ThrowIfNull(document);
        var people=document.People.ToDictionary(p=>p.Id,StringComparer.Ordinal);
        if(!people.ContainsKey(startId)||!people.ContainsKey(endId))throw new ArgumentException("Unknown person.");
        if(startId==endId)return new(true,0,Array.Empty<Hop>());
        var membership=new Dictionary<string,List<GedcomPreview.Family>>(StringComparer.Ordinal);
        foreach(var family in document.Families.OrderBy(f=>f.Id,StringComparer.Ordinal))
            foreach(var id in family.Parents.Concat(family.Children))
            {
                if(!membership.TryGetValue(id,out var list))membership[id]=list=new();
                list.Add(family);
            }
        var seen=new HashSet<string>(StringComparer.Ordinal){startId};
        var expanded=new HashSet<string>(StringComparer.Ordinal);
        var previous=new Dictionary<string,(string Person,GedcomPreview.Family Family)>(StringComparer.Ordinal);
        var queue=new Queue<string>();queue.Enqueue(startId);
        while(queue.TryDequeue(out var current)&&!seen.Contains(endId))
        {
            if(!membership.TryGetValue(current,out var families))continue;
            foreach(var family in families)
            {
                if(!expanded.Add(family.Id))continue;
                foreach(var next in family.Parents.Concat(family.Children).OrderBy(id=>id,StringComparer.Ordinal))
                {
                    if(!people.ContainsKey(next)||!seen.Add(next))continue;
                    previous[next]=(current,family);queue.Enqueue(next);
                }
            }
        }
        if(!seen.Contains(endId))return new(false,0,Array.Empty<Hop>());
        var hops=new List<Hop>();
        for(string id=endId;id!=startId;)
        {
            var step=previous[id];
            hops.Add(new(people[step.Person],people[id],step.Family.Id,step.Family.Parents.Contains(step.Person),step.Family.Parents.Contains(id)));
            id=step.Person;
        }
        hops.Reverse();
        return new(true,hops.Count,Array.AsReadOnly(hops.Take(MaximumDisplayedHops).ToArray()));
    }
}
