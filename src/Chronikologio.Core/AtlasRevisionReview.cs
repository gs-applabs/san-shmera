using System.Reflection;
using System.Text.Json;

namespace Chronikologio.Core;

/// <summary>Factual metadata projected from the retained Pleiades review, never a replacement catalogue.</summary>
public sealed class AtlasRevisionReview
{
    public sealed record Row(string Id,string Uri,string OldTitle,string NewTitle,double[]? OldPoint,double[]? NewPoint,double? DistanceKm,string[] Fields,string Status,bool ReplacementApproved)
    {
        public string Label => $"{OldTitle} · {Id}";
        public bool PointChanged => OldPoint is null ? NewPoint is not null : NewPoint is null || !OldPoint.SequenceEqual(NewPoint);
    }
    public sealed record Snapshot(int SchemaVersion,string Purpose,string Source,string RecordsSha256,string OldSha256,string NewSha256,string License,string Attribution,string Citation,bool ReplacementApproved,bool PublicReleaseApproved,Row[] Rows);
    public const string EvidenceSha256="8b34707fcfafa9dd94888cb9cb73491c8f9ba9c7450d5a3db8f76a3fbd02ecb2";
    public const string BaselineSha256="6fff6c7643fa3e0fd5ec24ae6d9755150f154bea9610d343a04ad21bdf7e5474";
    private static bool ValidPoint(double[]? p)=>p is null||p.Length==2&&double.IsFinite(p[0])&&double.IsFinite(p[1])&&Math.Abs(p[0])<=90&&Math.Abs(p[1])<=180;
    public static Snapshot Load()
    {
        using var s=typeof(AtlasRevisionReview).Assembly.GetManifestResourceStream("Chronikologio.AtlasReviewMetadata")??throw new InvalidDataException("Review metadata missing.");
        if(s.Length>128*1024)throw new InvalidDataException("Review metadata too large.");
        var result=JsonSerializer.Deserialize<Snapshot>(s,new JsonSerializerOptions{PropertyNameCaseInsensitive=true,MaxDepth=12})??throw new InvalidDataException("Review metadata missing.");
        if(result.SchemaVersion!=1||result.Purpose!="review-only"||result.ReplacementApproved||result.PublicReleaseApproved||result.RecordsSha256!=EvidenceSha256||result.OldSha256!=BaselineSha256||
           result.Rows is null||result.Rows.Length!=31||result.Rows.Select(r=>r.Id).Distinct(StringComparer.Ordinal).Count()!=31)
            throw new InvalidDataException("Unexpected review identity.");
        foreach(var r in result.Rows)
            if(r.ReplacementApproved||string.IsNullOrWhiteSpace(r.Id)||r.Uri!="https://pleiades.stoa.org/places/"+r.Id||
               !ValidPoint(r.OldPoint)||!ValidPoint(r.NewPoint)||r.Fields is null||r.Fields.Length==0||
               (r.DistanceKm is double km&&(!double.IsFinite(km)||km<0)))
                throw new InvalidDataException("Invalid revision metadata.");
        return result;
    }
}
