# ΧΡΟΝΙΚΟΛΟΓΙΟ — Ενιαίο roadmap και handoff

## Ενεργό handoff — FINAL GIGA 2 (01/12/2026)


FINAL GIGA 2 MEGA: retention run 46569243155 job 142375930086 all steps PASS, actual branch evidence/giga2-46505903627 verified. Exact manifest and three reviewed data files promoted to development branch without reserialization. Pleiades 42439 total, 31 changed, 42408 unchanged, 0 added/removed. Commons 18 source groups, 24 local byte mismatches, all source license declarations CC BY variants; no derivative matching or clearance inferred. New read-only authority catalogue with five pinned Wikidata candidates, Greek/English name or QID search, raw time, calendar model, precision, reference/qualifier counts and revision links, no identity assignment or date inference. WPF history action loads local development evidence or explicitly chosen matching file; no public installer inclusion intended. Tests added, certification pending. GIGA 1 exact frozen SHA unchanged as certified baseline. Rights, wider source coverage, independently verified mapping and public release eligibility remain open.


Παγωμένη πιστοποιημένη βάση FINAL GIGA 1: `99938cb72c28a801ced65049f4d6f114b1797d93`, 8/8 CI επιτυχείς (46505903349, 46505903410, 46505903512, 46505903684, 46505903627, 46505903481, 46505903363, 46505903454). Πιστοποίηση υφιστάμενης βάσης, όχι πλήρης RFC 5545 συμμόρφωση ή έγκριση δημόσιας έκδοσης. Οι ειδικές ιστορικές VTIMEZONE, διάρκεια σε μεταβολή απόκλισης, γραφική επεξεργασία αποσπασμένων εξαιρέσεων και crash-atomic πολλαπλά αρχεία μεταφέρονται ως ρητές εκκρεμότητες πριν την τελική έκδοση, όχι ως ολοκληρωμένες.

GIGA 2: πραγματικό artifact 15420317246 από επιτυχή run 46505903627, SHA-256 a5a7b8350efb2cc44b31d64fc42a6c19979a2719fd81b7e0a654b3d00f1fda10. 5 Wikidata candidates, 18/18 Commons πηγές υψηλής προτεραιότητας. Το νέο Pleiades έχει διαφορετικό hash (3baeb602f9376d933722e563f154bdf5f3e8b078ec350e4e49cb99bec2d13ccd) έναντι διατηρημένου (6fff6c7643fa3e0fd5ec24ae6d9755150f154bea9610d343a04ad21bdf7e5474). Ακτογραμμή και Met ίδιο hash. Νέος ελεγχόμενος μηχανισμός retention επιβεβαιώνει ZIP και μέλη, παράγει συγκριτικό delta βάσει ID, διατηρεί ακριβή Wikidata projection και περιορισμένα πραγματολογικά πεδία δικαιωμάτων Commons, με τοπικό έλεγχο bytes/SHA1 χωρίς έγκριση άδειας. Ξεχωριστός κλάδος evidence/giga2-46505903627, χωρίς τροποποίηση πιστοποιημένου corpus. Η πραγματική δημιουργία κλάδου/τεκμηρίων εκκρεμεί έως επιτυχή CI. Καμία αυτόματη σύνδεση ταυτοτήτων, καμία δημόσια διανομή. 

Επόμενα: επαλήθευση retention και delta, ανεξάρτητη αντιστοίχιση ιστορικών προσώπων με πηγές, ενσωμάτωση εγκεκριμένων δεδομένων, έλεγχος εικόνων ανά έργο και παράγωγο, άδειες Συναξαριστή/εναλλακτικό corpus, επίσημες αργίες, Smithsonian/Europeana εξουσιοδοτημένη πρόσβαση. Μετά GIGA 3 WPF, GIGA 4 RC και GIGA 5 τελική πιστοποίηση. Οι παλαιότερες καταγραφές παρακάτω αποτελούν ιστορικό και όχι τρέχουσα κατάσταση.


## Κανόνες συνέχειας
- «Εκκρεμότητες» σημαίνει όλες τις απαιτήσεις, προτάσεις, μερικές υλοποιήσεις, διορθώσεις, ενσωματώσεις, δεδομένα, assets, τεκμηρίωση, build/CI/installer και blockers.
- Διασταύρωση με τον πραγματικό κώδικα πριν από κάθε αλλαγή. Όχι διπλοί μηχανισμοί.
- **Νέα εντολή ιδιοκτήτη 28/11/2026:** πλήρης μετάβαση της εφαρμογής σε WPF/.NET 11, πλήρης ανασχεδιασμός όλων των παραθύρων, μενού και χειριστηρίων βασισμένος στο κοινό Opsis.UI, χρηστικότητα και πλούσια ποιοτικά εφέ. Η προηγούμενη αναβολή καταργείται. Η ονομασία 2.0 αποτελεί προτεινόμενο στόχο, όχι ήδη εκδοθείσα έκδοση.
- Μόνο επιλεγμένες λειτουργίες ενεργές. Οι ανεξάρτητες λειτουργίες μπορούν να χρησιμοποιούνται παράλληλα. Όχι μόνιμοι εργαζόμενοι/χρονοδιακόπτες για αχρησιμοποίητα εργαλεία.
- Δεν χαρακτηρίζεται ολοκληρωμένη λειτουργία χωρίς επιτυχή σχετικό έλεγχο. Δεν δημοσιεύεται νέα έκδοση χωρίς έλεγχο δικαιωμάτων.

## Τελευταία πιστοποιημένη βάση
9a79290a07a37ce1e9339e38b7d418c4233018d4 — ενσωματώθηκε το PR #19 και το planning PR #20 στον κλάδο fix/performance-security-audit (PR #6).
275 Core + 94 WinForms/plugin = 369 βασικές δοκιμές, όλες επιτυχείς. Επιπλέον packed και soak tests.
Windows tests 46160612637, OPSIS gate 46160612628, installer 46160612650, resource gate 46160612647: επιτυχείς.
Εκκίνηση 769 ms στη συγκεκριμένη VM. Προηγούμενο πιστοποιημένο μέγεθος installer PR #14: 210574578 bytes έναντι 416678037 bytes.

## Ενιαίες εκκρεμότητες (διατηρούνται όλες)
| Περιοχή | Κατάσταση / συνέχεια |
|---|---|
| P0 Δικαιώματα περιεχομένου | 3267 εικόνες με δηλωμένα μεταδεδομένα, 736 αναφορές άγνωστου δημιουργού, 546 ομαδοποιημένες πηγές, 18 υψηλής προτεραιότητας. 3450 καταχωρίσεις Συναξαριστή: δικαίωμα αναδιανομής μη τεκμηριωμένο. Απαιτείται πραγματική εξέταση και τεκμηρίωση, όχι αυτόματη αποδοχή. Βλ. CONTENT-RIGHTS-REVIEW.md. |
| P0 WPF / κοινό Opsis.UI | Νέα κεντρική εργασία, βλ. προδιαγραφές μετάβασης παρακάτω. Καμία απώλεια λειτουργίας, δεδομένων, συμβατότητας plugin ή επιδόσεων. |
| P0 Εξωτερικές πηγές, πρόσβαση, άδειες | Νέα κεντρική εργασία, βλ. μητρώο πηγών και πολιτική anti-robot. |
| P0 Ασφάλεια/πόροι | Προηγούμενα gates επιτυχών ελέγχων. Αλλαγές πακεταρίσματος PR #14 πιστοποιημένες. Επανέλεγχος CPU/RAM/GDI/handles και πολλαπλών αλλαγών ημερομηνίας. |
| P1 Ημερολόγια | 5 συστήματα, χειροκίνητο Γρηγοριανό 0001–9999 μ.Χ., διαστήματα, ISO, επέτειοι, καθημερινές και ειδικά προφίλ αργιών. Έλεγχος τεκμηρίωσης νέων ετών, πρόσθετων εθνικών/κλαδικών αργιών. Όχι αυθαίρετες προβλέψεις. Π.Χ. δεν υποστηρίζεται. |
| P1 Αστρονομία | Ετήσια και ημερήσια φαινόμενα, τοπικές ηλιακές εκλείψεις και προσεγγιστικά διαστήματα σεληνιακών φάσεων πάνω από ορίζοντα. Έλεγχος ανεξάρτητων τιμών/ορίων και προαιρετικών πρόσθετων τοποθεσιών. |
| P1 Προσωπικό/οικογενειακό ημερολόγιο | Νέος πυρήνας και καρτέλα CRUD, ετήσιες επαναλήψεις, επόμενες καταχωρίσεις, τοπική JSON αποθήκευση, εξαγωγή ICS χωρίς σημειώσεις. Βασική υλοποίηση πιστοποιημένη με PR #17–18. Εκκρεμούν ειδοποιήσεις κλειστής εφαρμογής. Νέα ρητή δημιουργία αντιγράφου JSON και μη καταστροφική συγχώνευση με διατήρηση τοπικών συγκρούσεων, πιστοποιημένη με PR #17. Νέα περιορισμένη εισαγωγή ICS: μονοήμερα ολοήμερα γεγονότα, προεπισκόπηση, διατήρηση υπαρχόντων εγγραφών, σταθερά UID, μετρητής παραλείψεων. Ώρες, πολυήμερα, επαναλήψεις, προσκλήσεις, συνημμένα, ειδοποιήσεις και σημειώσεις δεν εισάγονται. Προβολή σημερινών και επόμενων επτά ημερών χωρίς worker. Νέα προαιρετική σύνοψη υπενθυμίσεων μία φορά κατά την εκκίνηση, απενεργοποιημένη εξ ορισμού και χωρίς worker, πιστοποιημένο PR #18. Εκκρεμεί πλήρης υποστήριξη ICS και ειδοποιήσεις όταν η εφαρμογή είναι κλειστή. Δεν υπάρχει κρυπτογράφηση ή αυτόματος συγχρονισμός. |
| P2 Αρχαίος γεωγραφικός άτλας | Εκκρεμεί. Pleiades + Natural Earth με επιτρεπόμενες άδειες, χωρίς εικονικά ιστορικά σύνορα. |
| P2 Μουσειακή συλλογή | Εκκρεμεί. Επιλεγμένα τεκμήρια με αναγνωριστικό καταλόγου, χρονολόγηση και άδεια ανά αντικείμενο, μόνο επιτρεπόμενες πηγές. |
| P2 Εγκυκλοπαίδεια προσώπων / θεματικές χρονογραμμές | Νέος κοινός κατάλογος γεγονότων, γεννήσεων και θανάτων (Ctrl+4), φίλτρα ετών/τύπου/επαλήθευσης, αναζήτηση και σελιδοποίηση, πιστοποιημένα με PR #17–18. Δεν γίνεται αυθαίρετη συσχέτιση προσώπων με ίδιο όνομα. Προστέθηκαν φίλτρα καταγεγραμμένης περιοχής και ακριβής αναζήτηση/αντιγραφή ID. Εκκρεμούν τεκμηριωμένες θεματικές ταξινομήσεις, ενιαίες ταυτότητες προσώπων και επιπλέον τεκμηρίωση. |
| P2 Εκπαιδευτικά κουίζ | Νέο κουίζ χρονολογιών έως 10 ερωτήσεων ανά συνεδρία, με τέσσερις επιλογές, απάντηση/πηγές και βαθμολογία χωρίς αποθήκευση. Μόνο ήδη Verified γεγονότα με χρονολογία και HTTPS πηγή. CI PR #17 επιτυχές· εκκρεμεί ανεξάρτητος έλεγχος τεκμηρίων και απογραφή πραγματικά επιλέξιμων ερωτήσεων· δεν είναι νομική πιστοποίηση. |
| P2 Ιδιωτική γενεαλογία | Εκκρεμεί. Τοπικά δεδομένα, ασφαλής ανάγνωση GEDCOM, χωρίς δημόσια δημοσίευση. |
| P2 Ιστορικές σχέσεις και σύνδεσμοι | Εκκρεμούν. Προστέθηκε αντιγραφή και αναζήτηση ακριβούς ID στην ιστορική βιβλιοθήκη. Προστέθηκαν φορητές εσωτερικές αναφορές chronikologio://entry/, ακριβής αναζήτηση και παράθυρο πηγών με ρητή επιβεβαίωση για HTTPS άνοιγμα. Προστέθηκε ρητή εκκίνηση --entry, προαιρετική καταχώριση πρωτοκόλλου Windows από Inno Setup (historylinks, εξ ορισμού μη επιλεγμένο), διατήρηση ξένου χειριστή και αφαίρεση μόνο δικών μας τιμών στην απεγκατάσταση. PR #19: όλα τα τέσσερα gates επιτυχή. Η εξωτερική ενεργοποίηση δεν διαβάζει ιδιωτικές υπενθυμίσεις. Εκκρεμεί χρήση από OPSIS/Crawler και διαχείριση ενός ήδη ανοικτού παραθύρου. |
| P2 OPSIS/Crawler | Υφιστάμενο widget και san-simera feed έχουν ελεγχθεί στο OPSIS RC. Πρόσθετο rich feed παραμένει υπό ξεχωριστή επαλήθευση ABI/host/Crawler. Καμία ιδιωτική πληροφορία στο feed. |
| P3 Τελικό release | Εξαντλητικά Windows/UI/installer/upgrades/uninstall, άδειες, επιβεβαίωση πόρων, ενημέρωση README/handoff. Διατηρείται Inno Setup. Δεν έχει εξουσιοδοτηθεί νέο public release. |

## Τελευταία τεχνική εργασία πριν τη νέα κατεύθυνση
feat/portable-history-launch, βάση πιστοποιημένου PR #18 (ea86b4a4b474d709821e43ffcae7d1003a299969). Διορθώθηκε η αποτυχία Core test του PR #15 (249 tests, 248 pass, 1 fail λόγω λανθασμένου φακέλου δεδομένων): η δοκιμή εντοπίζει τον πραγματικό φάκελο όπως τα υφιστάμενα tests και απαιτεί έγκυρο DayStore. Προστέθηκε ανεξάρτητο θετικό συνθετικό fixture για το κουίζ, χωρίς να εισάγονται συνθετικά δεδομένα στην ιστορική βιβλιοθήκη.
Πριν την ενσωμάτωση: όλα τα τέσσερα gates επιτυχή στο ακριβές HEAD. Ελέγξτε ειδικά αποθήκευση προσωπικού ημερολογίου, stale revision, απόρριψη κατεστραμμένων αρχείων, ICS UTF-8/escaping, lazy UI, ασφάλεια linked roots και αναπαραγωγιμότητα του text pack.
Πριν δημόσια διανομή: τα ανοικτά θέματα δικαιωμάτων αποτελούν blocker, όχι απλό warning.


## Νέα κατεύθυνση 2.0 — αρχιτεκτονική, ανασχεδιασμός, πηγές

### P0 — Απογραφή και μετάβαση σε κοινό Opsis.UI WPF
- Διαπιστώθηκε από τα πραγματικά csproj ότι Chronikologio.Windows, Chronikologio.UI και Chronikologio.OpsisPlugin χρησιμοποιούν UseWindowsForms. libs/Opsis.UI.version.txt δείχνει 0.6.0 (6884daa). Το README του gs-applabs/Opsis.UI τεκμηριώνει WinForms/net11, αλλά η πραγματική επιθεώρηση του master b2a4f8cd επιβεβαίωσε υπάρχοντα generated WPF dictionaries στο design/wpf και canonical exporter. Νέο κοινό WPF assembly στο Opsis.UI PR #4, όχι ακόμη πιστοποιημένο. Μην υποθέσετε συμβατότητα WinForms controls με WPF.
- Απογραφή όλων των οθονών, dialogs, shortcuts, view states, feeds, installer tasks, update/security, localisation και accessibility. Καταγραφή πίνακα ισοδυναμίας παλιάς/νέας έκδοσης ανά feature, asset, data contract, και test.
- Στο κοινό αποθετήριο Opsis.UI σχεδιασμός κοινών design tokens (χρώματα, γραμματοσειρές, διαστήματα, ακτίνες, elevations, motion), WPF ResourceDictionaries, ControlTemplates/Styles και κοινών εικονιδίων/μεταφράσεων. Προτεινόμενο πακέτο Opsis.UI.Wpf, ξεχωριστό από WinForms ABI, με version pin, reproducible build, test gallery, DPI/accessibility, dark/light/system/high contrast. Όχι τοπικά αντίγραφα σχεδιαστικών συστατικών. Έλεγχος συμφωνίας με πραγματική νεότερη έκδοση του κοινού repo πριν την υλοποίηση.
- WPF/.NET 11 standalone shell με MVVM (commands, observable state, υπηρεσίες με σαφείς lifetimes και cancellation), επαναχρησιμοποίηση Chronikologio.Core, DayStore, packed media, ids, private data/backup, updates, feed και astronomy χωρίς δεύτερη βάση ή επιχειρησιακή λογική στα views.
- Διατήρηση παλαιού WinForms ως προσωρινής δοκιμαστικής βάσης και rollback μέχρι την ισοδυναμία. Το υπάρχον plugin host συμβόλαιο επιθεωρείται στο πραγματικό OPSIS RC. Αν απαιτεί WinForms, προσωρινός λεπτός adapter και WPF interop μόνο όπου πιστοποιηθεί. Στόχος πλήρης WPF standalone και WPF plugin όπου επιτρέπει το host ABI, διαφορετικά ρητός εξωτερικός blocker και συντονισμένη μετάβαση host, όχι αφαίρεση λειτουργικού widget/feed.
- Όχι αλλαγές schema που καταστρέφουν δεδομένα· versioned settings, migration με backup, idempotency, fallback, έλεγχος GR/CY και EL/EN, existing deep links, installer upgrade/uninstall, συμβατότητα παλαιών feeds. Μόνο Inno Setup. Ένας ενεργός μηχανισμός ανά λειτουργία, μετανάστευση μέσω feature parity και αφαίρεση legacy μόνο μετά από πράσινα gates.

### P1 — Ενιαία σχεδιαστική προδιαγραφή (όλες οι οθόνες)
Προτεινόμενη κατεύθυνση: Chronos Modern/Heritage με συνεπή OPSIS εμφάνιση, όχι αντιγραφή εμπορικών assets. Αναφορές σχεδιασμού για συγκριτική αξιολόγηση: Microsoft Fluent/Windows design και Outlook Calendar (ιεραρχία, πλοήγηση, ημερήσια/μηνιαία προβολή), Google Arts & Culture και The Met (πολιτιστική περιήγηση, τεκμήρια), Stellarium (αστρονομική οργάνωση και σαφής επιστημονική πληροφορία), Gramps (γενεαλογικές σχέσεις), επαγγελματικές εφαρμογές βιβλιοθηκών/χαρτών (αναζήτηση, φίλτρα, detail panes). Επιβεβαίωση συγκεκριμένων UX patterns κατά την έρευνα· όχι αντιγραφή λογοτύπων, UI screenshots, premium assets ή proprietary κώδικα.
- Shell: αναδιπλούμενη πλευρική πλοήγηση με ομάδες Σήμερα / Ημερολόγια / Προσωπικά / Ιστορία / Πολιτισμός / Αστρονομία / Εκπαίδευση / Ρυθμίσεις και βοήθεια. Command bar ανά οθόνη, καθολική αναζήτηση Ctrl+K, breadcrumbs όπου έχουν νόημα, πλοήγηση πληκτρολογίου, σαφείς πρωτεύουσες/δευτερεύουσες ενέργειες. Όχι διπλά μενού ή κρυμμένες κρίσιμες λειτουργίες.
- Σήμερα: επιμελημένη κεντρική ημερομηνία, μικρό ημερολόγιο, εορτές/αργίες/νηστείες, ιστορική ροή, γεννήσεις/θάνατοι, ορατές πηγές, μετρημένη φωτογραφία/hero. Ημερολόγια: ημέρα/εβδομάδα/μήνας/έτος, μετατροπές/διαστήματα, working days, προσωπικές καταχωρίσεις. Ιστορία: split list/detail, χρονογραμμή, facets, provenance, σταθερά IDs, εικόνες με credits. Πολιτισμός: άτλας, συλλογές, φίλτρα εποχής/γεωγραφίας/άδειας, detail. Αστρονομία: τοπική ημερήσια και ετήσια εικόνα, σχηματική φάση Σελήνης, χάρτες μόνο εφόσον τεκμηριώνονται. Εκπαίδευση: quiz, feedback/πηγές. Γενεαλογία: προσβάσιμο δέντρο και πίνακας ιδιωτικών προσώπων.
- Κουμπιά, tabs, dialogs, context menus, toggles, comboboxes, pickers, search suggestions, flyouts, scrollbars, toasts, empty/loading/error states: κοινή Opsis.UI.Wpf συμπεριφορά. Ένα συνεπές σύστημα εικονιδίων (με επιτρεπόμενη άδεια), vector όπου εφικτό. Σαφή tooltips, ορατό focus, meaningful labels, no hover-only action. Ρυθμίσεις ανά κατηγορία, reset και κατανοητά σφάλματα. Help/history/credits/permissions πλήρεις.
- Πλούσια αλλά στοχευμένα εφέ: ομαλές μεταβάσεις σελίδων, hover/pressed/focus, ήπιες σκιές και γυαλί/Mica όπου υποστηρίζεται, ομαλή επιλογή ημερομηνίας, μεταβάσεις χρονογραμμής και λεπτές αστρονομικές κινήσεις. Όχι υποχρεωτικό video/ατέρμονα animation. Μείωση κίνησης, σεβασμός Windows animation/high contrast, solid fallback για αδύναμο GPU/remote desktop, άμεση παύση όταν κρυφό ή ελαχιστοποιημένο. Αρχική πρόταση motion 120–240ms, μετρήσεις και προσαρμογή. Στατικά defaults όταν δεν ενεργοποιούνται προαιρετικά εφέ.
- Κοινό theme system με light/dark/system και διαθέσιμες πιστοποιημένες Opsis παλέτες. Διάταξη responsive, 100/125/150/200% DPI, 1080p και μικρά παράθυρα, πολλαπλές οθόνες, EL/EN, screen reader/UI Automation, πληκτρολόγιο και αντίθεση. Επιμελημένη τυπογραφία και λειτουργική ιεραρχία, όχι διακοσμητικά για την εντύπωση.
- WPF performance: virtualizing/recycling panels, πραγματική σελιδοποίηση δεδομένων όπου χρειάζεται, αποκωδικοποίηση εικόνων στο απαιτούμενο μέγεθος/μόνο ορατών, περιορισμένα caches, async cancellable imports/queries, shared/frozen resources, detach subscriptions on disposal, μηδέν μόνιμοι εργαζόμενοι αν δεν ζητούνται. Μετρήσεις startup, private bytes, CPU, GPU, handles, threads, frame times και long navigation/soak στο ίδιο GitVM. Το 784 ms είναι μέτρηση WinForms βάσης, όχι υπόσχεση WPF. Στόχος συγκρίσιμη εμπειρία· μετρημένες αποκλίσεις και τεκμηρίωση πριν cutover.
- Αποδοχή εμφάνισης: πραγματικά screenshots από WPF builds (όχι mockups ως απόδειξη), light/dark, Greek/English, διαφορετικό DPI, όλες οι βασικές οθόνες, visual/accessibility regressions, σύγκριση με παλιό UI. Λειτουργική ισοδυναμία και έγκριση σχεδίου πριν κατάργηση του WinForms standalone.

### P0 — Μητρώο εξωτερικών πηγών και εργασίες αδειοδότησης
Καμία πηγή δεν θεωρείται εγκεκριμένη για αναδιανομή επειδή είναι προσβάσιμη ή επειδή προσφέρει API. Καταγράφονται ανά dataset/τεκμήριο: επίσημη διεύθυνση, endpoint, terms/robots/όρια, άδεια μεταδεδομένων/κειμένου/εικόνας χωριστά, αναγνωριστικό/έκδοση, δημιουργός/credit, ημερομηνία ελέγχου, αποδεικτικό άδειας, απαιτούμενη άδεια ή επικοινωνία, checksum, κατάσταση (candidate / pending / approved / restricted / blocked), εναλλακτική πηγή, κάλυψη και κενά. Η έγκριση προϋποθέτει πραγματική εξέταση και τεκμηρίωση. Καμία εγγραφή fixture στην παραγωγή.
| ID | Πηγή / χρήση | Πρόσβαση και εκκρεμότητα |
|---|---|---|
| EXT-01 | Pleiades — https://pleiades.stoa.org/downloads | Επίσημο bulk dataset CC BY 3.0· pin έκδοσης, attribution, αβεβαιότητα θέσης και χρονολόγησης. |
| EXT-02 | Natural Earth — https://www.naturalearthdata.com/ | Επιβεβαίωση όρων public domain για επιλεγμένο πακέτο, offline υπόβαθρο σύγχρονων γεωμετριών, όχι επινοημένα αρχαία σύνορα. |
| EXT-03 | Wikidata — https://www.wikidata.org/wiki/Wikidata:Data_access | Dumps ή επίσημα API με User-Agent/όρια. Έλεγχος CC0 για δομημένα δεδομένα, QIDs, qualifiers, reference URLs, όχι άκριτη συγχώνευση ομωνύμων. |
| EXT-04 | Wikimedia Commons | Έλεγχος ανά αρχείο, δημιουργός, attribution, αρχική πηγή, PD/CC0/CC BY/CC BY-SA και αντίστοιχες υποχρεώσεις. Άγνωστο/NC/ND/ARR αποκλεισμένο από δημόσια διανομή έως επιτρεπτή τεκμηρίωση. |
| EXT-05 | Met — https://metmuseum.github.io/ και https://www.metmuseum.org/hubs/open-access | Επίσημο Open Access dataset/API, μόνο επιλέξιμες εικόνες/μεταδεδομένα, object ID, isPublicDomain και άδεια ανά τεκμήριο. |
| EXT-06 | Smithsonian — https://www.si.edu/openaccess/devtools | Ανοικτά metadata και επιτρεπόμενο media, επίσημο API key αν απαιτηθεί, χωρίς συλλογή restricted media. |
| EXT-07 | Europeana — https://www.europeana.eu/ | Επίσημο API/dumps και όροι· metadata και rights statement του αντικειμένου χωριστά, key αν απαιτηθεί. |
| EXT-08 | NASA/USNO — https://eclipse.gsfc.nasa.gov/ και https://aa.usno.navy.mil/ | Ανεξάρτητα reference events/χρονολογίες/θέσεις, έλεγχος ακριβών σελίδων, επιστημονική διασταύρωση, δικαιώματα εικόνων χωριστά. |
| EXT-09 | Εθνικές/κλαδικές αργίες | Ελλάδα/Κύπρος: πραγματικά επίσημα δημοσιευμένα ημερολόγια και νομοθεσία, έτη ισχύος, περιφερειακά/κλαδικά προφίλ, όχι αυθαίρετες προβλέψεις. |
| EXT-10 | Συναξαριστής και εκκλησιαστικά ημερολόγια | 3450 καταχωρίσεις με μη τεκμηριωμένο δικαίωμα αναδιανομής. Επικοινωνία/άδεια ή νόμιμη ανεξάρτητη επιμέλεια με τεκμηριωμένα δεδομένα. Όχι ισχυρισμός ολοκληρωμένων βίων. |
| EXT-11 | Υφιστάμενες εικόνες/ιστορικά κείμενα | 546 ομάδες πηγών προς έλεγχο, 18 υψηλής προτεραιότητας, 736 δηλώσεις άγνωστου δημιουργού, 3267 εικόνες συνολικά. Έλεγχος εκδόσεων, λεζάντας, attribution και σχετικών δικαιωμάτων βάσης δεδομένων. |
| EXT-12 | Πρόσθετα δημόσια αρχεία, πανεπιστήμια, βιβλιοθήκες/μουσεία | Έρευνα επαρκούς ιστορικής κάλυψης Ελλάδας/Κύπρου/παγκόσμιας ιστορίας. Επίσημο catalog ID, άδειες κειμένου/εικόνας, primary/secondary sources και provenance. Όχι μαζική αντιγραφή προστατευόμενων άρθρων. |
- Εξωτερικό blocker ανά πηγή: CAPTCHA/403/429/απαίτηση API key, πληρωμένη ή περιορισμένη πρόσβαση, ανεπαρκής άδεια, ασαφή δικαιώματα, μη διαθέσιμη πηγή, ελλιπής κάλυψη ή ανάγκη απάντησης φορέα. Διατήρηση πραγματικού μητρώου υποθέσεων και εναλλακτικών. Μην επινοείτε άδειες ή επαληθεύσεις. Επικοινωνία με φορείς προς έγκριση ιδιοκτήτη, όχι αυτόματη αποστολή χωρίς άδεια.
- Data pipeline εκτός runtime: επίσημα API/dumps πρώτα, documented access and robot rules, σταθερός αναγνωρίσιμος User-Agent, περιορισμός αιτημάτων/ταυτόχρονων λήψεων ανά host, cache με ETag/Last-Modified όπου επιτρέπεται, Retry-After για 429/503 και περιορισμένα retries, circuit breaker για επίμονα errors. Σε CAPTCHA/403/προστατευμένη πρόσβαση: παύση της αυτόματης λήψης, καταγραφή blocker, επίσημη εναλλακτική, αδειοδοτημένο API ή ρητή χειροκίνητη εισαγωγή αρχείου με δικαιώματα. Όχι CAPTCHA solving, spoofing, proxy/VPN rotation, απόκρυψη ταυτότητας ή παράκαμψη ορίων/γεωγραφικών αποκλεισμών.
- VPN: δεν απαιτείται τώρα. Το τοπικό VPN δεν αλλάζει το egress του GitHub-hosted VM ή των remote tools. Μόνο εφόσον συγκεκριμένος φορέας επιτρέπει/απαιτεί εξουσιοδοτημένο VPN ή εταιρική πρόσβαση, ειδοποίηση ιδιοκτήτη με πηγή/σκοπό/νόμιμο τρόπο. Μην ζητάτε κλειδιά/μυστικά μέσα στον κώδικα· CI Secrets ή ασφαλής εγκεκριμένη ρύθμιση.
- Χωριστά staging / reviewed / approved / release manifests με timestamps, hash και provenance. Validation schema, coverage, dedup, language, date/geography confidence, per-asset license, human review queue. Quarantine αβέβαιων πηγών, όχι διαγραφή πρωτοτύπων. CI release gate επιτρέπει μόνο εγκεκριμένο υλικό, ακόμη και αν η τεχνική έκδοση είναι πράσινη. Εφόσον δεν υπάρχει άδεια, νόμιμη αντικατάσταση ή αποκλεισμός του υλικού από τον διανεμόμενο installer. Δεν υπάρχει εγγυημένο χρονοδιάγραμμα εξωτερικής απάντησης.

### Σειρά μεγάλων passes μετά τη διεύρυνση του scope
Ενδεικτικά 18–22 τεχνικά passes (εύρος σχεδιασμού, όχι εγγύηση ούτε χρονική εκτίμηση), με εξωτερικές εργασίες πηγών/rights σε κάθε pass και επανακαταμέτρηση μετά από πραγματικά gates. Κάθε pass αφήνει ενιαίο roadmap, commit SHA, tests/CI status, ανοικτούς blockers.
| Pass | Παραδοτέο / πύλη αποδοχής |
|---|---|
| 1 | Απογραφή πραγματικού κώδικα και εξωτερικών πηγών, feature parity matrix, επιβεβαίωση PR #19, baseline metrics. |
| 2–3 | Κοινό Opsis.UI.Wpf: tokens, templates, controls, gallery, DPI/accessibility, κοινή έκδοση και CI. |
| 4–5 | WPF standalone shell, MVVM/services, πλοήγηση, themes, καθολική αναζήτηση, σημερινή επισκόπηση, settings/help/credits. |
| 6 | Ημερολογιακά εργαλεία, τεκμηριωμένες αργίες, UI parity και BCE όπου ασφαλές/τεκμηριωμένο. |
| 7 | Αστρονομία: WPF views, τοπικά φαινόμενα, αξιόπιστα reference tests, ακριβείς τοποθεσίες με προαιρετική χειροκίνητη είσοδο. |
| 8 | Προσωπικό/οικογενειακό ημερολόγιο, ICS, backup, ασφαλής τοπική αποθήκευση/προαιρετική προστασία, υπενθυμίσεις κλειστής εφαρμογής μόνο κατόπιν ενεργοποίησης. |
| 9 | Ιστορικές διασυνδέσεις, επαναχρησιμοποίηση ενεργού παραθύρου με ασφαλές IPC εφόσον χρειάζεται, κοινά IDs/πηγές, OPSIS/Crawler. |
| 10 | Εγκυκλοπαίδεια προσώπων: ασφαλής ταυτοποίηση, επιμέλεια, ανάγνωση και τεκμήρια. |
| 11 | Θεματικές χρονογραμμές, εκπαιδευτικά κουίζ, μετρημένη επαρκής κάλυψη verified events. |
| 12 | Ιδιωτική γενεαλογία, ασφαλής GEDCOM import/export και σχέσεις, no public feed. |
| 13–14 | Αρχαίος άτλας: επίσημα δεδομένα Pleiades/Natural Earth, offline map, χρονολογία, φίλτρα και credits, έλεγχος πλούτου/κάλυψης. |
| 15–16 | Μουσειακή συλλογή: επίσημα open datasets, media και άδειες ανά αντικείμενο, gallery, επιλογή και πλούτος δεδομένων. |
| 17 | Πλήρης ενοποίηση WPF UI/host/plugin/installer, δικαιώματα, upgrades, απομάκρυνση legacy μόνο μετά parity, performance/accessibility screenshots. |
| 18 | RC1, όλοι οι πραγματικοί έλεγχοι GitVM, συγκεντρωτική λίστα αποτυχιών και εξωτερικών blockers. |
| 19–22 | Διορθώσεις/επανάληψη όλων των gates, τελική έκδοση μόνο εφόσον υπάρχει τεχνική και νομική ετοιμότητα. Πρόσθετα passes εάν προκύψουν νέα δεδομένα ή περιορισμοί. |
- Μη συγχέετε τεχνική ολοκλήρωση με δικαιώματα/δεδομένα. Ο τελικός αριθμός passes μπορεί να μεταβληθεί. Δεν δημοσιεύεται δημόσιο release χωρίς ρητή έγκριση ιδιοκτήτη και κλειστά release blockers.

### Επίσημες τεχνικές αναφορές
- https://learn.microsoft.com/dotnet/desktop/wpf/whats-new/ — WPF .NET.
- https://learn.microsoft.com/dotnet/desktop/wpf/advanced/optimizing-performance-controls — virtualization/recycling, όχι αυτόματο data virtualization.
- https://learn.microsoft.com/dotnet/desktop/wpf/advanced/optimizing-performance-application-resources — shared resources.
- https://learn.microsoft.com/windows/apps/design/basics/ — navigation, hierarchy, commands (design reference, όχι WinUI dependency).
- https://www.mediawiki.org/wiki/API:Etiquette/en και https://www.wikidata.org/wiki/Wikidata:Data_access — εγκεκριμένη πρόσβαση και όρια.


### GIGA PASS 1 — απογραφή και θεμέλια
- Πίνακας ισοδυναμίας: [WPF-PARITY-MATRIX-EL.md](WPF-PARITY-MATRIX-EL.md), 14 ομάδες. Το widget API επιστρέφει WinForms Control, απαιτεί συντονισμό host για native WPF.
- Μητρώο 12 εξωτερικών workstreams: tools/source-register.json, offline validator και regression tests. Όλες οι πηγές παραμένουν candidates, χωρίς εισαγωγή ή ανεξάρτητη αδειοδότηση.
- Κοινό Opsis.UI.Wpf: [PR #4](https://github.com/gs-applabs/Opsis.UI/pull/4), candidate SHA 84d4913021def8b63effd71535c2c0a71b6f38d9. Χρήση canonical έξι UI6 palettes και scoped controls. Αρχικοί CI έλεγχοι απέτυχαν χωρίς διαθέσιμα logs, ζητήθηκε rerun. Δεν πιστοποιείται ακόμη. Δεν ξεκινά cutover του WinForms.

### GIGA PASS 2 — κοινά WPF controls και προετοιμασία πρόσβασης
- Opsis.UI PR #4, SHA c6967f6f9a499eda410432c6850f9866e7ee8a02: προστέθηκαν toggle, check/radio, combo/list/tab/menu styles, σταθερό focus ring, recycling και smoke automation. Νέες εκτελέσεις CI απέτυχαν χωρίς ακόμη τεκμηριωμένη αιτία· δεν ενσωματώνονται στον παραγωγικό κώδικα πριν την πιστοποίηση.
- EXT-01/02: επαληθεύθηκαν οι επίσημες σελίδες https://pleiades.stoa.org/downloads και https://www.naturalearthdata.com/about/terms-of-use/ (28/11/2026). Pleiades CC BY 3.0, Natural Earth raster/vector public domain σύμφωνα με την επίσημη δήλωση. Δεν έχουν επιλεγεί, ληφθεί ή ελεγχθεί συγκεκριμένα archives. Κατάσταση pending, όχι approved.
- Προστέθηκε καθαρή offline πολιτική απόφασης για μελλοντικά εγκεκριμένα ingestion adapters (HTTP status, Retry-After, retry budget, stop σε CAPTCHA/401/403/407/451 και redirects). Δεν πραγματοποιεί αιτήματα ούτε παρακάμπτει προστασίες. Νέα tests στο Windows CI.
- PR #21 Windows gate παραμένει σε εξέλιξη κατά τον έλεγχο. Όλες οι προηγούμενες εκκρεμότητες διατηρούνται.

### GIGA PASS 3 — πρώτο WPF executable preview
- PR #21 Windows gate 46164943595 επιτυχές, 369 βασικές δοκιμές και 6 source-register tests, 779 ms WinForms startup. Fast-forward στη βάση. PR #22 υπό πιστοποίηση.
- Νέο ξεχωριστό WPF desktop preview: src/Chronikologio.Wpf, πραγματικό DayStore, ημερομηνία, φίλτρα ημέρας, split detail/evidence και κοινές παλέτες. Δεν είναι ακόμη λειτουργική ισοδυναμία. Βλ. WPF-PREVIEW-EL.md.
- Χρησιμοποιείται ακριβές upstream source snapshot Opsis.UI PR #4 c6967f6f9a499eda410432c6850f9866e7ee8a02 με MIT και τεκμηρίωση pin, χωρίς δεύτερο μηχανισμό styles. Upstream CI αποτυχίες χωρίς logs παραμένουν blocker. Προστέθηκε ανεξάρτητο Windows WPF build/smoke/captures. Όχι αλλαγή installer, host, release ή απώλεια παλαιού UI. Όλα τα υπόλοιπα workstreams διατηρούνται.

### GIGA PASS 4 — WPF ημερολογιακά εργαλεία
- PR #22 Windows CI 46165230103 επιτυχές και ενσωματώθηκε. PR #23 WPF gate 46165973002 επιτυχές, build 0 warnings/0 errors, 6 πραγματικά captures artifact 15271069672. Legacy gates σε εξέλιξη κατά τον έλεγχο. Upstream Opsis.UI ανεξάρτητο CI παραμένει blocker· το pinned snapshot μεταγλωττίστηκε στο Χρονολόγιο.
- Νέα lazy WPF σελίδα CalendarWorkspace: 5 ημερολόγια, αυστηρή χειροκίνητη ημερομηνία, διάστημα, ISO, επέτειος, καθημερινές, προφίλ GR/CY και περιορισμένη κάλυψη ετών από υπάρχον Core. Καμία νέα ημερολογιακή λογική. Νέα smoke assertions και 12 captures. Δεν προστέθηκε BCE ή ανεξάρτητη επαλήθευση αργιών. Όλα τα προηγούμενα workstreams διατηρούνται.

### GIGA PASS 5 — multi-workspace WPF migration
- PR #24 WPF gate 46166308262 green, 12 captures artifact 15271946629. Legacy Windows/package gates pending at observation. PR #23 WPF and package green, Windows pending. Do not fast-forward unverified stacked heads.
- New WPF workspaces: astronomy daily/annual local/global eclipses, history catalogue with region/year/kind/verification filters and 100-record pages, evidence links and source viewer, verified-only quiz, personal CRUD with revision-aware JSON backup/merge and restricted ICS import/export plus 7-day summary. Existing Core reused; new WPF source only. Private preview separate path, test temp path. Optional bounded transitions, scrollbar sidebar, disposal/cancellation on navigation. Fifteen captures and smoke pending. Missing: full EL/EN and GR/CY parity, monthly/yearly calendar, images, settings and host compatibility, full ICS, startup reminders, WPF deep link activation, user-facing testing and further design controls; atlas/museum/source rights and all other prior workstreams remain.

- Συμπληρώθηκαν WPF name-day/etymology projection, strict explicit preview entry arguments, πραγματικό ιστορικό ID smoke, ιδιωτικό backup/ICS roundtrip fixture. Η παραγωγική καταχώριση πρωτοκόλλου δεν τροποποιήθηκε.

### GIGA PASS 6
- PR #24 all 3 gates green and integrated; PR #25 WPF gate 46166729570 green, 0 warnings/errors, 15 captures artifact 15271942511. Remaining legacy gates pending at observation.
- Month/year browser and selected day summary; region reload GR/CY; partial shell EL/EN and existing Core translations; isolated persisted preview settings; on-demand bounded selected image viewer with original recorded credits, no claims of cleared rights. Reuses existing SkiaSharp version, DayStore and shared theme. Tests for leap date, preferences persistence, real image decode, 17 captures. Full localization, rich UI, image galleries, rights, production migration and all other prior workstreams remain open.

- Προστέθηκε καθολική ακριβής αναζήτηση ονόματος/παραλλαγής μέσω DayStore.FindName, χωρίς δεύτερο index. Εμφάνιση ετυμολογίας, ημερομηνιών και πλοήγηση στην ημέρα. Διευκρίνιση για κινητές εορτές. Ημερολογιακό προφίλ ακολουθεί την επιλεγμένη χώρα. 18 προγραμματισμένα captures. Εκκρεμεί πλήρης global search όλων των κατηγοριών και EL/EN όλων των εργαλείων.

### GIGA PASS 7 — genealogy preview and global search
- PR #25 all 3 gates green and integrated to fix/performance-security-audit, SHA c952a12bb679a718937c6898a7315abae6667aa5. PR #26 gates queued when checked.
- GEDCOM bounded read-only UTF-8 subset, literal date labels, explicit families and parent/child/co-parent navigation, reject invalid references and ancestry cycles. No persistence or external attachments. New Core tests + WPF smoke. Editing, graphical tree, export and full GEDCOM support remain pending.
- Public global search across history, people, feast titles and name variants, capped per category, exact historical ID, navigation, Ctrl+K. No private data index. Full ranking/performance, movable feast coverage and tool localization pending.
- Candidate atlas versions selected from official pages: Pleiades 4.1 (28 May 2025), https://pleiades.stoa.org/downloads ; Natural Earth 1:50m coastline and land v4.0.0, https://www.naturalearthdata.com/downloads/50m-physical-vectors/ . Archive bytes, checksum, specific attribution and rights approval not established. No dataset imported. All other source/access/rights and prior workstreams remain open.

### GIGA PASS 8 — remediation, atlas reader and family navigation
- Integrated SHA c952a12bb679a718937c6898a7315abae6667aa5 / 280 commits: all five integration gates green (46167581299, 46167581257, 46167581296, 46167581311, 46167581252). PR26 WPF failed CS0104 Calendar ambiguity; PR27 same and source-register regression (pending license evidence incorrectly sufficient after version pin). Fixed ambiguity and approval schema requiring archive SHA256, reviewer, exact artifact and attribution. New positive/negative tests; no actual source approved. PR26/27 not integrated independently.
- Pleiades v4.1 upstream README inspected, https://github.com/isawnyu/pleiades.datasets/blob/v4.1/data/gis/README.md ; release reports 41,480 place resources, not locally counted. Actual bounded places.csv parser, strict UTF-8, coordinates, unique URI, historical bounds, SHA-256, search and WPF local preview, synthetic regression cases only. Full archive, licenses/contributor records, coordinate uncertainty detail, maps and offline bundled atlas remain pending. No claim data imported or release-approved.
- Family relationship clickable groups with bounded controls, private read-only. Full editable/persistent tree and export remain open. No installer cutover or new public release. All previous workstreams remain.

### GIGA PASS 9 — atlas map, museum and actual staging gate
- PR28 exact SHA 9a9b300277be56d1b0241131f411556276d4fe9f certified: 280 Core + 94 plugin tests, all five gates green (46219543860,46219543814,46219543853,46219543757,46219543784); integrated. 21 WPF captures artifact 15293346715. WinForms startup 1043ms; continue monitoring.
- Added local WGS84 shapefile PolyLine reader with geometry limits, map grid/zoom/selected center/reset/uncertainty markers. No automatic ancient borders. Local modern coastline only with user CRS confirmation. Met museum preview JSON reader, strict object ID, public-domain-only inclusion, official host validation, query/department filter, credits, copy source. Synthetic Core and WPF tests; 22 captures expected. Full gallery, image files, more datasets and historical map layers pending.
- Official Met API docs inspected 29/11/2026, v1.1 search replaces retired v1 search, bounded staging workflow downloads public source candidates (Pleiades v4.1 GIS archive path from upstream README; Natural Earth 50m CDN candidate, official page link could not be fetched in browser; Met <=8 object records). No redirects or automatic retries, record HTTP restrictions and Retry-After. Staged data verified with Core only on successful acquisition, report artifact only. No rights approval or release packaging. Candidate versions and hashes require actual review. No VPN needed. All prior workstreams remain.

### Cultural data integration
- PR29 all five technical gates passed; source staging run 46228717660 failed only at acquisition because prior Pleiades raw path returned HTTP 404. Coastline archive SHA 640f805509b822f57f4840a2e18d9ff2412cf1cf6976124701c2789436166fde; 8 Met records JSON SHA e799bb34b4511678d90580c07a2ac5086dedded6bdd1c5b1ca47b1ebeef5433e. Previous workflow only retained report and skipped validation. No approval claimed.
- Correct publisher rolling GIS URL from https://pleiades.stoa.org/downloads and https://atlantides.org/downloads/pleiades/gis/ ; not mislabeled as fixed v4.1. Independent per-source Core validation, exact-byte hashes, retained development pack artifact, WPF automatic offline loading from sibling cultural-data directory, no legacy installer/public release. Terms: Pleiades CC BY 3.0 with original provenance; Natural Earth public domain; Met eligible metadata CC0. Full attribution review and production release approval remain. All other roadmap items remain.

### Cultural snapshot retention
- Run 46230967404: all three downloads succeeded, Pleiades actual parser rejected header; Natural Earth 1429 polylines and Met 8 objects parsed and actual WPF pack smoke passed. Artifact 15297119473 independently downloaded and both file SHA256 values verified. Exact Met bytes stored in cultural-data/met.json, git blob fb9a75214cd154a0e58014ab55d7ab300c2f1357. Coastline binary one-time same-repository GitVM import pinned to existing artifact and expected hashes; branch update requires successful push, not yet confirmed. No release approval. Source-register regression fixtures now explicitly reset mutable blocker fields. Pleiades actual header diagnostic added, no speculative parser changes. All earlier roadmap items retained.
