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
    public bool ReadingMode{get;set;}
    public int ReadingFontSize{get;set;}=14;
    public bool NavigationVisible{get;set;}=true;
    public bool PersonalStartupReminder{get;set;}
    public bool DailyPersonalReminder{get;set;}
    public bool ArchivePersonalReminder{get;set;}
    public bool AutomaticPublicFeed{get;set;}
    public bool StartupUpdateCheck{get;set;}
    public bool WelcomeSeen{get;set;}
    public string IntroMode{get;set;}="never";
    public bool IntroAttempted{get;set;}
    internal bool ShouldShowIntro=>IntroMode=="always"||IntroMode=="once"&&!IntroAttempted;
    internal static string IntroModeForIndex(int index)=>index switch{1=>"once",2=>"always",_=>"never"};
    internal static int IntroIndex(string? mode)=>mode switch{"once"=>1,"always"=>2,_=>0};
    public double Width{get;set;}=1280;
    public double Height{get;set;}=820;
    public bool Maximized{get;set;}
    public string AstronomySite{get;set;}="auto";
    public static string DefaultPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Chronikologio","WpfPreview","settings.json");
    public static readonly string[] Themes=["dark","light","midnight","forest","dawn","contrast","heritage-dark","heritage-light","system"];
    internal static int LanguageIndex(string? setting)=>setting switch{"en"=>1,"auto"=>2,_=>0};
    internal static string LanguageSetting(int index)=>index switch{1=>"en",2=>"auto",_=>"el"};
    public static PreviewSettings LoadOrMigrate(string path,string legacyPath)
    {
        if(File.Exists(path))return Load(path);
        var result=new PreviewSettings();
        try
        {
            using var stream=File.OpenRead(legacyPath);
            if(stream.Length>65536)return result;
            using var json=JsonDocument.Parse(stream);
            var root=json.RootElement;
            if(root.ValueKind!=JsonValueKind.Object)return result;
            string? Read(string key)=>root.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString():null;
            var region=Read("Region");if(region is "gr" or "cy")result.Region=region;
            var lang=Read("Language");if(lang is "auto" or "el" or "en")result.Language=lang;
            var site=Read("AstronomySite");if(site is not null&&(site=="auto"||SkyCalendar.Sites.Any(x=>x.Id==site)))result.AstronomySite=site;
            var theme=Read("Theme");if(theme is "light" or "dark")result.Theme="heritage-"+theme;else if(theme is not null&&Themes.Contains(theme))result.Theme=theme;
            if(root.TryGetProperty("Animations",out var a)&&a.ValueKind is JsonValueKind.True or JsonValueKind.False)result.Motion=a.GetBoolean();
            if(root.TryGetProperty("PersonalStartupReminder",out var reminder)&&reminder.ValueKind is JsonValueKind.True or JsonValueKind.False)result.PersonalStartupReminder=reminder.GetBoolean();
            if(root.TryGetProperty("Width",out var width)&&width.ValueKind==JsonValueKind.Number&&width.TryGetDouble(out var w)&&double.IsFinite(w))result.Width=Math.Clamp(w,850,4000);
            if(root.TryGetProperty("Height",out var height)&&height.ValueKind==JsonValueKind.Number&&height.TryGetDouble(out var h)&&double.IsFinite(h))result.Height=Math.Clamp(h,620,3000);
            if(root.TryGetProperty("Maximized",out var max)&&max.ValueKind is JsonValueKind.True or JsonValueKind.False)result.Maximized=max.GetBoolean();
            result.Save(path);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException){}
        return result;
    }
    public static PreviewSettings Load(string path)
    {
        try
        {
            using var stream=File.OpenRead(path);
            if(stream.Length>65536)return new();
            var s=JsonSerializer.Deserialize<PreviewSettings>(stream)??new();
            s.IntroMode=IntroModeForIndex(IntroIndex(s.IntroMode));
            if(s.Language is not ("auto" or "el" or "en"))s.Language="el";
            if(!DayStore.Regions.Contains(s.Region))s.Region="gr";
            if(!Themes.Contains(s.Theme))s.Theme="heritage-dark";
            if(s.AstronomySite!="auto"&&!SkyCalendar.Sites.Any(x=>x.Id==s.AstronomySite))s.AstronomySite="auto";
            s.Width=double.IsFinite(s.Width)?Math.Clamp(s.Width,850,4000):1280;
            s.Height=double.IsFinite(s.Height)?Math.Clamp(s.Height,620,3000):820;
            s.ReadingFontSize=s.ReadingFontSize is 14 or 17 or 20? s.ReadingFontSize:14;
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
