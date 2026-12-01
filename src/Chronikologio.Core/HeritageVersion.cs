using System.Globalization;
using System.Text.RegularExpressions;

namespace Chronikologio.Core;

// Strict supported Heritage tags: three numeric components, optional alpha/beta/rc sequence.
internal readonly record struct HeritageVersion(Version Number,int Stage,int Sequence):IComparable<HeritageVersion>
{
    internal static bool TryParse(string? tag,out HeritageVersion version)
    {
        version=default;
        if(string.IsNullOrEmpty(tag)||tag.Length>80)return false;
        var match=Regex.Match(tag,@"\A[vV]?(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(?:-(alpha|beta|rc)\.([1-9][0-9]*))?\z",RegexOptions.CultureInvariant);
        if(!match.Success||!int.TryParse(match.Groups[1].Value,NumberStyles.None,CultureInfo.InvariantCulture,out var major)||!int.TryParse(match.Groups[2].Value,NumberStyles.None,CultureInfo.InvariantCulture,out var minor)||!int.TryParse(match.Groups[3].Value,NumberStyles.None,CultureInfo.InvariantCulture,out var build))return false;
        int stage=match.Groups[4].Value switch{"alpha"=>0,"beta"=>1,"rc"=>2,_=>3};
        int sequence=0;
        if(stage!=3&&!int.TryParse(match.Groups[5].Value,NumberStyles.None,CultureInfo.InvariantCulture,out sequence))return false;
        version=new(new Version(major,minor,build),stage,sequence);return true;
    }
    public int CompareTo(HeritageVersion other)
    {
        int n=Number.CompareTo(other.Number);if(n!=0)return n;
        n=Stage.CompareTo(other.Stage);return n!=0?n:Sequence.CompareTo(other.Sequence);
    }
}
