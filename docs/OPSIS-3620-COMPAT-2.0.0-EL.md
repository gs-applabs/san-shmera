# ΧΡΟΝΙΚΟΛΟΓΙΟ 2.0.0 — συμβατότητα με OPSIS 3.0.0.3620 (10/12/2026)

Κλάδος `release/2.0.0-opsis-3620` = `integration/2.0.0-r3-next15` (f76fbf5) + η αντικατάσταση της λίστας αγίων (Βικιπαίδεια, CC BY-SA 4.0).

## Τοπικοί έλεγχοι (Windows 11, .NET SDK 11.0.100)

| Έλεγχος | Αποτέλεσμα |
|---|---|
| Core / Plugin tests | 455/455, 95/95 |
| Hybrid-31 (Pillow 13.0.0· το CI χρησιμοποιεί 12.2.0), WPF smoke loose και packed | PASS |
| `tools/check-plugin-package-abi.ps1` | AssemblyVersion/FileVersion 1.0.0.0, προϊόν 2.0.0, Opsis.UI 0.6.1.0 (SHA 73348D68…) |
| Contract DLL = εκείνο του host | SHA 514F2A3E… ίδιο |
| Host από tag v3.0.0.3620 (d2212b7), απομονωμένο `OPSIS_APPDATA`, μόνο το ZIP του plugin | `replaced=True`, `chronikologio@2.0.0`, ABI 1.0.0.0, ροή `san-simera` |
| Το δημοσιευμένο 1.2.1 στον ίδιο host | δεν φορτώνεται: «ABI 1.2.1.0 (3.0.0.3620 requires 1.0.0.0)» |

Δεν έγινε: εγκατάσταση σε αυτόν τον υπολογιστή, ταυτόχρονος έλεγχος με Crawler/Media Suite, φυσικοί έλεγχοι UI.

## Εμπόδια πριν από δημοσίευση

1. Ρητή αποδοχή της άδειας CC BY-SA 4.0 για τη λίστα αγίων και έλεγχος δείγματος της αντιστοίχισης βίων (`docs/SAINTS-LIST-REPLACEMENT-EL.md`).
2. Δικαιώματα υπόλοιπου υλικού (εκκρεμείς συγκρίσεις εικόνων)· το Hybrid-31 είναι μόνο για έλεγχο, όχι νομική έγκριση.
3. Φυσική αποδοχή 0/9.
4. Production cutover: ο installer έχει ακόμη την απομονωμένη ταυτότητα Heritage Preview.
5. Το draft v2.0.0 στοχεύει ακόμη το a0e08b8: πριν από Publish πρέπει να αλλάξει στο εγκεκριμένο commit.
6. Το lock του Opsis (`suite/ecosystem-lock.json`) δείχνει ακόμη το v1.2.1· η αποτυχία «Published plugin ABI mismatch» μένει ώσπου να δημοσιευτεί συμβατό ZIP (2.0.0 ή 1.2.2) και να ενημερωθεί το lock.

## Παρατηρήσεις (δεν διορθώθηκαν εδώ)

- Στο μέγεθος 420×340 της διαγνωστικής του host οι αριθμοί του μηνιαίου πλέγματος επικαλύπτονται (το panel θέλει ύψος ≥300 στο περιεχόμενο).
- Τα τεστ του plugin γράφουν στα πραγματικά `%LocalAppData%\Opsis\feeds` και `%AppData%\Chronikologio\plugin.log` του χρήστη.
- Τα commits εμφάνισης του installer στο `main` (λογότυπα GS App Labs) δεν υπάρχουν στη γραμμή 2.0.0.
