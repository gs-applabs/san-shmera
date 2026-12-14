using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Chronikologio.Ics;

/// <summary>Edits only the selected master VEVENT RRULE, preserving all other source text.
/// Final evaluation is mandatory before the archive accepts the candidate.</summary>
public static class IcsRuleEditor
{
    public static IReadOnlyList<string> Fields {get;}=Array.AsReadOnly(new[]{"FREQ","INTERVAL","COUNT","UNTIL","WKST","BYDAY","BYMONTHDAY","BYMONTH","BYSETPOS","BYWEEKNO","BYYEARDAY","BYHOUR","BYMINUTE","BYSECOND"});
    public static IReadOnlyList<string> Frequencies {get;}=Array.AsReadOnly(new[]{"DAILY","WEEKLY","MONTHLY","YEARLY","HOURLY","MINUTELY","SECONDLY"});
    public sealed record Target(string Uid,string Summary,string Rule,int Offset,int Length,string Newline)
    {
        public string Label=>(Summary.Length==0?Uid:Summary)+" · "+(Rule.Length==0?"—":Rule);
    }
    private sealed record Line(int Offset,int Length,string Text,string Newline);
    private static IEnumerable<Line> LogicalLines(string source)
    {
        Line? current=null;
        foreach(Match match in Regex.Matches(source,@"[^\r\n]*(?:\r\n|\r|\n|$)"))
        {
            if(match.Length==0)continue;
            string physical=match.Value,body=physical.TrimEnd('\r','\n'),newline=physical[body.Length..];
            if(body.StartsWith(' ')||body.StartsWith('\t'))
            {
                if(current is null)throw new InvalidDataException("Invalid folded line.");
                current=current with {Length=current.Length+match.Length,Text=current.Text+body[1..],Newline=newline};
            }
            else
            {
                if(current is not null)yield return current;
                current=new(match.Index,match.Length,body,newline);
            }
        }
        if(current is not null)yield return current;
    }
    public static IReadOnlyList<Target> Find(string source)
    {
        AdvancedIcsImport.ValidateOriginal(source);
        var targets=new List<Target>();bool inside=false,detached=false;
        string uid="",summary="";Line? rule=null;
        foreach(var line in LogicalLines(source))
        {
            if(line.Text.Equals("BEGIN:VEVENT",StringComparison.OrdinalIgnoreCase))
            {inside=true;detached=false;uid=summary="";rule=null;continue;}
            if(!inside)continue;
            if(line.Text.Equals("END:VEVENT",StringComparison.OrdinalIgnoreCase))
            {
                if(!detached)
                    targets.Add(rule is null?new(uid,summary,"",line.Offset,0,line.Newline.Length==0?"\r\n":line.Newline):
                        new(uid,summary,rule.Text[6..],rule.Offset,rule.Length,rule.Newline));
                inside=false;continue;
            }
            int colon=line.Text.IndexOf(':');if(colon<=0)continue;
            var header=line.Text[..colon];var key=header.Split(';')[0].ToUpperInvariant();var value=line.Text[(colon+1)..];
            if(key=="UID")uid=value;
            else if(key=="SUMMARY")summary=value;
            else if(key=="RECURRENCE-ID")detached=true;
            else if(key=="RRULE")
            {if(!header.Equals("RRULE",StringComparison.OrdinalIgnoreCase)||rule is not null)throw new InvalidDataException("Unsupported RRULE header.");rule=line;}
        }
        return targets;
    }
    public static IReadOnlyDictionary<string,string> ReadFields(string rule)
    {
        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        if(rule.Length==0)return result;
        foreach(var f in rule.ToUpperInvariant().Split(';'))
        {
            var p=f.Split('=',2);
            if(p.Length!=2||!Fields.Contains(p[0])||p[1].Length==0||!result.TryAdd(p[0],p[1]))throw new InvalidDataException("Unsupported rule field.");
        }
        return result;
    }
    public static string Compose(IReadOnlyDictionary<string,string> input)
    {
        var values=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var (key,raw) in input)
        {
            if(!Fields.Contains(key))throw new InvalidDataException("Unknown rule field.");
            var value=raw.Trim().ToUpperInvariant();
            if(value.Length==0)continue;
            if(value.Length>200||value.Any(c=>!char.IsAsciiLetterOrDigit(c)&&c is not (',' or '+' or '-')))throw new InvalidDataException("Invalid rule field: "+key);
            values.Add(key,value);
        }
        if(values.Count==0)return "";
        if(!values.TryGetValue("FREQ",out var freq)||!Frequencies.Contains(freq))throw new InvalidDataException("Select recurrence frequency.");
        if(values.ContainsKey("COUNT")&&values.ContainsKey("UNTIL"))throw new InvalidDataException("COUNT and UNTIL are mutually exclusive.");
        if(values.TryGetValue("WKST",out var wkst)&&!Regex.IsMatch(wkst,"^(MO|TU|WE|TH|FR|SA|SU)$"))throw new InvalidDataException("Invalid WKST.");
        if(values.TryGetValue("UNTIL",out var until)&&!DateTime.TryParseExact(until,new[]{"yyyyMMdd","yyyyMMdd'T'HHmmss","yyyyMMdd'T'HHmmss'Z'"},CultureInfo.InvariantCulture,DateTimeStyles.None,out _))throw new InvalidDataException("Invalid UNTIL.");
        if(values.TryGetValue("BYDAY",out var days))
        {
            var tokens=days.Split(',');
            if(tokens.Distinct().Count()!=tokens.Length||tokens.Any(d=>!Regex.IsMatch(d,@"^(?:[+-]?(?:[1-9]|[1-4][0-9]|5[0-3]))?(MO|TU|WE|TH|FR|SA|SU)$")))throw new InvalidDataException("Invalid BYDAY.");
        }
        var bounds=new Dictionary<string,(int Min,int Max,bool NoZero,bool Single)>{
            ["INTERVAL"]=(1,10000,true,true),["COUNT"]=(1,AdvancedIcsImport.MaxScan,true,true),
            ["BYMONTHDAY"]=(-31,31,true,false),["BYMONTH"]=(1,12,true,false),["BYSETPOS"]=(-366,366,true,false),
            ["BYWEEKNO"]=(-53,53,true,false),["BYYEARDAY"]=(-366,366,true,false),["BYHOUR"]=(0,23,false,false),
            ["BYMINUTE"]=(0,59,false,false),["BYSECOND"]=(0,59,false,false)};
        foreach(var (key,b) in bounds)
        {
            if(!values.TryGetValue(key,out var value))continue;
            var tokens=value.Split(',');var numbers=new HashSet<int>();
            if(b.Single&&tokens.Length!=1)throw new InvalidDataException("Invalid "+key);
            foreach(var token in tokens)
                if(!int.TryParse(token,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var number)||number<b.Min||number>b.Max||b.NoZero&&number==0||!numbers.Add(number))
                    throw new InvalidDataException("Invalid "+key);
        }
        var rule=string.Join(";",Fields.Where(values.ContainsKey).Select(k=>k+"="+values[k]));
        if(rule.Length>1024)throw new InvalidDataException("Rule too long.");
        return rule;
    }
    public static string Replace(string source,Target target,IReadOnlyDictionary<string,string> fields)
    {
        if(!Find(source).Contains(target))throw new InvalidOperationException("The selected source rule changed.");
        var rule=Compose(fields);
        var oldFields=ReadFields(target.Rule);var newFields=ReadFields(rule);
        if(oldFields.Count==newFields.Count&&oldFields.All(p=>newFields.TryGetValue(p.Key,out var value)&&value==p.Value))return source;
        var replacement=new StringBuilder();
        if(rule.Length>0)
        {
            var line="RRULE:"+rule;int offset=0;
            while(offset<line.Length)
            {
                if(offset>0)replacement.Append(' ');
                int count=Math.Min(offset==0?75:74,line.Length-offset);
                replacement.Append(line,offset,count).Append(target.Newline.Length==0?"\r\n":target.Newline);
                offset+=count;
            }
        }
        var candidate=source[..target.Offset]+replacement.ToString()+source[(target.Offset+target.Length)..];
        AdvancedIcsImport.ValidateOriginal(candidate);
        return candidate;
    }

    public sealed record ExceptionTarget(string Uid,string RecurrenceId,string Summary,string Start,string End,string Status,
        bool HasStart,bool HasEnd,int ComponentOffset,string SourceHash)
    {
        public string Label=>Uid+" · "+RecurrenceId+" · "+Summary;
    }
    private static string SourceHash(string source)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(source)));
    private static (string Header,string Value) Property(Line line)
    {
        int colon=line.Text.IndexOf(':');
        return colon<=0?("",""):(line.Text[..colon],line.Text[(colon+1)..]);
    }
    private static IEnumerable<List<Line>> Components(string source)
    {
        List<Line>? rows=null;
        foreach(var line in LogicalLines(source))
        {
            if(line.Text.Equals("BEGIN:VEVENT",StringComparison.OrdinalIgnoreCase))rows=new(){line};
            else if(rows is not null)
            {
                rows.Add(line);
                if(line.Text.Equals("END:VEVENT",StringComparison.OrdinalIgnoreCase)){yield return rows;rows=null;}
            }
        }
    }
    private static string PropertyKey(Line line)=>Property(line).Header.Split(';')[0].ToUpperInvariant();
    public static IReadOnlyList<ExceptionTarget> FindExceptions(string source)
    {
        AdvancedIcsImport.ValidateOriginal(source);
        var hash=SourceHash(source);
        var result=new List<ExceptionTarget>();
        foreach(var rows in Components(source))
        {
            Line? Get(string key)=>rows.SingleOrDefault(l=>PropertyKey(l)==key);
            string Value(string key)=>Get(key) is { } line?Property(line).Value:"";
            var rid=Get("RECURRENCE-ID");
            if(rid is null)continue;
            result.Add(new(Value("UID"),rid.Text,Value("SUMMARY"),Value("DTSTART"),Value("DTEND"),Value("STATUS"),
                Get("DTSTART") is not null,Get("DTEND") is not null,rows[0].Offset,hash));
        }
        return result.AsReadOnly();
    }
    public static string ReplaceException(string source,ExceptionTarget target,string start,string end,string status)
    {
        if(!FindExceptions(source).Contains(target))throw new InvalidOperationException("The selected exception source changed.");
        if(status is not ("" or "CONFIRMED" or "TENTATIVE" or "CANCELLED"))throw new InvalidDataException("Invalid exception status.");
        var rows=Components(source).Single(x=>x[0].Offset==target.ComponentOffset);
        var edits=new List<(int Offset,int Length,string Text)>();
        void Update(string key,string previous,string value,bool existing,bool isDate)
        {
            if(previous==value)return;
            var line=rows.SingleOrDefault(l=>PropertyKey(l)==key);
            if(isDate)
            {
                // Preserve VALUE/TZID and the timestamp kind; no new endpoint property.
                if(!existing||line is null||value.Length!=previous.Length||
                    !DateTime.TryParseExact(value,new[]{"yyyyMMdd","yyyyMMdd'T'HHmmss","yyyyMMdd'T'HHmmss'Z'"},CultureInfo.InvariantCulture,DateTimeStyles.None,out _)||
                    previous.EndsWith('Z')!=value.EndsWith('Z'))throw new InvalidDataException("Invalid or incompatible exception timestamp.");
            }
            if(line is not null)
            {
                var nl=line.Newline.Length==0?"\r\n":line.Newline;
                edits.Add((line.Offset,line.Length,value.Length==0?"":Property(line).Header+":"+value+nl));
            }
            else if(value.Length!=0)
            {
                var last=rows[^1];var nl=last.Newline.Length==0?"\r\n":last.Newline;
                edits.Add((last.Offset,0,key+":"+value+nl));
            }
        }
        Update("DTSTART",target.Start,start,target.HasStart,true);
        Update("DTEND",target.End,end,target.HasEnd,true);
        Update("STATUS",target.Status,status,true,false);
        var candidate=source;
        foreach(var edit in edits.OrderByDescending(e=>e.Offset))
            candidate=candidate[..edit.Offset]+edit.Text+candidate[(edit.Offset+edit.Length)..];
        AdvancedIcsImport.ValidateOriginal(candidate);
        return candidate;
    }

    public sealed record ExceptionMaster(string Uid,string Summary,string Start,string End,bool HasEnd,
        int ComponentOffset,string SourceHash)
    {
        public string Label=>(Summary.Length==0?Uid:Summary)+" · "+Start;
    }
    public static IReadOnlyList<ExceptionMaster> FindExceptionMasters(string source)
    {
        AdvancedIcsImport.ValidateOriginal(source);
        var hash=SourceHash(source);
        var result=new List<ExceptionMaster>();
        foreach(var rows in Components(source))
        {
            Line? Get(string key)=>rows.SingleOrDefault(l=>PropertyKey(l)==key);
            string Value(string key)=>Get(key) is { } line?Property(line).Value:"";
            if(Get("RECURRENCE-ID") is not null||Value("STATUS").Equals("CANCELLED",StringComparison.OrdinalIgnoreCase)||
                !rows.Any(l=>PropertyKey(l) is "RRULE" or "RDATE")||Get("DTSTART") is not { } start)continue;
            result.Add(new(Value("UID"),Value("SUMMARY"),Property(start).Value,Value("DTEND"),
                Get("DTEND") is not null,rows[0].Offset,hash));
        }
        return result.AsReadOnly();
    }
    private static void ValidateStampLike(string original,string value)
    {
        if(value.Length!=original.Length||original.EndsWith('Z')!=value.EndsWith('Z')||
           !DateTime.TryParseExact(value,new[]{"yyyyMMdd","yyyyMMdd'T'HHmmss","yyyyMMdd'T'HHmmss'Z'"},
             CultureInfo.InvariantCulture,DateTimeStyles.None,out _))
            throw new InvalidDataException("Invalid or incompatible occurrence timestamp.");
    }
    public static string AddException(string source,ExceptionMaster master,string recurrenceId,string start,string end,
        string status,bool future,DateTime utcNow,DateOnly from,DateOnly through)
    {
        if(!FindExceptionMasters(source).Contains(master))throw new InvalidOperationException("The selected series changed.");
        if(status is not ("" or "CONFIRMED" or "TENTATIVE" or "CANCELLED")||utcNow.Kind!=DateTimeKind.Utc)
            throw new InvalidDataException("Invalid status or timestamp.");
        ValidateStampLike(master.Start,recurrenceId);ValidateStampLike(master.Start,start);
        if(master.HasEnd)ValidateStampLike(master.End,end);
        else if(end.Length!=0)throw new InvalidDataException("The master has no explicit DTEND; its duration is inherited.");
        var rows=Components(source).Single(x=>x[0].Offset==master.ComponentOffset);
        var startLine=rows.Single(x=>PropertyKey(x)=="DTSTART");
        var startHeader=Property(startLine).Header;
        // Preserve the original value kind and TZID, including DATE and floating values.
        if(!Regex.IsMatch(startHeader,@"^DTSTART(?:;(?:VALUE=DATE(?:-TIME)?|TZID=[A-Za-z0-9_+/-]{1,128}))*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
            throw new InvalidDataException("Unsupported DTSTART parameters for graphical exception creation.");
        var recurrenceHeader="RECURRENCE-ID"+startHeader[7..]+(future?";RANGE=THISANDFUTURE":"");
        var nl=rows[0].Newline.Length==0?"\r\n":rows[0].Newline;
        var block=new StringBuilder("BEGIN:VEVENT"+nl);
        foreach(var row in rows.Skip(1).SkipLast(1))
        {
            var key=PropertyKey(row);
            if(key is "RRULE" or "RDATE" or "EXDATE" or "RECURRENCE-ID" or "STATUS" or "DTSTAMP")continue;
            if(key=="DTSTART")
            {
                block.Append(recurrenceHeader).Append(':').Append(recurrenceId).Append(nl);
                block.Append(Property(row).Header).Append(':').Append(start).Append(nl);
            }
            else if(key=="DTEND")block.Append(Property(row).Header).Append(':').Append(end).Append(nl);
            else block.Append(source,row.Offset,row.Length);
        }
        block.Append("DTSTAMP:").Append(utcNow.ToString("yyyyMMdd'T'HHmmss'Z'",CultureInfo.InvariantCulture)).Append(nl);
        if(status.Length!=0)block.Append("STATUS:").Append(status).Append(nl);
        block.Append("END:VEVENT").Append(nl);
        var last=rows[^1];int offset=last.Offset+last.Length;
        var candidate=source[..offset]+block+source[offset..];
        // The same bounded evaluator checks actual recurrence membership, duplicate
        // identities, endpoint consistency, and range semantics before returning.
        AdvancedIcsImport.Parse(candidate,from,through);
        return candidate;
    }
}
