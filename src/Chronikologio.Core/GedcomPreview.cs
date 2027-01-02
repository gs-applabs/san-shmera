using System.Text;
using System.Text.RegularExpressions;

namespace Chronikologio.Core;

/// <summary>Private, read-only UTF-8 GEDCOM 5.5/5.5.1/7 subset. No external files,
/// network, executable content, identity inference or public feed. Dates remain literal.</summary>
public static partial class GedcomPreview
{
    public const int MaxBytes=8*1024*1024, MaxPeople=10000, MaxFamilies=10000, MaxRelationships=50000, MaxSearchLength=250;
    public sealed record Person(string Id,string Name,string Birth,string Death)
    {
        // Explicit private record identifier distinguishes homonyms; no inferred identity.
        public string DisplayLabel=>string.IsNullOrWhiteSpace(Name)?Id:$"{Name} ({Id})";
    }
    public sealed record Family(string Id,IReadOnlyList<string> Parents,IReadOnlyList<string> Children);
    public enum SearchField { NameOrId, Birth, Death, All, FamilyId }
    public sealed record Document(IReadOnlyList<Person> People,IReadOnlyList<Family> Families,int IgnoredLines)
    {
        // Exact admitted UTF-8 text identity, kept private to the core. Never
        // written in clear text to the notebook or exposed as a public identifier.
        internal string SourceFingerprint { get; init; }="";
        // Raw-file identity for an explicitly admitted original, including BOM.
        // Keep separate from the text identity used by existing encrypted notebooks.
        internal string RawSourceFingerprint { get; init; }="";
        // Search only explicit GEDCOM text; dates are never parsed, normalized
        // into guessed dates, or matched as inferred genealogical facts.
        public Person[] Search(string query, SearchField field, System.Globalization.CultureInfo culture)
        {
            query=query.Trim();
            if(query.Length>MaxSearchLength)throw new ArgumentException("Search exceeds length limit.");
            if(!Enum.IsDefined(field))throw new ArgumentOutOfRangeException(nameof(field));
            if(query.Length==0)return People.ToArray();
            if(field==SearchField.FamilyId)
                return Resolve(Families.Where(f=>f.Id==query).SelectMany(f=>f.Parents.Concat(f.Children))).ToArray();
            var compare=culture.CompareInfo;
            const System.Globalization.CompareOptions options=System.Globalization.CompareOptions.IgnoreCase|System.Globalization.CompareOptions.IgnoreNonSpace;
            bool Contains(string value)=>compare.IndexOf(value,query,options)>=0;
            return People.Where(p=>field switch
            {
                SearchField.NameOrId=>p.Id==query||Contains(p.Name),
                SearchField.Birth=>Contains(p.Birth),
                SearchField.Death=>Contains(p.Death),
                SearchField.All=>p.Id==query||Contains(p.Name)||Contains(p.Birth)||Contains(p.Death),
                _=>false
            }).ToArray();
        }
        public IReadOnlyList<Person> ParentsOf(string id)=>Resolve(Families.Where(f=>f.Children.Contains(id)).SelectMany(f=>f.Parents));
        public IReadOnlyList<Person> ChildrenOf(string id)=>Resolve(Families.Where(f=>f.Parents.Contains(id)).SelectMany(f=>f.Children));
        public IReadOnlyList<Person> PartnersOf(string id)=>Resolve(Families.Where(f=>f.Parents.Contains(id)).SelectMany(f=>f.Parents).Where(p=>p!=id));
        // Shared family membership only; does not infer biological relationships.
        public IReadOnlyList<Person> SiblingsOf(string id)=>Resolve(Families.Where(f=>f.Children.Contains(id)).SelectMany(f=>f.Children).Where(p=>p!=id));
        public sealed record GenerationMember(Person Person,int Generation)
        {
            public string DisplayLabel=>$"{Generation} · {Person.DisplayLabel}";
        }
        // Breadth-first traversal of explicit family edges; each person appears once
        // at minimum recorded distance. Never infer biological parentage.
        public IReadOnlyList<GenerationMember> Generations(string id,bool ancestors)
        {
            var people=People.ToDictionary(p=>p.Id,StringComparer.Ordinal);
            if(!people.ContainsKey(id))return Array.Empty<GenerationMember>();
            var edges=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);
            foreach(var family in Families)
                foreach(var parent in family.Parents)
                    foreach(var child in family.Children)
                    {
                        var from=ancestors?child:parent;var to=ancestors?parent:child;
                        if(!edges.TryGetValue(from,out var list))edges[from]=list=new(StringComparer.Ordinal);
                        list.Add(to);
                    }
            var seen=new HashSet<string>(StringComparer.Ordinal){id};
            var queue=new Queue<(string Id,int Depth)>();queue.Enqueue((id,0));
            var result=new List<GenerationMember>();
            while(queue.TryDequeue(out var current))
            {
                if(!edges.TryGetValue(current.Id,out var next))continue;
                foreach(var target in next)
                {
                    if(!people.TryGetValue(target,out var person)||!seen.Add(target))continue;
                    var depth=current.Depth+1;result.Add(new(person,depth));queue.Enqueue((target,depth));
                }
            }
            return result.AsReadOnly();
        }
        private IReadOnlyList<Person> Resolve(IEnumerable<string> ids)
        {
            var set=ids.ToHashSet(StringComparer.Ordinal);return People.Where(p=>set.Contains(p.Id)).ToArray();
        }
    }
    [GeneratedRegex(@"^([0-9]{1,2}) (?:(@[^@\s]{1,64}@) )?([A-Z0-9_]{1,40})(?: (.*))?$",RegexOptions.CultureInvariant)]
    private static partial Regex LinePattern();
    [GeneratedRegex(@"^@[^@\s]{1,64}@$",RegexOptions.CultureInvariant)]
    private static partial Regex PointerPattern();

    public static Document Read(string path)
    {
        using var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(s.Length>MaxBytes)throw new InvalidDataException("GEDCOM exceeds size limit.");
        var bytes=new byte[(int)s.Length];
        try
        {
            s.ReadExactly(bytes);
            if(s.ReadByte()!=-1)throw new InvalidDataException("GEDCOM changed while reading.");
            return Parse(new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF')) with
                {RawSourceFingerprint=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))};
        }
        catch(DecoderFallbackException ex){throw new InvalidDataException("Only UTF-8 GEDCOM is supported.",ex);}
        finally
        {
            // Clear the owned raw buffer on success and all failure paths.
            // Managed strings and OS caches are not guaranteed to be erased.
            System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes);
        }
    }
    /// <summary>Explicitly requested lossless copy of the same admitted GEDCOM.
    /// Preserve all source bytes (including unsupported fields, BOM and line endings).
    /// Revalidate the chosen source before writing and never overwrite a file.
    /// This is not a GEDCOM editor or a serializer of the limited preview.</summary>
    public static void CopyVerifiedOriginal(Document admitted,string source,string destination)
    {
        ArgumentNullException.ThrowIfNull(admitted);
        if(admitted.RawSourceFingerprint.Length!=64)
            throw new InvalidDataException("An admitted GEDCOM file is required for an exact byte copy.");
        byte[] bytes=Array.Empty<byte>();
        try
        {
            using(var stream=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(stream.Length>MaxBytes)throw new InvalidDataException("GEDCOM exceeds size limit.");
                bytes=new byte[(int)stream.Length];
                stream.ReadExactly(bytes);
                if(stream.ReadByte()!=-1)throw new InvalidDataException("GEDCOM changed while reading.");
            }
            if(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))!=admitted.RawSourceFingerprint)
                throw new InvalidDataException("The selected source does not match the exact admitted file bytes.");
            var target=Path.GetFullPath(destination);
            using var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            // Do not create temporary plaintext copies. If a write fails,
            // the caller must treat the newly created destination as incomplete.
            output.Write(bytes);
            output.Flush(true);
        }
        finally{System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes);}
    }

    public enum EditableField { Name, BirthDate, DeathDate }

    // Only a unique existing literal leaf may be changed. All other bytes,
    // including unknown tags, BOM, line endings and relationships, are retained.
    private static byte[] ReadVerifiedBytes(Document admitted,string source)
    {
        ArgumentNullException.ThrowIfNull(admitted);
        if(admitted.RawSourceFingerprint.Length!=64)throw new InvalidDataException("An admitted GEDCOM is required.");
        byte[] bytes=Array.Empty<byte>();
        try
        {
            using var stream=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(stream.Length>MaxBytes)throw new InvalidDataException("GEDCOM exceeds size limit.");
            bytes=new byte[(int)stream.Length];stream.ReadExactly(bytes);
            if(stream.ReadByte()!=-1||Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))!=admitted.RawSourceFingerprint)
                throw new InvalidDataException("The selected source does not match the admitted file.");
            return bytes;
        }
        catch{System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes);throw;}
    }

    private static (int Offset,int Length,string Value) FindEditableLeaf(string text,string personId,EditableField field)
    {
        if(!Enum.IsDefined(field))throw new ArgumentOutOfRangeException(nameof(field));
        bool inside=false,withinEvent=false,afterTarget=false;
        int events=0;
        var found=new List<(int Offset,int Length,string Value)>();
        foreach(Match line in Regex.Matches(text,@"[^\r\n]+"))
        {
            int bom=line.Index==0?line.Value.Length-line.Value.TrimStart('\uFEFF').Length:0;
            var m=LinePattern().Match(line.Value[bom..]);
            if(!m.Success)throw new InvalidDataException("Malformed GEDCOM line.");
            int level=int.Parse(m.Groups[1].Value,System.Globalization.CultureInfo.InvariantCulture);
            string tag=m.Groups[3].Value;
            if(afterTarget)
            {
                if(level>(field==EditableField.Name?1:2))throw new InvalidDataException("Field has subordinate data; editing refused.");
                afterTarget=false;
            }
            if(level==0){inside=tag=="INDI"&&m.Groups[2].Value==personId;withinEvent=false;}
            if(!inside)continue;
            if(level==1)
            {
                withinEvent=field!=EditableField.Name&&tag==(field==EditableField.BirthDate?"BIRT":"DEAT");
                if(withinEvent)events++;
            }
            if((field==EditableField.Name&&level==1&&tag=="NAME")||
               (field!=EditableField.Name&&withinEvent&&level==2&&tag=="DATE"))
            {
                var value=m.Groups[4];
                if(!value.Success||string.IsNullOrWhiteSpace(value.Value))throw new InvalidDataException("Missing literal field.");
                found.Add((line.Index+bom+value.Index,value.Length,value.Value));afterTarget=true;
            }
        }
        if(found.Count!=1||(field!=EditableField.Name&&events!=1))
            throw new InvalidDataException("A single existing literal field is required.");
        return found[0];
    }

    public static string ReadEditableValue(Document admitted,string source,string personId,EditableField field)
    {
        var bytes=ReadVerifiedBytes(admitted,source);
        try{return FindEditableLeaf(new UTF8Encoding(false,true).GetString(bytes),personId,field).Value;}
        finally{System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes);}
    }

    public sealed record FieldEdit(EditableField Field,string ExpectedOriginal,string Replacement);

    /// <summary>Inspect the available unique literal leaves against the exact
    /// admitted file. Missing or structured fields are not editable.</summary>
    public static IReadOnlyDictionary<EditableField,string> ReadEditableValues(Document admitted,string source,string personId)
    {
        var bytes=ReadVerifiedBytes(admitted,source);
        try
        {
            var text=new UTF8Encoding(false,true).GetString(bytes);
            var values=new Dictionary<EditableField,string>();
            foreach(var field in Enum.GetValues<EditableField>())
                try{values.Add(field,FindEditableLeaf(text,personId,field).Value);}
                catch(InvalidDataException){/* Not an editable unique leaf. */}
            return new System.Collections.ObjectModel.ReadOnlyDictionary<EditableField,string>(values);
        }
        finally{System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes);}
    }

    private static void ValidateReplacement(EditableField field,string replacement)
    {
        if(!Enum.IsDefined(field)||string.IsNullOrWhiteSpace(replacement)||replacement.Length>200||
            replacement.Any(char.IsControl)||replacement.Contains('@')||replacement!=replacement.Trim())
            throw new ArgumentException("Invalid literal replacement.");
        if(field==EditableField.Name)
        {
            int slashes=replacement.Count(c=>c=='/');
            if(slashes is not (0 or 2)||string.IsNullOrWhiteSpace(replacement.Replace("/","")))
                throw new ArgumentException("Invalid GEDCOM name.");
        }
        else if(GenealogyReview.CheckExactDate(replacement,out _)!=GenealogyReview.DateCheck.Valid)
            throw new ArgumentException("Only a complete modern Gregorian date is admitted.");
    }

    public static void ExportEditedValue(Document admitted,string source,string destination,string personId,
        EditableField field,string expectedOriginal,string replacement) =>
        ExportEditedValues(admitted,source,destination,personId,new[]{new FieldEdit(field,expectedOriginal,replacement)});

    /// <summary>Apply a bounded set of unique leaves for one existing person.
    /// Validate every proposed value and the exact source before opening the
    /// destination. Preserve all unrelated bytes, with no overwrite.</summary>
    public static void ExportEditedValues(Document admitted,string source,string destination,string personId,
        IReadOnlyList<FieldEdit> edits)
    {
        ArgumentNullException.ThrowIfNull(edits);
        if(edits.Count is <1 or >3||edits.Select(e=>e.Field).Distinct().Count()!=edits.Count)
            throw new ArgumentException("Select one to three distinct fields.");
        foreach(var edit in edits)ValidateReplacement(edit.Field,edit.Replacement);
        var bytes=ReadVerifiedBytes(admitted,source);
        byte[] result=Array.Empty<byte>();
        try
        {
            var utf8=new UTF8Encoding(false,true);
            var text=utf8.GetString(bytes);
            var replacements=new List<(int Offset,int Length,FieldEdit Edit)>();
            foreach(var edit in edits)
            {
                var leaf=FindEditableLeaf(text,personId,edit.Field);
                if(leaf.Value!=edit.ExpectedOriginal||leaf.Value==edit.Replacement)
                    throw new InvalidDataException("A literal is unchanged or differs from the preview.");
                replacements.Add((leaf.Offset,leaf.Length,edit));
            }
            // Offsets refer to the unchanged source; apply from end to start.
            var edited=text;
            foreach(var leaf in replacements.OrderByDescending(r=>r.Offset))
                edited=edited[..leaf.Offset]+leaf.Edit.Replacement+edited[(leaf.Offset+leaf.Length)..];
            result=utf8.GetBytes(edited);
            if(result.Length>MaxBytes)throw new InvalidDataException("GEDCOM exceeds size limit.");
            var checkedDocument=Parse(edited.TrimStart('\uFEFF'));
            var person=checkedDocument.People.Single(p=>p.Id==personId);
            foreach(var edit in edits)
            {
                var expected=edit.Field==EditableField.Name?edit.Replacement.Replace('/',' ').Trim():edit.Replacement;
                var actual=edit.Field switch{EditableField.Name=>person.Name,EditableField.BirthDate=>person.Birth,_=>person.Death};
                if(actual!=expected)throw new InvalidDataException("Edited field did not round-trip.");
            }
            using var output=new FileStream(Path.GetFullPath(destination),FileMode.CreateNew,FileAccess.Write,FileShare.None);
            output.Write(result);output.Flush(true);
        }
        finally
        {
            System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes);
            System.Security.Cryptography.CryptographicOperations.ZeroMemory(result);
        }
    }

    public static Document Parse(string text)
    {
        if(Encoding.UTF8.GetByteCount(text)>MaxBytes)throw new InvalidDataException("GEDCOM exceeds size limit.");
        var people=new List<Person>();var families=new List<Family>();var ids=new HashSet<string>(StringComparer.Ordinal);
        var parent=new List<string>();var child=new List<string>();
        string type="",id="",name="",birth="",death="",eventTag="",headerTag="",version="",charset="";
        bool head=false,trailer=false,versionSeen=false,charsetSeen=false,husbandSeen=false,wifeSeen=false;int prior=-1,ignored=0,relationships=0;
        void Flush()
        {
            if(type=="INDI")
            {
                if(people.Count>=MaxPeople)throw new InvalidDataException("Too many individuals.");
                people.Add(new(id,name,birth,death));
            }
            if(type=="FAM")
            {
                if(families.Count>=MaxFamilies)throw new InvalidDataException("Too many families.");
                if(parent.Count>2||parent.Distinct().Count()!=parent.Count||child.Distinct().Count()!=child.Count||parent.Intersect(child).Any())
                    throw new InvalidDataException("Invalid family relationships.");
                // Bound explicit edge expansion before constructing graph indexes.
                // Parents without children also consume membership budget.
                int count=parent.Count+child.Count+parent.Count*child.Count;
                if(count>MaxRelationships-relationships)throw new InvalidDataException("Too many family relationships.");
                relationships+=count;
                families.Add(new(id,Array.AsReadOnly(parent.ToArray()),Array.AsReadOnly(child.ToArray())));
            }
            name=birth=death=eventTag="";parent.Clear();child.Clear();husbandSeen=wifeSeen=false;
        }
        using var reader=new StringReader(text);
        while(reader.ReadLine() is string line)
        {
            if(line.Length==0)continue;
            if(trailer||line.Length>4096||line.Any(char.IsControl))throw new InvalidDataException("Invalid GEDCOM line.");
            var m=LinePattern().Match(line);
            if(!m.Success)throw new InvalidDataException("Malformed GEDCOM line.");
            var level=int.Parse(m.Groups[1].Value,System.Globalization.CultureInfo.InvariantCulture);
            var xref=m.Groups[2].Value;var tag=m.Groups[3].Value;var value=m.Groups[4].Value;
            if(level>32||level>prior+1||level!=0&&xref.Length!=0)throw new InvalidDataException("Invalid GEDCOM nesting.");
            prior=level;
            if(level==0)
            {
                Flush();type=tag;id=xref;headerTag="";
                if(!head)
                {
                    if(tag!="HEAD"||xref!=""||value!="")throw new InvalidDataException("Expected GEDCOM HEAD.");
                    head=true;continue;
                }
                if(tag=="HEAD")throw new InvalidDataException("Duplicate GEDCOM HEAD.");
                if(tag=="TRLR"){if(xref!=""||value!="")throw new InvalidDataException("Invalid trailer.");trailer=true;continue;}
                if(xref.Length>0&&!ids.Add(xref))throw new InvalidDataException("Duplicate GEDCOM ID.");
                if(tag is "INDI" or "FAM" && (xref.Length==0 || value.Length!=0))throw new InvalidDataException("Invalid GEDCOM record header.");
                if(tag is not ("INDI" or "FAM"))ignored++;
                continue;
            }
            if(type=="HEAD")
            {
                if(level==1)
                {
                    headerTag=tag;
                    if(tag=="CHAR"){if(charsetSeen)throw new InvalidDataException("Duplicate GEDCOM character set.");charsetSeen=true;charset=value;}
                }
                if(level==2&&headerTag=="GEDC"&&tag=="VERS")
                {if(versionSeen)throw new InvalidDataException("Duplicate GEDCOM version.");versionSeen=true;version=value;}
                continue;
            }
            if(type=="INDI")
            {
                if(level==1)
                {
                    eventTag=tag;
                    if(tag=="NAME"&&name.Length==0)name=value.Replace('/',' ').Trim();
                    else if(tag is not ("BIRT" or "DEAT"))ignored++;
                }
                else if(level==2&&tag=="DATE"&&eventTag is "BIRT" or "DEAT")
                {
                    if(eventTag=="BIRT"&&birth.Length==0)birth=value;
                    else if(eventTag=="DEAT"&&death.Length==0)death=value;
                    else ignored++;
                }
                else ignored++;
            }
            else if(type=="FAM"&&level==1&&tag is "HUSB" or "WIFE" or "CHIL")
            {
                if(!PointerPattern().IsMatch(value))throw new InvalidDataException("Invalid family pointer.");
                // The supported GEDCOM subset has one HUSB and one WIFE slot per family.
                // Two distinct pointers in the same slot are ambiguous, not a second role.
                if(tag=="HUSB"){if(husbandSeen)throw new InvalidDataException("Duplicate HUSB role.");husbandSeen=true;}
                if(tag=="WIFE"){if(wifeSeen)throw new InvalidDataException("Duplicate WIFE role.");wifeSeen=true;}
                var list=tag=="CHIL"?child:parent;
                if(list.Count>=MaxPeople)throw new InvalidDataException("Too many family members.");
                list.Add(value);
            }
            else ignored++;
        }
        if(!head||!trailer||version is not ("5.5" or "5.5.1" or "7.0" or "7.0.0")||
            (version.StartsWith("5.")?charset!="UTF-8":charset.Length>0&&charset!="UTF-8"))
            throw new InvalidDataException("Unsupported or incomplete UTF-8 GEDCOM.");
        var personIds=people.Select(p=>p.Id).ToHashSet(StringComparer.Ordinal);
        if(families.SelectMany(f=>f.Parents.Concat(f.Children)).Any(x=>!personIds.Contains(x)))
            throw new InvalidDataException("Dangling family reference.");
        // Reject cycles rather than invent a tree or recurse into invalid ancestry.
        var outgoing=personIds.ToDictionary(x=>x,_=>new HashSet<string>(StringComparer.Ordinal),StringComparer.Ordinal);
        var incoming=personIds.ToDictionary(x=>x,_=>0,StringComparer.Ordinal);
        foreach(var f in families)
            foreach(var p in f.Parents)
                foreach(var c in f.Children)
                    if(outgoing[p].Add(c))incoming[c]++;
        var queue=new Queue<string>(incoming.Where(x=>x.Value==0).Select(x=>x.Key));
        int visited=0;
        while(queue.TryDequeue(out var current))
        {
            visited++;
            foreach(var c in outgoing[current])if(--incoming[c]==0)queue.Enqueue(c);
        }
        if(visited!=people.Count)throw new InvalidDataException("Cyclic ancestry.");
        var identityBytes=Encoding.UTF8.GetBytes(text);
        try
        {
            return new(people.AsReadOnly(),families.AsReadOnly(),ignored)
                {SourceFingerprint=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(identityBytes))};
        }
        finally{System.Security.Cryptography.CryptographicOperations.ZeroMemory(identityBytes);}
    }
}
