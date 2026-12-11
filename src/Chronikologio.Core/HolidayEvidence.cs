namespace Chronikologio.Core;

/// <summary>Scope of source-reviewed calendar rules. Only the 2026 reference dates were
/// checked in this pass; all other years are projections, not historical legal evidence.</summary>
public enum HolidayScope { Unverified, GreekStatutory, GreekPublicService, CyPublic, CyBank, Observance, LocalPublicService, Remembrance }
public sealed record HolidaySource(HolidayScope Scope,bool ReferenceYear,string SourceTitle,string? Url)
{
    public string Label(bool english)
    {
        string scope=Scope switch
        {
            HolidayScope.GreekStatutory=>english?"Statutory holiday (GR)":"Υποχρεωτική αργία (Ελλάδα)",
            HolidayScope.GreekPublicService=>english?"Public-service holiday (GR)":"Αργία δημοσίων υπηρεσιών (Ελλάδα)",
            HolidayScope.CyPublic=>english?"Public holiday (CY)":"Δημόσια αργία (Κύπρος)",
            HolidayScope.CyBank=>english?"Bank holiday (CY)":"Τραπεζική αργία (Κύπρος)",
            HolidayScope.Observance=>english?"Calendar observance":"Εορτολογική ένδειξη",
            HolidayScope.LocalPublicService=>english?"Local public-service holiday":"Τοπική αργία δημοσίων υπηρεσιών",
            HolidayScope.Remembrance=>english?"Remembrance":"Ημέρα μνήμης",
            _=>english?"Scope not verified":"Πεδίο εφαρμογής μη επαληθευμένο"
        };
        return scope+(ReferenceYear?"":english?" · not year-verified":" · χωρίς επαλήθευση έτους");
    }
}
public static class HolidayEvidence
{
    public const int ReviewYear=2026;
    public const string GrLaw="https://ypergasias.gov.gr/ergasiakes-scheseis/atomikes-ergasiakes-scheseis/chronika-oria-ergasias/";
    public const string GrPublic="https://www.apdkritis.gov.gr/el/%CE%B1%CF%81%CE%B3%CE%AF%CE%B5%CF%82";
    public const string CyPublic="https://www.cysec.gov.cy/el-GR/cysec/about-us/public-holidays/";
    public const string CyBank="https://www.centralbank.cy/images/media/pdf/Bank-Holidays-%202026-ENG.pdf";
    private static bool Fixed(DateOnly d,params (int Month,int Day)[] dates)=>dates.Contains((d.Month,d.Day));
    public static HolidaySource For(Holiday h,string region)
    {
        var d=h.Date;bool reviewed=d.Year==ReviewYear;
        HolidaySource Result(HolidayScope scope,string title,string? url,bool known=true)=>new(scope,reviewed&&known,title,url);
        if(h.Kind==HolidayKind.Remembrance)return Result(HolidayScope.Remembrance,"",null,false);
        if(h.Kind==HolidayKind.Local)
        {
            if(region=="gr"&&((h.Place is "Ρέθυμνο" or "Rethymno"&&Fixed(d,(11,8)))||(h.Place is "Ηράκλειο" or "Heraklion"&&Fixed(d,(11,11)))||(h.Place is "Χανιά" or "Chania"&&Fixed(d,(11,21)))||(h.Place is "Άγιος Νικόλαος" or "Agios Nikolaos"&&Fixed(d,(12,6)))))
                return Result(HolidayScope.LocalPublicService,"Αποκεντρωμένη Διοίκηση Κρήτης",GrPublic);
            return Result(HolidayScope.Unverified,"",null,false);
        }
        int? offset=d.Year is >=1900 and <=2099?d.DayNumber-Paschalion.OrthodoxEaster(d.Year).DayNumber:null;
        if(region=="gr")
        {
            if(Fixed(d,(1,1),(1,6),(3,25),(5,1),(8,15),(10,28),(12,25),(12,26))||offset==1)
                return Result(HolidayScope.GreekStatutory,"Υπουργείο Εργασίας · άρθρο 60 Ν.4808/2021 (με επιφύλαξη ειδικών αποφάσεων)",GrLaw);
            if(offset is -48 or -2 or -1 or 50)return Result(HolidayScope.GreekPublicService,"Ν.1157/1981 · Αποκεντρωμένη Διοίκηση Κρήτης",GrPublic);
        }
        if(region=="cy")
        {
            if(offset==2)return Result(HolidayScope.CyBank,"Central Bank of Cyprus · bank holidays 2026",CyBank);
            if(Fixed(d,(1,1),(1,6),(3,25),(4,1),(5,1),(8,15),(10,1),(10,28),(12,24),(12,25),(12,26))||offset is -48 or -2 or 1 or 50)
                return Result(HolidayScope.CyPublic,"Επιτροπή Κεφαλαιαγοράς Κύπρου · αργίες 2026 (όχι γενική εγγύηση ιδιωτικού τομέα)",CyPublic);
        }
        if(offset==0||region=="cy"&&offset==-1)return Result(HolidayScope.Observance,"",null,false);
        return Result(HolidayScope.Unverified,"",null,false);
    }
}
