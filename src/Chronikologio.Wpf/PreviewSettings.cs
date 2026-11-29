using System.IO;
using System.Text.Json;
using Chronikologio.Core;

namespace Chronikologio.Wpf;

// Preview settings deliberately do not overwrite the production WinForms file.
internal sealed class PreviewSettings
{
    public string Language{get;set;}="el";
    public string Region{get;set;}="gr";
    public string Theme{get;set;}="heritage-dark";
    public bool Motion{get;set;}
    public bool ShowImages{get;set;}=true;
    public static string DefaultPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Chronikologio","WpfPreview","settings.json");
    public static readonly string[] Themes=["dark","light","midnight","forest","dawn","contrast","heritage-dark","heritage-light"];
    public static PreviewSettings Load(string path)
    {
        try
        {
            using var stream=File.OpenRead(path);
            if(stream.Length>65536)return new();
            var s=JsonSerializer.Deserialize<PreviewSettings>(stream)??new();
            if(s.Language is not ("el" or "en"))s.Language="el";
            if(!DayStore.Regions.Contains(s.Region))s.Region="gr";
            if(!Themes.Contains(s.Theme))s.Theme="dark";
            return s;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException){return new();}
    }
    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {JsonSerializer.Serialize(stream,this);stream.Flush(true);}
            File.Move(tmp,path,true);
        }
        finally{try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
