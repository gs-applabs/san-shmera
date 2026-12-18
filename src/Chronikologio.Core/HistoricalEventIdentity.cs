using System.Text.RegularExpressions;

namespace Chronikologio.Core;

/// <summary>Conservative display-level consolidation. Original source records stay in the library.
/// Never use broad phonetic equivalence (e.g. ψ and μπ) for arbitrary names.</summary>
internal static class HistoricalEventIdentity
{
    private static readonly Regex Words = new(@"[\p{L}\p{Nd}]+", RegexOptions.CultureInvariant);
    private static readonly HashSet<string> Stop = new(StringComparer.Ordinal)
    { "και","του","τησ","των","την","τον","στο","στη","στην","στον","απο","για","μετα","με","ειναι","οπωσ","the","and","from","with","that","this" };

    private static string[] Tokens(string text) => Words.Matches(TextNorm.Fold(text))
        .Select(m => m.Value).ToArray();

    private static string Normal(string text) => string.Join(" ",Tokens(text));

    // Reviewed title pairs from the actual monthly source lists. Scope each
    // equivalence to its recorded date/year/region; other events stay separate.
    private sealed record Alias(int Month,int Day,int Year,string Region,string A,string B);
    private static readonly Alias[] Aliases=
    {
        new(6,9,1815,"Αυστρία","Υπογράφεται η τελική πράξη του Συνεδρίου της Βιέννης","Η Τελική Πράξη του Συνεδρίου της Βιέννης"),
        new(9,10,2008,"Ελβετία","Λειτουργεί ο Μεγάλος Επιταχυντής Αδρονίων","Ο Μεγάλος Επιταχυντής Αδρονίων ξεκινά"),
        new(11,6,1860,"ΗΠΑ","Ο Αβραάμ Λίνκολν εκλέγεται πρόεδρος","Ο Λίνκολν εκλέγεται πρόεδρος"),
        new(11,18,1928,"ΗΠΑ","Η πρεμιέρα του «Steamboat Willie»","Το «Steamboat Willie» και ο Μίκυ Μάους"),
        new(12,14,1911,"Ανταρκτική","Ο Ρόαλντ Αμούνσεν φτάνει στον Νότιο Πόλο","Ο Αμούνδσεν φτάνει στον Νότιο Πόλο"),
        new(12,15,1791,"ΗΠΑ","Η Διακήρυξη των Δικαιωμάτων των ΗΠΑ","Επικυρώνεται η Διακήρυξη Δικαιωμάτων"),
        new(12,17,1903,"ΗΠΑ","Οι αδελφοί Ράιτ πραγματοποιούν την πρώτη πτήση με κινητήρα","Η πρώτη πτήση των αδελφών Ράιτ"),
        new(12,25,800,"Ιταλία","Ο Καρλομάγνος στέφεται αυτοκράτορας στη Ρώμη","Ο Καρλομάγνος στέφεται αυτοκράτορας"),
        new(12,28,1895,"Γαλλία","Η πρώτη δημόσια προβολή των αδελφών Λουμιέρ","Η πρώτη δημόσια προβολή κινηματογράφου"),
        new(1,23,1849,"ΗΠΑ","Η πρώτη γυναίκα γιατρός στις ΗΠΑ","Η Ελίζαμπεθ Μπλάκγουελ γίνεται η πρώτη γυναίκα γιατρός"),
        new(3,28,1979,"ΗΠΑ","Ατύχημα στο Τρι Μάιλ Άιλαντ","Το ατύχημα στο Three Mile Island"),
        new(7,20,1974,"Κύπρος","Η τουρκική εισβολή στην Κύπρο","Τουρκική εισβολή στην Κύπρο"),
        new(11,19,1958,"Κύπρος","Σκοτώνεται ο Κυριάκος Μάτσης","Θάνατος του Κυριάκου Ματσή στην Κερύνεια"),
        new(4,9,1865,"ΗΠΑ","Παράδοση του Λι στο Άπομοτοξ","Τέλος του Αμερικανικού Εμφυλίου"),
        new(4,19,1775,"ΗΠΑ","Οι πρώτες μάχες του Αμερικανικού Επαναστατικού Πολέμου","Οι μάχες του Λέξινγκτον και του Κόνκορντ"),
        new(5,1,1931,"ΗΠΑ","Εγκαινιάζεται το Empire State Building","Εγκαινιάζεται το Εμπάιρ Στέιτ Μπίλντινγκ"),
        new(5,30,1431,"Γαλλία","Εκτελείται η Ιωάννα της Λορραίνης","Καίγεται η Ιωάννα της Λωραίνης"),
        new(8,4,1936,"Ελλάδα","Η δικτατορία του Μεταξά","Αρχίζει το καθεστώς της 4ης Αυγούστου"),
        new(8,10,1519,"Ισπανία","Ο Μαγγελάνος αναχωρεί για τον γύρο του κόσμου","Ο Μαγγελάνος ξεκινά το ταξίδι του"),
        new(9,6,1522,"Ισπανία","Επιστρέφει το πλοίο «Βικτόρια» του Μαγγελάνου","Ολοκληρώνεται ο πρώτος περίπλους της Γης"),
        new(9,22,1862,"ΗΠΑ","Ο Λίνκολν ανακοινώνει την Προκήρυξη της Χειραφέτησης","Η προκαταρκτική Διακήρυξη της Χειραφέτησης"),
        new(10,24,1945,"ΗΠΑ","Ο Οργανισμός Ηνωμένων Εθνών τίθεται σε ισχύ","Ιδρύονται τα Ηνωμένα Έθνη"),
        new(12,16,1944,"Βέλγιο","Αρχίζει η Μάχη των Αρδεννών","Ξεκινά η Μάχη του Μπαλτζ"),
        new(12,17,1989,"ΗΠΑ","Ξεκινά η σειρά «Οι Σίμπσονς»","Πρεμιέρα των Σίμψονς"),
        new(12,17,1989,"ΗΠΑ","Ξεκινά η σειρά «Οι Σίμπσονς»","Πρεμιέρα των Σίμπσονς"),
        new(12,17,1989,"ΗΠΑ","Ξεκινά η σειρά «Οι Σίμψονς»","Πρεμιέρα των Σίμψονς") ,
        new(2,19,1959,"Κύπρος","Οι Συμφωνίες του Λονδίνου","Οι συμφωνίες Ζυρίχης-Λονδίνου για την Κύπρο"),
        new(7,15,1974,"Κύπρος","Το πραξικόπημα κατά του Μακαρίου","Το πραξικόπημα κατά του Μακαρίου στην Κύπρο"),
        new(8,3,1977,"Κύπρος","Πεθαίνει ο Αρχιεπίσκοπος Μακάριος Γ΄","Πεθαίνει ο Πρόεδρος και Αρχιεπίσκοπος Μακάριος Γ΄"),
        new(11,15,1983,"Κύπρος","Μονομερής ανακήρυξη του «κράτους» στα κατεχόμενα","Η μονομερής ανακήρυξη του κατεχομένου βορρά")
    };
    private static bool ReviewedAlias(int month,int day,HistoricalEvent a,string first,string second)
    {
        // Only explicit editorial aliases can form a transitive equivalence.
        // Never allow fuzzy similarity to bridge two unrelated records.
        var connected=new HashSet<string>(StringComparer.Ordinal){first};
        var scoped=Aliases.Where(x=>x.Month==month&&x.Day==day&&x.Year==a.Year&&Normal(x.Region)==Normal(a.Region)).ToArray();
        bool changed;
        do
        {
            changed=false;
            foreach(var x in scoped)
            {
                string left=Normal(x.A),right=Normal(x.B);
                if(connected.Contains(left))changed|=connected.Add(right);
                if(connected.Contains(right))changed|=connected.Add(left);
            }
        }while(changed);
        return connected.Contains(second);
    }

    private static HashSet<string> Significant(string text)=>Tokens(text)
        .Where(w=>w.Length>=4&&!Stop.Contains(w)).ToHashSet(StringComparer.Ordinal);

    internal static bool Same(int month,int day,HistoricalEvent a,HistoricalEvent b)
    {
        if(a.Year!=b.Year||Normal(a.Region)!=Normal(b.Region))return false;
        string first=Normal(a.Title),second=Normal(b.Title);
        if(first.Length==0||second.Length==0)return false;
        if(first==second||ReviewedAlias(month,day,a,first,second))return true;
        // Two common words alone are insufficient to erase distinct events.
        // Require strong overlap in both title and description, with a known year.
        if(a.Year is null)return false;
        // Small ordinals/numbers are intentionally omitted by Significant(), but
        // they may distinguish events with otherwise identical wording (e.g.
        // two separate numbered flights). Only a reviewed alias may bypass this.
        var an=Tokens(a.Title).Where(w=>w.Any(char.IsDigit));
        var bn=Tokens(b.Title).Where(w=>w.Any(char.IsDigit));
        if(!an.SequenceEqual(bn,StringComparer.Ordinal))return false;
        var at=Significant(a.Title);var bt=Significant(b.Title);
        int shared=at.Count(bt.Contains);
        if(shared<3||shared*5<Math.Max(at.Count,bt.Count)*4)return false;
        var ax=Significant(a.Summary);var bx=Significant(b.Summary);
        int description=ax.Count(bx.Contains);
        return description>=4&&description*4>=Math.Max(ax.Count,bx.Count)*3;
    }

    internal static HistoricalEvent Merge(HistoricalEvent first,HistoricalEvent second)
    {
        // Keep the most strongly documented existing entry (including its ID,
        // title, summary and verification). Never promote another text's status.
        var chooseSecond=(int)second.Status>(int)first.Status||
            second.Status==first.Status&&
            ((second.Details?.Length??0)>(first.Details?.Length??0)||
             (second.Details?.Length??0)==(first.Details?.Length??0)&&second.Summary.Length>first.Summary.Length);
        var keep=chooseSecond?second:first;
        var other=chooseSecond?first:second;
        return keep with
        {
            Sources=keep.Sources.Concat(other.Sources).Distinct().ToArray(),
            Images=(keep.Images??Array.Empty<ImageRef>()).Concat(other.Images??Array.Empty<ImageRef>())
                .DistinctBy(i=>i.File,StringComparer.OrdinalIgnoreCase).ToArray()
        };
    }
}
