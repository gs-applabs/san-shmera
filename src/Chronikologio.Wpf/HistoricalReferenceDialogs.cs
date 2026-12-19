// Ported from HELLENIKA R4.1 historical reference source; no corpus copied.
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Chronikologio.Wpf;

internal static class HistoricalReferenceText
{
public static string Normalize(string value)
    {
        var result=new StringBuilder();
        foreach(char c in value.Normalize(NormalizationForm.FormD))
            if(CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)
                result.Append(char.ToLowerInvariant(c)=='ς'?'σ':char.ToLowerInvariant(c));
        return result.ToString().Normalize(NormalizationForm.FormC).Trim();
    }
}

internal static class App15HistoricalLexicon
{
    internal const string Revision="1c34cdf756c63cf37db61bd366d733431dbd7aa0";
    internal const string Relative="CTS_XML_TEI/perseus/pdllex/grc/lsj/grc.lsj.perseus-eng1.xml";
    internal const string Source="https://github.com/PerseusDL/lexica/blob/"+Revision+"/"+Relative;
    internal const string Credit="H. G. Liddell, R. Scott, H. S. Jones, A Greek-English Lexicon; digitization: Perseus Digital Library (https://www.perseus.tufts.edu/), CC BY-SA 4.0 (https://creativecommons.org/licenses/by-sa/4.0/). Unmodified source file: "+Source;
    private const long Bytes=42924010;
    private const string Blob="2a45ce96571431757e6c1ff1ec28e40543d53afd";
    private static readonly SemaphoreSlim Gate=new(1,1);
    internal static string FilePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Chronikologio-HistoricalReference","Lexicon",Revision+".xml");
    internal static bool Available=>File.Exists(FilePath)&&new FileInfo(FilePath).Length==Bytes;
    internal sealed record Entry(string Headword,string Definition)
    {
        public string Caption=>Headword+" · "+(Definition.Length>180?Definition[..180]+"…":Definition);
    }
    internal sealed record Result(Entry[] Entries,int Total);
    private static async Task Validate(Stream stream,CancellationToken token)
    {
        stream.Position=0;
        if(stream.Length!=Bytes)throw new InvalidDataException("Μη αναμενόμενο μέγεθος λεξικού.");
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        // Git blob identity, not a standalone security signature.
        hash.AppendData(Encoding.ASCII.GetBytes("blob "+Bytes.ToString(System.Globalization.CultureInfo.InvariantCulture)+"\0"));
        byte[] buffer=new byte[65536];int read;
        while((read=await stream.ReadAsync(buffer.AsMemory(),token))!=0)hash.AppendData(buffer,0,read);
        if(!Convert.ToHexString(hash.GetHashAndReset()).Equals(Blob,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Το αρχείο δεν αντιστοιχεί στο συγκεκριμένο Git blob του Perseus.");
        stream.Position=0;
    }
    internal static async Task InstallAsync(string? localFile,IProgress<long>? progress,CancellationToken token)
    {
        await Gate.WaitAsync(token);
        string? temporary=null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            temporary=FilePath+"."+Guid.NewGuid().ToString("N")+".tmp";
            using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(8)};
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(TimeSpan.FromMinutes(8));var ct=deadline.Token;
            using var response=localFile==null?await http.GetAsync("https://raw.githubusercontent.com/PerseusDL/lexica/"+Revision+"/"+Relative,HttpCompletionOption.ResponseHeadersRead,ct):null;
            response?.EnsureSuccessStatusCode();
            using(var input=localFile==null?await response!.Content.ReadAsStreamAsync(ct):File.OpenRead(localFile))
            using(var output=File.Create(temporary))
            {
                byte[] buffer=new byte[65536];int n;long total=0;
                while((n=await input.ReadAsync(buffer.AsMemory(),ct))!=0)
                {
                    total+=n;if(total>Bytes)throw new InvalidDataException("Το αρχείο υπερβαίνει το αναμενόμενο μέγεθος.");
                    await output.WriteAsync(buffer.AsMemory(0,n),ct);progress?.Report(total);
                }
            }
            using(var candidate=File.OpenRead(temporary))await Validate(candidate,ct);
            ct.ThrowIfCancellationRequested();File.Move(temporary,FilePath,true);
        }
        finally{try{if(temporary!=null&&File.Exists(temporary))File.Delete(temporary);}finally{Gate.Release();}}
    }
    internal static async Task<Result> SearchAsync(string query,CancellationToken token)
    {
        if(!Available)throw new FileNotFoundException("Δεν έχει εγκατασταθεί το λεξικό.");
        string normalized=HistoricalReferenceText.Normalize(query);
        if(normalized.Length==0||normalized.Length>100)return new([],0);
        await Gate.WaitAsync(token);
        try
        {
            // Validate and parse the same read-only handle; do not reopen by path.
            using var stream=new FileStream(FilePath,FileMode.Open,FileAccess.Read,FileShare.Read);
            await Validate(stream,token);
            return await Task.Run(()=>SearchFile(stream,normalized,token),token);
        }
        finally{Gate.Release();}
    }
    private static Result SearchFile(Stream stream,string query,CancellationToken token)
    {
        var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Ignore,XmlResolver=null,MaxCharactersInDocument=100_000_000,IgnoreComments=true,IgnoreProcessingInstructions=true};
        using var reader=XmlReader.Create(stream,settings);
        var exact=new List<Entry>();var prefix=new List<Entry>();int count=0;
        while(reader.Read())
        {
            token.ThrowIfCancellationRequested();
            if(reader.NodeType!=XmlNodeType.Element||reader.LocalName is not ("entry" or "entryFree"))continue;
            using var subtree=reader.ReadSubtree();
            var node=XElement.Load(subtree,LoadOptions.None);
            string head=node.Descendants().FirstOrDefault(e=>e.Name.LocalName=="orth")?.Value.Trim()??(string?)node.Attribute("key")??"";
            string key=HistoricalReferenceText.Normalize(head);
            if(!key.StartsWith(query,StringComparison.Ordinal))continue;
            count++;
            var list=key==query?exact:prefix;
            if(list.Count>=100)continue;
            string definition=string.Join(" ",node.Value.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
            if(definition.Length>16000)definition=definition[..16000]+"…";
            list.Add(new(head,definition));
        }
        return new(exact.Concat(prefix).Take(100).ToArray(),count);
    }
}

internal static class App15ManuscriptIndex
{
    internal sealed record PageEntry(int Page,string Text,bool Unreadable=false)
    {
        public string Caption=>$"Σελίδα {Page:N0} · "+(Unreadable?"Αδυναμία ανάγνωσης":string.IsNullOrWhiteSpace(Text)?"Χωρίς ενσωματωμένο κείμενο":Text.Length>100?Text[..100]+"…":Text);
    }
    internal sealed record Document(string Path,string Sha256,int PageCount);
    internal sealed record Result(PageEntry[] Entries,int Total,int Scanned,int Textless,int Failed);
    internal static Document Inspect(string path,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var stream=File.OpenRead(path);
        string sha=Convert.ToHexString(SHA256.HashData(stream));
        token.ThrowIfCancellationRequested();
        stream.Position=0;
        using var pdf=PdfDocument.Open(stream);
        return new(path,sha,pdf.NumberOfPages);
    }
    private static FileStream OpenVerified(Document info)
    {
        var stream=File.OpenRead(info.Path);
        try
        {
            if(!Convert.ToHexString(SHA256.HashData(stream)).Equals(info.Sha256,StringComparison.Ordinal))
                throw new InvalidDataException("Ο τόμος έχει αλλάξει. Ανοίξτε ξανά το ευρετήριο.");
            stream.Position=0;return stream;
        }
        catch{stream.Dispose();throw;}
    }
    internal static Result Search(Document info,string query,IProgress<int>? progress,CancellationToken token)
    {
        var words=HistoricalReferenceText.Normalize(query).Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
        if(words.Length==0)return new([],0,0,0,0);
        using var verified=OpenVerified(info);
        using var pdf=PdfDocument.Open(verified);
        if(pdf.NumberOfPages!=info.PageCount)throw new InvalidDataException("Ο τόμος άλλαξε. Ανοίξτε ξανά το ευρετήριο.");
        var entries=new List<PageEntry>();int total=0,textless=0,failed=0;
        for(int p=1;p<=pdf.NumberOfPages;p++)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                string text=ContentOrderTextExtractor.GetText(pdf.GetPage(p));
                if(string.IsNullOrWhiteSpace(text))textless++;
                else if(words.All(word=>HistoricalReferenceText.Normalize(text).Contains(word,StringComparison.Ordinal)))
                {
                    total++;
                    if(entries.Count<300)
                    {
                        text=string.Join(" ",text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
                        entries.Add(new(p,text.Length>800?text[..800]+"…":text));
                    }
                }
            }
            catch(Exception ex) when(ex is not OperationCanceledException and not OutOfMemoryException){failed++;}
            if(p%10==0||p==pdf.NumberOfPages)progress?.Report(p);
        }
        return new(entries.ToArray(),total,pdf.NumberOfPages,textless,failed);
    }
    internal static PageEntry ReadPage(Document info,int page)
    {
        if(page<1||page>info.PageCount)throw new ArgumentOutOfRangeException(nameof(page));
        using var verified=OpenVerified(info);
        using var pdf=PdfDocument.Open(verified);
        if(pdf.NumberOfPages!=info.PageCount)throw new InvalidDataException("Ο τόμος άλλαξε.");
        string text=ContentOrderTextExtractor.GetText(pdf.GetPage(page));
        return new(page,text.Length>100000?text[..100000]+"…":text);
    }
    // Use a known installed local browser for the original PDF's #page fragment.
    // If unavailable, open the original document in the registered PDF application.
    internal static bool OpenPage(Document info,int page)
    {
        if(page<1||page>info.PageCount)throw new ArgumentOutOfRangeException(nameof(page));
        using var verified=OpenVerified(info);
        foreach(string root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)})
        {
            if(string.IsNullOrWhiteSpace(root))continue;
            string edge=Path.Combine(root,"Microsoft","Edge","Application","msedge.exe");
            if(!File.Exists(edge))continue;
            var start=new ProcessStartInfo(edge){UseShellExecute=false};
            start.ArgumentList.Add(new Uri(info.Path).AbsoluteUri+"#page="+page.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Process.Start(start);return true;
        }
        Process.Start(new ProcessStartInfo(info.Path){UseShellExecute=true});return false;
    }
}

internal static class HistoricalReferenceDialogs
{
    private static Window MakeWindow(Window owner,string title,FrameworkElement content,double width,double height)
    {
        var window=new Window{Title=title,Content=content,Width=width,Height=height,MinWidth=520,MinHeight=400};
        DialogChrome.Attach(window,owner);return window;
    }
    internal static void ShowLexicon(Window owner,string initial="")
    {
        var root=new DockPanel{Margin=new Thickness(16)};
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        top.Children.Add(new TextBlock{Text=App15HistoricalLexicon.Credit,TextWrapping=TextWrapping.Wrap,FontSize=12});
        var query=new TextBox{Text=initial,MaxLength=100,Margin=new Thickness(0,8,0,4)};
        System.Windows.Automation.AutomationProperties.SetName(query,"Λήμμα αρχαίων ελληνικών");top.Children.Add(query);
        var actions=new WrapPanel();top.Children.Add(actions);
        var download=new Button{Content="Λήψη LSJ (~43 MB)"};var import=new Button{Content="Εισαγωγή αρχείου TEI"};var search=new Button{Content="Αναζήτηση offline"};var cancel=new Button{Content="Ακύρωση",IsEnabled=false};
        foreach(var b in new[]{download,import,search,cancel})actions.Children.Add(b);
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,8)};
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);top.Children.Add(status);
        var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star)});
        var list=new ListBox{DisplayMemberPath="Caption",Margin=new Thickness(0,0,6,0)};
        var detail=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        System.Windows.Automation.AutomationProperties.SetName(list,"Λήμματα LSJ");System.Windows.Automation.AutomationProperties.SetName(detail,"Πλήρες επιλεγμένο λήμμα");
        Grid.SetColumn(detail,1);grid.Children.Add(list);grid.Children.Add(detail);root.Children.Add(grid);
        var dlg=MakeWindow(owner,"Ιστορικό λεξικό Liddell–Scott–Jones",root,950,660);
        CancellationTokenSource? active=null;bool closed=false;
        void Idle()
        {
            download.IsEnabled=import.IsEnabled=true;search.IsEnabled=App15HistoricalLexicon.Available;cancel.IsEnabled=false;
        }
        async Task Run(Func<CancellationToken,Task> action)
        {
            if(active!=null)return;
            using var cts=new CancellationTokenSource();active=cts;
            download.IsEnabled=import.IsEnabled=search.IsEnabled=false;cancel.IsEnabled=true;
            try{await action(cts.Token);}
            catch(OperationCanceledException){if(!closed)status.Text="Η εργασία ακυρώθηκε.";}
            catch(Exception ex){if(!closed)status.Text="Αποτυχία: "+ex.Message;}
            finally{active=null;if(!closed)Idle();}
        }
        async Task Install(string? local)
        {
            await Run(async token=>{
                var progress=new Progress<long>(n=>{if(!closed)status.Text=$"Μεταφορά {n/1048576d:F1} MiB…";});
                await App15HistoricalLexicon.InstallAsync(local,progress,token);
                if(!closed)status.Text="Το συγκεκριμένο αρχείο Perseus εγκαταστάθηκε. Η αναζήτηση λειτουργεί χωρίς σύνδεση.";
            });
        }
        async Task Search()
        {
            string term=query.Text;
            await Run(async token=>{
                status.Text="Αναζήτηση στο τοπικό λεξικό…";list.ItemsSource=null;detail.Clear();
                var result=await App15HistoricalLexicon.SearchAsync(term,token);
                if(closed)return;
                list.ItemsSource=result.Entries;
                status.Text=$"{result.Total:N0} λήμματα · εμφανίζονται {result.Entries.Length:N0}. Ακριβής μορφή / πρόθεμα, όχι μορφολογική ανάλυση.";
                if(result.Entries.Length>0)list.SelectedIndex=0;
            });
        }
        download.Click+=async (_,_)=>{if(MessageBox.Show(dlg,"Λήψη του συγκεκριμένου αρχείου LSJ από το PerseusDL/GitHub; Τα δεδομένα μένουν στο τοπικό προφίλ Χρονοικολογίου.","Λήψη λεξικού",MessageBoxButton.YesNo)==MessageBoxResult.Yes)await Install(null);};
        import.Click+=async (_,_)=>{var file=new OpenFileDialog{Filter="TEI XML (*.xml)|*.xml",CheckFileExists=true};if(file.ShowDialog(dlg)==true)await Install(file.FileName);};
        search.Click+=async (_,_)=>await Search();query.KeyDown+=async (_,args)=>{if(args.Key==Key.Enter&&search.IsEnabled){args.Handled=true;await Search();}};
        cancel.Click+=(_,_)=>active?.Cancel();dlg.Closed+=(_,_)=>{closed=true;active?.Cancel();};
        list.SelectionChanged+=(_,_)=>detail.Text=(list.SelectedItem as App15HistoricalLexicon.Entry)?.Definition??"";
        Idle();status.Text=App15HistoricalLexicon.Available?"Τοπικό αρχείο διαθέσιμο.":"Απαιτείται μία αρχική λήψη ή εισαγωγή του ακριβούς αρχείου.";
        dlg.ShowDialog();
    }

    internal static void ShowManuscripts(Window owner)
    {
        var chooser=new OpenFileDialog{Filter="PDF (*.pdf)|*.pdf",CheckFileExists=true,Multiselect=false,Title="Επιλογή τόμου χειρογράφων PDF"};
        if(chooser.ShowDialog(owner)!=true)return;
        string path=chooser.FileName;
        var root=new DockPanel{Margin=new Thickness(16)};
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        top.Children.Add(new TextBlock{Text="Πλοήγηση στον επιλεγμένο τοπικό τόμο PDF. Η αναζήτηση χρησιμοποιεί μόνο το υπάρχον στρώμα κειμένου, χωρίς εικασία ή OCR.",TextWrapping=TextWrapping.Wrap});
        var tools=new WrapPanel{Margin=new Thickness(0,8,0,4)};top.Children.Add(tools);
        var page=new TextBox{Width=84,MaxLength=7,Text="1",VerticalContentAlignment=VerticalAlignment.Center};
        System.Windows.Automation.AutomationProperties.SetName(page,"Αριθμός φυσικής σελίδας PDF");
        var prev=new Button{Content="←"};var next=new Button{Content="→"};var go=new Button{Content="Προβολή κειμένου σελίδας"};var open=new Button{Content="Άνοιγμα σελίδας PDF"};var copy=new Button{Content="Αντιγραφή παραπομπής"};var cancel=new Button{Content="Ακύρωση"};
        System.Windows.Automation.AutomationProperties.SetName(prev,"Προηγούμενη σελίδα");System.Windows.Automation.AutomationProperties.SetName(next,"Επόμενη σελίδα");
        foreach(var element in new FrameworkElement[]{prev,page,next,go,open,copy,cancel})tools.Children.Add(element);
        var find=new DockPanel{Margin=new Thickness(0,4,0,4)};top.Children.Add(find);
        var search=new Button{Content="Αναζήτηση στον τόμο"};DockPanel.SetDock(search,Dock.Right);find.Children.Add(search);
        var query=new TextBox{MaxLength=160};System.Windows.Automation.AutomationProperties.SetName(query,"Αναζήτηση στο κείμενο χειρογράφων");find.Children.Add(query);
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,8)};top.Children.Add(status);
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);
        var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star)});
        var list=new ListBox{DisplayMemberPath="Caption",Margin=new Thickness(0,0,6,0)};
        var detail=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetColumn(detail,1);
        System.Windows.Automation.AutomationProperties.SetName(list,"Σελίδες αποτελεσμάτων");System.Windows.Automation.AutomationProperties.SetName(detail,"Κείμενο επιλεγμένης σελίδας PDF");
        grid.Children.Add(list);grid.Children.Add(detail);root.Children.Add(grid);
        var dlg=MakeWindow(owner,"Χειρόγραφα · ευρετήριο και πλοήγηση",root,1040,680);
        App15ManuscriptIndex.Document? document=null;CancellationTokenSource? active=null;bool closed=false;
        int CurrentPage()=>document==null?0:int.TryParse(page.Text,out int value)&&value>=1&&value<=document.PageCount?value:0;
        void Idle()
        {
            foreach(var b in new[]{prev,next,go,open,copy,search})b.IsEnabled=document!=null&&active==null;
            cancel.IsEnabled=active!=null;
        }
        async Task Run(Func<CancellationToken,Task> action)
        {
            if(active!=null)return;
            using var cts=new CancellationTokenSource();active=cts;Idle();
            try{await action(cts.Token);}
            catch(OperationCanceledException){if(!closed)status.Text="Η εργασία ακυρώθηκε.";}
            catch(Exception ex){if(!closed)status.Text="Αποτυχία: "+ex.Message;}
            finally{active=null;if(!closed)Idle();}
        }
        async Task Read()
        {
            int p=CurrentPage();if(document==null||p==0){status.Text="Εισαγάγετε έγκυρο αριθμό σελίδας.";return;}
            var doc=document;
            await Run(async token=>{
                var result=await Task.Run(()=>App15ManuscriptIndex.ReadPage(doc,p),token);
                if(closed||token.IsCancellationRequested)return;
                detail.Text=string.IsNullOrWhiteSpace(result.Text)?"Δεν υπάρχει αναγνώσιμο στρώμα κειμένου. Ανοίξτε την εικόνα της σελίδας στο PDF.":result.Text;
                status.Text=$"Σελίδα {p:N0}/{doc.PageCount:N0} · SHA-256 {doc.Sha256}";
            });
        }
        async Task Search()
        {
            if(document==null||string.IsNullOrWhiteSpace(query.Text))return;
            var doc=document;string term=query.Text;
            await Run(async token=>{
                list.ItemsSource=null;detail.Clear();
                var progress=new Progress<int>(p=>{if(!closed)status.Text=$"Έλεγχος σελίδων {p:N0}/{doc.PageCount:N0}…";});
                var result=await Task.Run(()=>App15ManuscriptIndex.Search(doc,term,progress,token),token);
                if(closed||token.IsCancellationRequested)return;
                list.ItemsSource=result.Entries;
                status.Text=$"{result.Total:N0} σελίδες με ευρήματα · {result.Entries.Length:N0} εμφανίζονται · {result.Textless:N0} χωρίς κείμενο · {result.Failed:N0} μη αναγνώσιμες.";
            });
        }
        prev.Click+=async (_,_)=>{if(document!=null){page.Text=Math.Max(1,CurrentPage()-1).ToString();await Read();}};
        next.Click+=async (_,_)=>{if(document!=null){page.Text=Math.Min(document.PageCount,CurrentPage()+1).ToString();await Read();}};
        go.Click+=async (_,_)=>await Read();page.KeyDown+=async (_,args)=>{if(args.Key==Key.Enter){args.Handled=true;await Read();}};
        search.Click+=async (_,_)=>await Search();query.KeyDown+=async (_,args)=>{if(args.Key==Key.Enter){args.Handled=true;await Search();}};
        list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is App15ManuscriptIndex.PageEntry entry){page.Text=entry.Page.ToString();detail.Text=entry.Text;}};
        list.MouseDoubleClick+=async (_,_)=>await Read();list.KeyDown+=async (_,args)=>{if(args.Key==Key.Enter){args.Handled=true;await Read();}};
        open.Click+=(_,_)=>{int p=CurrentPage();if(document==null||p==0)return;try
        {
            bool fragment=App15ManuscriptIndex.OpenPage(document,p);
            status.Text=fragment?$"Ζητήθηκε σελίδα {p} στον τοπικό προβολέα Edge.":$"Ο τόμος ανοίχθηκε. Μεταβείτε χειροκίνητα στη σελίδα {p}.";
        }catch(Exception ex){status.Text=ex.Message;}};
        copy.Click+=(_,_)=>{int p=CurrentPage();if(document==null||p==0)return;try{Clipboard.SetText($"Χειρόγραφα — {Path.GetFileName(document.Path)}, φυσική σελίδα PDF {p}, SHA-256 {document.Sha256}");status.Text="Η παραπομπή αντιγράφηκε.";}catch(Exception ex){status.Text=ex.Message;}};
        cancel.Click+=(_,_)=>active?.Cancel();dlg.Closed+=(_,_)=>{closed=true;active?.Cancel();};
        dlg.Loaded+=async (_,_)=>await Run(async token=>{
            status.Text="Ανάγνωση πραγματικού τόμου…";
            var doc=await Task.Run(()=>App15ManuscriptIndex.Inspect(path,token),token);
            if(closed||token.IsCancellationRequested)return;
            document=doc;status.Text=$"{doc.PageCount:N0} φυσικές σελίδες · SHA-256 {doc.Sha256}";
        });
        Idle();dlg.ShowDialog();
    }
}
