using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Chronikologio.Wpf;

// Optional introduction offered on the last page of setup ("--installer-intro <language>"), as in Opsis;
// the native player follows the one in GearWin. It loads no library or settings and has no network access.
// Skippable (button / Esc), gone after 22 s at the latest, and no failure here can block the setup.
internal sealed class IntroWindow:Window
{
    // Process exit codes, so a setup test can tell real playback from a fallback.
    internal const int Played=0,PosterFallback=3,Rejected=4;
    internal const string VideoSha256="00b9708964c7caa540edce7b9ed223f0101d083772292fd47140984b033f3d29";
    internal static string Folder=>Path.Combine(AppContext.BaseDirectory,"Assets","intro");
    private readonly DispatcherTimer _deadline=new(){Interval=TimeSpan.FromSeconds(22)};
    private readonly DispatcherTimer _fallback=new(){Interval=TimeSpan.FromSeconds(5)};
    private readonly Grid _root;
    private readonly Image _poster=new(){Stretch=Stretch.Uniform};
    // Created only after the still is on screen: without Windows Media Player (N editions) a MediaElement fails at once.
    private MediaElement? _media;
    private FileStream? _videoLock;
    private bool _closed,_posterOnly,_started;
    private readonly StackPanel _audio=new(){Orientation=Orientation.Horizontal,Visibility=Visibility.Collapsed,Background=SystemColors.WindowBrush};
    private readonly CheckBox _mute=new();
    private readonly Slider _volume=new(){Minimum=0,Maximum=1,Value=.72,Width=90,VerticalAlignment=VerticalAlignment.Center};
    internal static double EffectiveVolume(double value,bool muted)=>muted||!double.IsFinite(value)?0:Math.Clamp(value,0,1);
    private void ApplyAudio(){if(_media is not null){_media.Volume=EffectiveVolume(_volume.Value,_mute.IsChecked==true);}}

    private readonly bool _reportProcessExit;
    private void ReportOutcome(int result){if(_reportProcessExit)Environment.ExitCode=result;}
    internal IntroWindow(string? language,bool reportProcessExit=true)
    {
        _reportProcessExit=reportProcessExit;
        Title=(language=="greek"?"Χρονικολόγιο":"Chronikologio")+" · GS App Labs";
        WindowStartupLocation=WindowStartupLocation.CenterScreen;Topmost=true;ResizeMode=ResizeMode.NoResize;
        SizeToContent=SizeToContent.WidthAndHeight;Background=new SolidColorBrush(Color.FromRgb(5,8,19));
        var area=SystemParameters.WorkArea;
        double width=Math.Max(1,Math.Min(1280,Math.Min(area.Width-48,(area.Height-80)*16/9)));
        _root=new Grid{Width=width,Height=width*9/16};
        _root.Children.Add(_poster);
        var skip=new Button{Content=(language=="greek"?"Παράλειψη":"Skip")+" ⏵",HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,
            Margin=new Thickness(0,_root.Height*.03,width*.02,0),Padding=new Thickness(14,7,14,7),FontSize=14,Cursor=Cursors.Hand,
            Background=new SolidColorBrush(Color.FromRgb(0x10,0x1B,0x30)),Foreground=new SolidColorBrush(Color.FromRgb(0xEE,0xF6,0xFF)),BorderBrush=new SolidColorBrush(Color.FromRgb(0x79,0x96,0xB6))};
        skip.Click+=(_,_)=>Finish();
        _mute.Content=language=="greek"?"Σίγαση":"Mute";
        System.Windows.Automation.AutomationProperties.SetName(_volume,language=="greek"?"Ένταση":"Volume");
        _audio.HorizontalAlignment=HorizontalAlignment.Left;_audio.VerticalAlignment=VerticalAlignment.Top;
        _audio.Margin=new Thickness(8);_audio.Children.Add(_mute);_audio.Children.Add(_volume);
        _mute.Checked+=(_,_)=>ApplyAudio();_mute.Unchecked+=(_,_)=>ApplyAudio();
        _volume.ValueChanged+=(_,_)=>ApplyAudio();
        _root.Children.Add(_audio);
        _root.Children.Add(skip);
        Content=_root;
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;Finish();}};
        _deadline.Tick+=(_,_)=>Finish();
        _fallback.Tick+=(_,_)=>{_fallback.Stop();if(_posterOnly)Finish();else ShowPosterOnly();};
        ContentRendered+=async (_,_)=>{if(_started)return;_started=true;Activate();skip.Focus();await StartAsync();};
        Closed+=(_,_)=>{_closed=true;_deadline.Stop();_fallback.Stop();_media?.Close();_videoLock?.Dispose();_videoLock=null;};
    }

    internal static void RunAudioSmoke()
    {
        if(EffectiveVolume(.72,false)!=.72||EffectiveVolume(.72,true)!=0||
           EffectiveVolume(-1,false)!=0||EffectiveVolume(2,false)!=1||
           EffectiveVolume(double.NaN,false)!=0||EffectiveVolume(double.PositiveInfinity,false)!=0)
            throw new InvalidOperationException("Intro audio bounds failed.");
        foreach(var language in new[]{"greek","english"})
        {
            var intro=new IntroWindow(language);
            try
            {
                if(intro._audio.Visibility!=Visibility.Collapsed||intro._volume.Value!=.72||
                   System.Windows.Automation.AutomationProperties.GetName(intro._volume)!=(language=="greek"?"Ένταση":"Volume"))
                    throw new InvalidOperationException("Intro audio controls failed.");
                intro._media=new MediaElement{LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Close};
                intro._volume.Value=.4;
                if(intro._media.Volume!=.4)throw new InvalidOperationException("Intro volume change failed.");
                intro._mute.IsChecked=true;
                if(intro._media.Volume!=0)throw new InvalidOperationException("Intro mute failed.");
                intro._volume.Value=.8;intro._mute.IsChecked=false;
                if(intro._media.Volume!=.8)throw new InvalidOperationException("Intro mute restore failed.");
            }
            finally{intro.Close();}
        }
    }

    private void Finish()
    {
        if(_closed)return;
        _closed=true;
        Dispatcher.BeginInvoke(Close);
    }

    private void ShowPosterOnly()
    {
        if(_closed||_posterOnly)return;
        _posterOnly=true;ReportOutcome(PosterFallback);_fallback.Stop();_audio.Visibility=Visibility.Collapsed;
        if(_media is not null){_media.Close();_media.Visibility=Visibility.Collapsed;}
        if(_poster.Source is null){Finish();return;}
        _fallback.Interval=TimeSpan.FromSeconds(3);_fallback.Start();
    }

    private async Task StartAsync()
    {
        if(_closed)return;
        _deadline.Start();
        try
        {
            var poster=new BitmapImage();
            poster.BeginInit();poster.CacheOption=BitmapCacheOption.OnLoad;poster.UriSource=new Uri(Path.Combine(Folder,"poster-clean.png"));poster.DecodePixelWidth=1280;poster.EndInit();
            _poster.Source=poster;
            if((!SystemParameters.ClientAreaAnimation||SystemParameters.HighContrast)){ShowPosterOnly();return;}
            var video=Path.Combine(Folder,"intro.mp4");
            // Verified and played through the same locked file: only the approved bytes reach the decoder.
            var file=new FileStream(video,FileMode.Open,FileAccess.Read,FileShare.Read);
            _videoLock=file;
            if(file.Length>16*1024*1024){ReportOutcome(Rejected);Finish();return;}
            var hash=await Task.Run(()=>Convert.ToHexString(SHA256.HashData(file)));
            if(_closed)return;
            if(!hash.Equals(VideoSha256,StringComparison.OrdinalIgnoreCase)){ReportOutcome(Rejected);Finish();return;}
            // Reduced motion: the still only.
            if((!SystemParameters.ClientAreaAnimation||SystemParameters.HighContrast)){ShowPosterOnly();return;}
            _fallback.Start(); // bounds the start of the decoder, not the playback
            var media=new MediaElement{LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Close,Stretch=Stretch.Uniform,Volume=.72,Opacity=0};
            _media=media;ApplyAudio();
            media.MediaOpened+=(_,_)=>{if(!_closed&&!_posterOnly){ReportOutcome(Played);_fallback.Stop();media.Opacity=1;_audio.Visibility=Visibility.Visible;}};
            media.MediaEnded+=(_,_)=>Finish();
            media.MediaFailed+=(_,_)=>ShowPosterOnly();
            _root.Children.Insert(1,media); // under the skip button
            media.Source=new Uri(video,UriKind.Absolute);
            media.Play();
        }
        catch(Exception){ShowPosterOnly();}
    }
}
