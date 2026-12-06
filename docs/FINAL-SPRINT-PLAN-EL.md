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

## Παράλληλο P0 — επιτάχυνση πιστοποίησης πόρων και δικαιωμάτων (04/12/2026)

Εφαρμόζεται παράλληλα στα sprint 3–8, χωρίς διακοπή WPF/host/installer και χωρίς αλλαγή των αρχικών δεδομένων. Baseline του roadmap στο sprint 2: 3.541 αρχεία (3.278 image/metadata, 251 άλλα, 12 Synaxarion / 3.450 rows), 213/591 τεχνικές συγκρίσεις σε 200 σελίδες, 378 εκκρεμείς, μηδέν καταγεγραμμένες dispositions. Τα counts είναι checkpoint, όχι live release approvals. Αξιοποίηση υπαρχόντων queue, ledger, workbench, cycle registry και payload audit αντί δεύτερων μηχανισμών.

| Sprint | Παράλληλο παραδοτέο P0 | Απόδειξη / έξοδος |
|---|---|---|
| 3 | Πλήρης inventory build/publish/embedded resources (WPF .g.resources/BAML, .resx, satellite DLL, icons/fonts/audio/video, dependencies, bundles), ομαδοποίηση δικαιωμάτων χωρίς απώλεια ανά αρχείο | Exact build SHA, logical names, hash/length, origin mapping, explicit unknowns. Read-only static PE/metadata/ResourceReader.GetResourceData; όχι εκτέλεση assemblies ή deserialization άγνωστων objects. |
| 4 | Εκκαθάριση Commons high-risk πρώτα, attribution και identity workbench, cultural source reviews και αίτημα άδειας Synaxarion έτοιμο για αποστολή από owner | Τεκμηριωμένες ανά asset/group προτάσεις, pinned evidence και νόμιμη εναλλακτική. Μη αποστολή χωρίς εξουσιοδότηση. |
| 5 | Εναλλακτικές CC0/PD/CC BY πηγές, ανεξάρτητο εορτολόγιο/Συναξαριστής όπου επαληθεύεται, offline credits EL/EN και third-party notices | Ακριβή hashes, record-level provenance, source terms, separate DB rights, actual coverage/omissions. Καμία αντιγραφή περιορισμένου corpus ούτε ισχυρισμός πλήρων βίων. |
| 6 | Reviewed candidate: allowlist δεσμευμένη σε exact inventory και explicit owner scope decision, μη καταστροφική staging, πραγματικός installer | Ανεξάρτητος έλεγχος source→publish→packed→clean installed payload, συμπεριλαμβανομένων embedded resources και nested packs. Κανένα άγνωστο ή blocked byte στο public candidate. |
| 7 | Freeze υποψηφίου, offline replay retained evidence, τεχνική/νομική ανασκόπηση, regression negative fixtures | 100% inventory coverage και disposition στο πραγματικό διανεμόμενο σύνολο, μηδέν unresolved/blocked assets σε αυτό, attribution completeness, exact SHA CI + ξεχωριστή έγκριση διανομής. |
| 8 | Final acceptance μόνο εφόσον όλα τα προηγούμενα έχουν αποδειχθεί | Αν πλήρες corpus δεν έχει άδειες, διατήρηση πλήρους development baseline και μόνο ρητά εγκεκριμένη περιορισμένη υποψήφια έκδοση ή no release. |

### Μέθοδοι επιτάχυνσης και κανόνες
- 378/6 = 63 τεχνικές συγκρίσεις ανά εναπομένουσα συνεδρία ως αριθμητικός στόχος, όχι εγγύηση. Υφιστάμενοι κύκλοι απέδωσαν 19–50 tasks, συνεπώς μόνο το τρέχον download cadence δεν αρκεί εγγυημένα. Κράτησε αμετάβλητα τα όρια 2 serial batches, 24 pages/batch, 4 MiB shared, stop on provider error. Μην αυξάνεις αιτήματα ή χρησιμοποιείς παράλληλα identities/VPN για παράκαμψη. Αξιοποίησε ήδη pinned evidence offline, group exact hash + same source + same licence basis, και νόμιμες αντικαταστάσεις. Αν ένα task αντικατασταθεί/αποκλειστεί, μέτρα το χωριστά από technical comparison.
- Διαχωρισμός byte equality, decoded pixels, identity, authorship, licence, attribution, distribution decision. Διαφορετικά pixels (π.χ. lossy WebP) ούτε αποδεικνύουν ούτε αποκλείουν κοινή προέλευση. Προαιρετικό pHash/SSIM, resize/crop/orientation matching μόνο για triage, ποτέ automatic legal approval. Exact groups μπορούν να επαναχρησιμοποιούν κοινή απόδειξη, όχι να καλύπτουν cross-source conflicts ή διαφορετικές εκδόσεις.
- Fast lanes: CC0 / τεκμηριωμένο PD χωρίς πρόσθετους περιορισμούς, CC BY / CC BY-SA με πραγματικό δημιουργό ή επαληθευμένη απαιτούμενη αναφορά, licence version, source, changes και share-alike όπου απαιτείται. Unknown creator, NC/ND, mixed licence, third-party claims, privacy/cultural restrictions και source mismatch πάνε σε manual review ή νόμιμη αντικατάσταση/αποκλεισμό. Η MIT άδεια κώδικα δεν καλύπτει τρίτα δεδομένα. Όχι αυτόματη αποδοχή βάσει license label ή AI score.
- Ελεύθερες πηγές χωρίς υποχρεωτικό API key: Met CC0 eligible media/data https://www.metmuseum.org/policies/frequently-asked-questions-image-and-data-resources ; Pleiades CC BY 3.0 https://pleiades.stoa.org/downloads ; Natural Earth PD raster/vector https://www.naturalearthdata.com/about/terms-of-use/ ; Smithsonian CC0 eligible assets μέσω επίσημων open downloads/δημόσιων bulk exports όπου διαθέσιμα https://www.si.edu/openaccess/faq ; Europeana CC0 metadata, media ξεχωριστά ανά edm:rights https://www.europeana.eu/en/rights/terms-of-use . Pin exact artifacts, check item-specific terms and rights. No assumed API keys.
- Synaxarion: δύο παράλληλες διαδρομές: (A) ρητή γραπτή άδεια από πραγματικούς δικαιούχους για offline bundling, αναπαραγωγή/διανομή, τυχόν επεξεργασία/μετάφραση, ενημερώσεις, εμπορική και μη εμπορική χρήση, γεωγραφικό scope και attribution· (B) ανεξάρτητη σύνταξη από επαληθευμένες ανοικτές/PD πρωτογενείς πηγές χωρίς αντιγραφή έκφρασης ή ουσιώδους επιλογής/διάταξης προστατευμένης βάσης. Διαχωρισμός ονομάτων/ημερομηνιών από βίους, μετάφραση, φωτογραφίες, βάση. Μέχρι τεκμηρίωση, 12 αρχεία blocked για public package. No external reply assumed.
- Ελληνικό/ΕΕ πλαίσιο: Ν. 2121/1993 https://library.opi.gr/n-2121-1993/ ; γενικός κανόνας 70 έτη μετά θάνατο δημιουργού, με εξαιρέσεις, ξεχωριστά database/reproduction rights και ηθικά δικαιώματα. Commons https://commons.wikimedia.org/wiki/Commons:Reusing_content_outside_Wikimedia/en ; CC https://creativecommons.org/reusing-cc-licensed-content/ . Τεχνική τεκμηρίωση δεν είναι νομική γνωμοδότηση.
- Release gate: ανεξάρτητη σύγκριση actual installer/installed bytes, exact allowlist και licenses/credits. Αποτυχία για άγνωστα αρχεία/embedded entries, path ambiguity, missing hash, stale approval, extra bytes, nested unapproved assets, absent obligations, restricted corpus. Να μη σπάσει offline navigation όταν λείπει περιεχόμενο: explicit coverage/empty state, no hidden fallback to restricted data.
- Dashboard ανά pass: total inventory by scope, examined technical tasks, identity-supported/rejected/pending, rights-reviewed/eligible/blocked, replacements/exclusions, verified included resources, attribution coverage, exact CI SHA. Μην παρουσιάζεις exclusions ως clearance του πλήρους corpus. Στόχος 100% ελέγχου του διανεμόμενου συνόλου, όχι αυθαίρετο 100% δικαιωμάτων για τα αρχικά δεδομένα.

Δεν αποτελεί έγκριση scope, δικαιωμάτων, νέου installer ή δημόσιας έκδοσης. Ο ιδιοκτήτης αποφασίζει ρητά για περιορισμένη έκδοση και τυχόν νομική αξιολόγηση. Η τεχνική εφαρμογή και πιστοποίηση των ανωτέρω παραμένει προς εκτέλεση στα επόμενα passes.


## FINAL rights closure — maximum five further passes (owner direction 04/12/2026)

1. Exact restricted-scope rehearsal and installed byte evidence (current).
2. Grouped source/rights evidence review, package notices and transformed-resource mapping; prioritize decisions over new inventory tools.
3. Independent lawful alternatives and attribution; restricted material remains excluded from any proposed public scope absent verified rights.
4. Exact reviewed scope candidate, packaged/installed verification and negative checks.
5. Final exact CI, release recommendation and explicit owner decision. If approval or rights cannot be established, no public release; preserve development baseline and clearly distinguish technical completion from rights clearance.

This is the maximum further technical-session budget, not a promise of third-party authorization. Keep provider limits unchanged; do not silently change the original scope or corpus.
