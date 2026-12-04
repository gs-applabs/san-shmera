# FINAL — οκτώ συνεδρίες (στόχος, όχι εγγύηση)

Η τεχνική πιστοποίηση και η έγκριση διανομής είναι ξεχωριστές. Ο υπάρχων πλήρης preview δεν είναι δημόσια rights-cleared έκδοση. Δεν αφαιρούμε αρχικά δεδομένα, δεν αλλάζουμε σιωπηρά scope, δεν δημοσιεύουμε release χωρίς έγκριση ιδιοκτήτη.

| Sprint | Παραδοτέο | Κριτήριο εξόδου |
|---|---|---|
| 1 | Freeze πιστοποιημένης βάσης, inventory όλου του περιεχομένου, νέα καταχώριση κύκλου | Ακριβή hashes, scope report, CI και σαφής λίστα blockers |
| 2 | Αξιολόγηση πραγματικού packaged payload, πολιτική περιορισμένου υποψηφίου | Μη καταστροφικό staging, ακριβής allowlist, έλεγχος media/text packs, έγκριση scope από ιδιοκτήτη |
| 3 | WPF parity, EL/EN, GR/CY, keyboard/accessibility, manual test bundle | Ενημερωμένη matrix με αποδεικτικά, φυσικές δοκιμές ή ρητό blocker |
| 4 | Πολιτιστικά modules: atlas, museum, πρόσωπα, χρονογραμμές, γενεαλογία | Έλεγχοι πραγματικών δεδομένων, τεκμηριωμένο scope και αποκλεισμός μη επιβεβαιωμένων ισχυρισμών |
| 5 | OPSIS integration, ABI, update, startup, private calendar/ICS regression | Exact Windows/host gates, χωρίς απώλεια δεδομένων |
| 6 | Installer RC, upgrade/uninstall, καθαρή εγκατάσταση, resources | Exact installed E2E, SHA256, backup/rollback checks |
| 7 | Ενιαία regression, scope/licence review, release notes και handoff | Όλες οι τεχνικές πύλες σε ένα ακριβές SHA, open external items καταγεγραμμένα |
| 8 | Final acceptance και υποψήφιος installer | Τεχνικά πιστοποιημένος RC, τεκμηριωμένη δημόσια διάθεση μόνο με ρητή έγκριση |

Δύο επιπλέον συνεδρίες μόνο για πραγματικές αποτυχίες ή εξωτερικά blockers που μπορούν να λυθούν τεχνικά. Δεν θεωρείται δεδομένη η άδεια Synaxarion (3450 rows), η έγκριση εικόνων, η ανεξάρτητη επιμέλεια ή φυσικός έλεγχος. Συνεχίζονται οι bounded Commons cycles παράλληλα με τα υπόλοιπα sprint. Τα ποσοστά αναφέρονται σε μετρήσιμα gates, όχι αυθαίρετη συνολική ολοκλήρωση.
