# ΧΡΟΝΙΚΟΛΟΓΙΟ 2.0.0 — υποψήφια τελική έκδοση / Final candidate (DRAFT)

**Μη δημοσιευμένο draft. Δεν αποτελεί ακόμη διαθέσιμη δημόσια έκδοση ή έγκριση διανομής.**

- Πιστοποιημένη βάση Alpha 3: 658f404cf3399793d857ef7182414e7ff80d601f, 40/40 εκτελέσεις CI επιτυχείς στις 06/12/2026.
- WPF και plugin product version: 2.0.0. WPF FileVersion 2.0.0.4 (αύξηση από alpha.3), OPSIS numeric version 2.0.0, plugin ABI/FileVersion 1.0.0.0, Opsis.UI.Wpf >=0.6.1.
- Hybrid-31: 31/31 πραγματικά WebP στις θέσεις στόχου, 25 αρχειακές θέσεις (ίδιο καρέ Τίτο σε δύο εγγραφές), 6 σαφώς σημειωμένες πρωτότυπες ημερολογιακές εικονογραφήσεις. GR/CY και WPF loose/packed έχουν πιστοποιηθεί στην προηγούμενη βάση. Το νέο build εφαρμόζει Hybrid-31 στο staged data και όχι στο πρωτότυπο corpus.
- Εσωτερική δοκιμή Windows: καθαρή εγκατάσταση Alpha 3, αναβάθμιση 2.0.0, exact packed payload, reminders, ιδιωτικό ημερολόγιο/ρυθμίσεις, reinstall/uninstall, δεκάλεπτος έλεγχος πόρων και plugin ABI. Δεν ανεβαίνουν εκτελέσιμα ή πλήρες corpus σε release ή νέο Actions artifact.
- Ο παλαιός WinForms 1.2.1 παραμένει χωριστός. Το WPF χρησιμοποιεί το απομονωμένο AppId/filename του Heritage Preview έως ότου εγκριθεί ρητά το production installer cutover. Δεν αλλάζει η δημοσιευμένη v1.2.1.

## Υποχρεωτικά πριν από Publish

1. Επιτυχής πιστοποίηση του ακριβούς νέου 2.0.0 commit και πραγματικών binaries.
2. Φυσικός έλεγχος UI και ταυτόχρονος εγκατεστημένος OPSIS/Crawler (9/9 πραγματικά αποτελέσματα, όχι runner inference).
3. Επιβεβαιωμένα δικαιώματα, πλήρης απόφαση για το τελικό διανεμόμενο scope, άδειες/attribution, μηδέν μη εγκεκριμένοι πόροι στο ακριβές installer/installed payload. Τα 12 legacy Synaxarion αρχεία / 3450 rows παραμένουν blocked· 331 τεχνικές συγκρίσεις εικόνων εκκρεμούν βάσει προηγούμενου μητρώου. Hybrid-31 δεν θεραπεύει αυτομάτως τα υπόλοιπα δικαιώματα.
4. Έγκριση τελικού installer και migration/production identity. Καμία αυτόματη δημοσίευση, tagging production, merge main ή upload release assets σε αυτό το workflow.

English: draft metadata only, stable-numbered candidate under validation; no binary assets, no public distribution, no claim of full rights clearance. The previous public version remains unchanged.
