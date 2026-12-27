# Changelog / Ιστορικό εκδόσεων

Κάθε έκδοση με όσα άλλαξαν, από την πιο πρόσφατη. (The release notes are in Greek, the language of the app.)

## Επόμενη έκδοση (δεν έχει κυκλοφορήσει)

- Αυστηρή επαλήθευση των ακριβών bytes του αρχικού GEDCOM (ακόμη και του BOM) πριν από αντιγραφή, χωρίς αλλαγή της συμβατότητας του κρυπτογραφημένου σημειωματαρίου.

<!-- R5-CONTINUITY {"id":"R5-CHR-03-EXACT-GEDCOM-BYTE-IDENTITY-20261227","baseline":"96c60b25caf6dec560dbacb26c029ab614218df3","requirements":["CHR-03","CORE-04"],"existing":["GedcomPreview.Read/CopyVerifiedOriginal","GenealogyWorkspace import passes GedcomPreview.Read","Existing lossless copy regression and encrypted notebook text identity"],"delta":"Separate exact raw-byte identity from existing notebook text fingerprint, reject BOM-only changes and parse-only documents when exporting original, ensure allocated copy buffer is zeroed on read failures as well as write failures.","paths":["src/Chronikologio.Core/GedcomPreview.cs","tests/Chronikologio.Core.Tests/GedcomPreviewTests.cs","CHANGELOG.md"],"preserve":["Read-only GEDCOM preview","Existing encrypted notebook compatibility","Explicit private copy and no overwrite","No temporary plaintext copy or new data source"],"design":"Nonvisual correction of the existing verified export; no new dialog or duplicate export owner.","tests":"Extend existing deterministic file-copy regression for BOM-only changes and parse-only admission. Source anchors checked; tests authored, not executed.","limitations":"Original-copy export only, not full editable GEDCOM round-trip. Failed writes may still leave an incomplete new file; native acceptance pending."} -->

- Οκτώ επιμελημένες δίγλωσσες μουσειακές εκθέσεις με αφηγήσεις, 39 πραγματικά αντικείμενα Met και έλεγχο τοπικών εικόνων.

<!-- R5-CONTINUITY {"id":"R45-CHR-04-EIGHT-CURATED-EXHIBITIONS-20261227","baseline":"1dc201f88dbc1083f8a20d3518b34ce330cf4d5d","requirements":["CHR-02","R45-CHR-04"],"existing":"Virtual exhibition filters and source-pinned base 8 + review expansion 31 objects, local image index.","delta":"Eight original bilingual authored thematic exhibitions, explicit stop order and narrative for every selected real Met object; source URL, date, material, credit, intro and conclusion. All 39 object IDs covered; shared objects reused transparently between themes. Native chooser and existing exhibition renderer, exact snapshot/hash and image-source gate, help, actual retained-file regression.","tests":"Regression authored against existing pinned data; native acceptance and rights decision pending, no certification run.","limitations":"Review-only corpus, no rights clearance/public release claim; no full CHR-02 closure until 12 historical journeys, 6 heritage collections and acceptance complete."} -->

- Διαδραστικός γράφος κοινών παραπομπών με κόμβους πηγών και συνδεδεμένες εγγραφές.

<!-- R5-CONTINUITY {"id":"R5-CHR-CITATION-GRAPH-20261227","baseline":"8aa690b42e4818bbf6ec9315b30c4cb85979fc38","requirements":["CHR-01","R45-CHR-01"],"existing":"Exact shared-source lookup was a flat paged list.","delta":"Typed citation-node projection and interactive source selection, root card and connected record navigation in existing native dialog; regression and bilingual help.","design":"Reuse catalogue and exact HTTPS equality; no inferred historical relations.","tests":"Core regression authored; not executed.","paths":["src/Chronikologio.Core/HistoryCatalog.cs","src/Chronikologio.Wpf/HistoryWorkspace.cs","tests/Chronikologio.Core.Tests/HistoryCatalogTests.cs","src/Chronikologio.Wpf/HelpWorkspace.cs"],"limitations":"Citation graph only, not a fully curated semantic historical graph; native acceptance pending."} -->

- Ρητή δημιουργία επαληθευμένου αντιγράφου του αρχικού GEDCOM χωρίς απώλεια μη υποστηριζόμενων πεδίων.

<!-- R5-CONTINUITY {"id":"R5-CHR-VERIFIED-LOSSLESS-GEDCOM-COPY-20261227","baseline":"be913bd2940d8f909f1833f5bf56d3fe9e242e4e","requirements":["CHR-03"],"existing":"Private read-only preview discards unsupported fields and normalized name slashes, so serializing its records would silently lose data.","delta":"Add explicitly consented original byte-copy export, validate reselected source against admitted fingerprint before write, new destination only, no notes and no automatic persistence. Native bilingual controls and help; test unsupported field/BOM retention, changed source and overwrite refusal.","design":"Reuse strict GEDCOM parser; do not generate or infer family roles. Preserve exact selected source bytes.","tests":"Regression authored not executed.","paths":["src/Chronikologio.Core/GedcomPreview.cs","src/Chronikologio.Wpf/GenealogyWorkspace.cs","tests/Chronikologio.Core.Tests/GedcomPreviewTests.cs","src/Chronikologio.Wpf/HelpWorkspace.cs"],"preserve":["Stable OPSIS.UI","Private read-only preview","Encrypted notebook separate","No release change"],"limitations":"Verified original copy, not edited GEDCOM round-trip. Fingerprint identifies admitted text excluding BOM; explicit copy is unencrypted, write failure can leave incomplete new destination. Full editing/round-trip and native acceptance outstanding."} -->

- Επιλογή κάθε προσώπου μιας ομαδικής ένδειξης γενεαλογικού ελέγχου.

<!-- R5-CONTINUITY {"id":"R5-CHR-REVIEW-MEMBER-NAVIGATION-20261227","baseline":"0023d136bd6d200605df6434bd424b641a72b823","requirements":["CHR-03"],"existing":"Review opens only first person in a grouped finding.","delta":"Native two-list selection allows navigation to each recorded person with no merge or edit; update bilingual help.","design":"Reuse existing findings and private person navigation.","tests":"Source reviewed; WPF acceptance not run.","paths":["src/Chronikologio.Wpf/GenealogyWorkspace.cs","src/Chronikologio.Wpf/HelpWorkspace.cs"],"preserve":["Private GEDCOM","Stable OPSIS.UI","No release change"],"limitations":"No new certification."} -->

- Έλεγχος πλήρων Γρηγοριανών γενεαλογικών ημερομηνιών και αντιφατικής σειράς γέννησης/θανάτου χωρίς αλλαγή των αρχικών δεδομένων.

<!-- R5-CONTINUITY {"id":"R5-CHR-GENEALOGY-CALENDAR-REVIEW-20261227","baseline":"6cab82a7195c07872dd86a56dd406bc6204458ca","requirements":["CHR-03","CORE-04"],"existing":"Private genealogy review compares literal names/dates and explicit relationships; no calendar validation.","delta":"Add conservative full Gregorian date checks from 1583 including leap-year/day bounds and death before birth. Preserve original date text; incomplete, uncertain and unsupported calendars are not compared. Add bilingual findings/help and nine regression cases.","design":"Reuse existing private review and DateOnly; no storage or external data.","tests":"Source anchors checked; new tests authored but not executed.","paths":["src/Chronikologio.Core/GenealogyReview.cs","src/Chronikologio.Wpf/GenealogyWorkspace.cs","tests/Chronikologio.Core.Tests/GedcomPreviewTests.cs","src/Chronikologio.Wpf/HelpWorkspace.cs"],"preserve":["Stable OPSIS.UI","Private GEDCOM","Existing encrypted notebook","No release change"],"limitations":"Not a full GEDCOM date parser, calendar conversion or DST verification. No inference of historical calendar adoption. Native acceptance pending."} -->

- Προαιρετική μόνιμη κρυπτογραφημένη αποθήκευση ιδιωτικών γενεαλογικών σημειώσεων και αναφορών σε χωριστό αρχείο, δεσμευμένο στο ίδιο GEDCOM, χωρίς τροποποίηση ή εξαγωγή του GEDCOM.

<!-- R5-CONTINUITY {"id":"R5-CHR-ENCRYPTED-PRIVATE-NOTEBOOK-20261227","baseline":"e905128c0f0bb9a6f6dac79703042820d7806511","requirements":["CHR-03","CORE-04"],"existing":"Private per-person notes and evidence references are session-only. GEDCOM is read-only and has no automatic persistence.","delta":"Add explicit versioned encrypted notebook file using AES-256-GCM and PBKDF2-SHA256 600000 iterations, random salt/nonce, bounded authenticated load and exact admitted UTF-8 GEDCOM text binding inside ciphertext. New-file atomic save without overwrite; restore validates all IDs/notes before replacement. Native bilingual password/file dialogs and help; add wrong-password, different-document, tamper, preservation and round-trip regression.","design":"Reuse existing notebook and private import; no raw GEDCOM export, no automated network access, no private paths in status, no password recovery or background save. Managed strings are not guaranteed erased.","tests":"Source and anchors checked; new round-trip tests authored, not executed.","paths":["src/Chronikologio.Core/GedcomPreview.cs","src/Chronikologio.Core/GenealogySessionNotebook.cs","src/Chronikologio.Wpf/GenealogyWorkspace.cs","tests/Chronikologio.Core.Tests/GenealogyConnectionTests.cs","src/Chronikologio.Wpf/HelpWorkspace.cs","src/Chronikologio.Core/GenealogyEncryptedNotebook.cs"],"preserve":["Stable OPSIS.UI","Read-only GEDCOM","Session clear/dispose","Original data and rights hold","No publication"],"limitations":"Explicit encrypted note persistence only; full GEDCOM round-trip, calendar validation, curated collections and native acceptance remain outstanding. Encryption does not protect an unlocked session or compromised device."} -->

- Άτλαντας και ιστορική βιβλιοθήκη: διασύνδεση εγγραφών με την ίδια ακριβή καταγεγραμμένη πηγή HTTPS, χωριστά από την αναζήτηση ονόματος.

<!-- R5-CONTINUITY {"id":"R5-CHR-ATLAS-EXACT-SOURCE-RELATIONS-20261227","baseline":"ed296d1e1ddde5b85e1db81b3536a3179bb6ce05","requirements":["CHR-01","R45-CHR-01"],"existing":"Atlas cross-navigation uses place or author title as literal text. History catalogue has shared-source references between historical entries but lacks an explicit exact source query for a selected atlas record.","delta":"Add exact HTTPS source query to common history search predicate, preserving date/type/verification filters and pagination. Separate atlas action for shared recorded source with explicit caution, and reverse navigation by source address. Add regression for exact match, duplicate source, wrong prefix/scheme and date bounds.","design":"Reuse existing catalogue, atlas IDs, original references and source validation. No new historical facts, network acquisition or inferred relation edges.","tests":"Source anchors checked; extended deterministic tests and atlas smoke authored, not executed.","paths":["src/Chronikologio.Core/HistoryCatalog.cs","src/Chronikologio.Wpf/HistoryWorkspace.cs","src/Chronikologio.Wpf/AtlasWorkspace.cs","tests/Chronikologio.Core.Tests/HistoryCatalogTests.cs","src/Chronikologio.Wpf/HelpWorkspace.cs"],"preserve":["Stable OPSIS.UI","Existing title navigation","Original historical evidence and rights holds","No release change"],"limitations":"Exact shared citation only; not a verified semantic graph or proof of event/person/place identity. Full graph, curated collections and production acceptance outstanding."} -->

- Ιδιωτικές αναφορές τεκμηρίων ανά γενεαλογικό πρόσωπο, χωρίς αυτόματη πρόσβαση στο δίκτυο. Διόρθωση CS0117 στη συνθετική δοκιμή ιστορικών διαδρομών.

<!-- R5-CONTINUITY {"id":"R5-CHR-PRIVATE-EVIDENCE-LINKS-20261227","baseline":"192d1459e3a48699697ac13744a6a548ff417012","requirements":["CHR-03","CORE-04"],"existing":"Private per-person session notes, bounded read-only GEDCOM preview; exact run 52136625758 passed 543 Core and 98 Plugin but WPF failed CS0117 because test-only DayStore.Json is internal.","delta":"Replace inaccessible serializer options with public default serializer for isolated UI fixture; add per-person manual HTTPS evidence references with bounded validation, canonical deduplication and atomic edit rejection, native private editor and bilingual help. Add regression for URL bounds, credentials, invalid schemes, isolation and purge.","design":"Reuse existing notebook and HistoryLink.SourceUri. No automatic network access, no private data exported, no persistent GEDCOM edits.","tests":"New fixture and validation tests authored, not yet executed. Previous failure documented from job 161215638187.","paths":["src/Chronikologio.Wpf/HistoryWorkspace.cs","src/Chronikologio.Core/GenealogySessionNotebook.cs","src/Chronikologio.Wpf/GenealogyWorkspace.cs","tests/Chronikologio.Core.Tests/GenealogyConnectionTests.cs","src/Chronikologio.Wpf/HelpWorkspace.cs"],"preserve":["Stable OPSIS.UI","Existing session-only privacy boundary","Original data and rights hold","No publication"],"limitations":"Evidence links are user-entered references, not verified evidence. Persistent encrypted notebook, GEDCOM round-trip and complete curated content still outstanding."} -->

- Διόρθωση πιστοποίησης ιστορικών διαδρομών: πραγματική προβολή ακόμη και χωρίς επαληθευμένες στάσεις, χωριστή συνθετική δοκιμή πλοήγησης και διόρθωση προειδοποίησης αρχικοποίησης WPF.

<!-- R5-CONTINUITY {"id":"R5-CHR-JOURNEY-RENDER-REGRESSION-20261227","baseline":"2a08f203a9d4595b9241570e87a7fa7b9d7c5af4","requirements":["CHR-01","CHR-02","CORE-04"],"existing":"Exact run 52134498977: 543/543 Core, 98/98 Plugin, WPF build zero errors, 36 culture/theme combinations and 16 startup captures passed. Overall FAIL because history-journey-el.png was absent; empty science route returned before rendering. Dependency audit skipped. WPF CS8602 twice for pre-model event subscription.","delta":"Select strongest eligible actual theme for real-library evidence, capture legitimate empty view if no eligible records, report exact eligibility, separately exercise a required three-stop synthetic fixture in temporary catalogue and require distinct fixture render. Keep all existing required images. Subscribe to timeline selection after model initialization to address nullability warning.","design":"Use actual WPF controls and original source status, explicit synthetic UI fixture never installed. No relaxation of verified-only routes or source rights.","tests":"Previous results verified from job 161208794044; artifact 17986560209 SHA256 2c3800036e49d72d46cb5a04c8cfcabc27a65a8971001416caa41cd50cec83ab. New serial exact rerun requested; pending.","paths":["src/Chronikologio.Wpf/HistoryWorkspace.cs","src/Chronikologio.Wpf/HistoryJourneyWindow.cs","src/Chronikologio.Wpf/PreviewWindow.xaml.cs",".github/workflows/r5-serial-chronikologio.yml"],"preserve":["Stable OPSIS.UI","Private GEDCOM policy","Actual historical source status","Original rights hold","No publication"],"limitations":"Real library may contain no eligible routes; synthetic capture proves UI behavior only. Full rights and installer acceptance remain open."} -->

- Ενημερωμένη δίγλωσση Βοήθεια για ιστορική βιβλιοθήκη, άτλαντα, εκθέσεις και ιδιωτική γενεαλογία. Ενισχυμένος ενιαίος έλεγχος των νέων λειτουργιών και πραγματικών απεικονίσεων.

<!-- R5-CONTINUITY {"id":"R5-CHR-TECHNICAL-CLOSURE-HELP-ACCEPTANCE-20261227","baseline":"b202b8ce86eef301f79f96c0c3c675d45e997cb4","requirements":["CHR-01","CHR-02","CHR-03","CORE-04"],"existing":"Last exact serial run 52098633009 passed 541 core and 98 plugin tests plus WPF and dependency audit; three later commits added long genealogy path, museum object selection and private session notes without rerun. Current help predates new views and serial render gate checks only atlas and chronology.","delta":"Extend bilingual in-app help for new and existing history/atlas/museum/genealogy controls and limitations. Exercise private note survival on cancelled/failed import, purge on successful replacement, explicit clear and dispose in actual WPF smoke. Exercise empty and singleton exhibition dialog and require actual journey/exhibition render files in existing serial workflow. Request one consolidated technical certification at exact new head.","design":"Reuse existing HelpWorkspace, WPF smoke and single Windows serial workflow. Synthetic private fixture only; no new content, no data change, no publication.","tests":"Previous 541/541 core and 98/98 plugin verified from exact run logs; updated checks authored, final exact run pending.","paths":["src/Chronikologio.Wpf/HelpWorkspace.cs","src/Chronikologio.Wpf/GenealogyWorkspace.cs","src/Chronikologio.Wpf/MuseumWorkspace.cs",".github/workflows/r5-serial-chronikologio.yml"],"preserve":["Stable OPSIS.UI","Private GEDCOM preview only","Existing content and source rights restrictions","No installer or release promotion"],"limitations":"Full distribution remains NO-GO under existing rights assessment; technical CI is not physical/installer acceptance or legal clearance. No final release."} -->

- Ιδιωτική γενεαλογία: σημειώσεις έρευνας ανά πρόσωπο αποκλειστικά στη μνήμη της συνεδρίας, χωρίς εγγραφή στο GEDCOM.

<!-- R5-CONTINUITY {"id":"R5-CHR-PRIVATE-SESSION-NOTEBOOK-20261227","baseline":"c62ad41fc36011e426ee9988d7f99f3ed62f2bdb","requirements":["CHR-03","CORE-04"],"existing":"Private in-memory GEDCOM preview, relationship review and connection paths, no user research notes.","delta":"Add bounded per-person session-only notes, explicit keep/delete/cancel, disable undo and spell check, clear on new document, clear or disposal. Add deterministic isolation, bounds and purge regression.","design":"Reuse private GenealogyWorkspace, native dialog and same person IDs. No disk persistence, export, source modifications or inferred facts.","tests":"Source anchors checked; new synthetic regression authored, not executed.","paths":["src/Chronikologio.Wpf/GenealogyWorkspace.cs","tests/Chronikologio.Core.Tests/GenealogyConnectionTests.cs","src/Chronikologio.Core/GenealogySessionNotebook.cs"],"preserve":["Stable OPSIS.UI","Private GEDCOM no persistence policy","Source and rights restrictions","No release change"],"limitations":"Session notebook only; persistent private notebook would require separate privacy and storage design; native acceptance pending."} -->

- Μουσειακή έκθεση: απευθείας επιλογή πραγματικού αντικειμένου με αναγνωριστικό Met, συγχρονισμένη με τα κουμπιά πλοήγησης.

<!-- R5-CONTINUITY {"id":"R5-CHR-EXHIBITION-DIRECT-NAVIGATION-20261227","baseline":"6bf2f9664ad184b38a151ff2bd6fd1fc6634ce62","requirements":["CHR-02","CORE-04"],"existing":"Native virtual exhibition already provides previous/next and source provenance; no direct object selection.","delta":"Add accessible native object selector for the actual curated exhibit entries, synchronized with navigation and disabled on empty filters. Extend existing WPF smoke to verify end and start selection.","design":"Reuse existing actual exhibit objects and Met IDs, shared native dialog styles. No new historical data, image or download.","tests":"Source anchors reviewed, existing smoke extended but not executed; native render acceptance pending.","paths":["src/Chronikologio.Wpf/MuseumExhibitionWindow.cs"],"preserve":["Stable OPSIS.UI","Exact source metadata and rights holds","No release change"],"limitations":"No new certification; exhibit remains bounded by the existing selection."} -->

- Ιδιωτική γενεαλογία: σε μεγάλες αλυσίδες, ακριβής αριθμός παραλειπόμενων συνδέσεων και ξεχωριστή μετάβαση στον επιλεγμένο στόχο χωρίς εικασία απευθείας συγγένειας.

<!-- R5-CONTINUITY {"id":"R5-CHR-GENEALOGY-LONG-PATH-20261227","baseline":"46585de4492d1ffdf78b4563da15b59886d48fb0","requirements":["CHR-01","CORE-04"],"existing":"Private recorded genealogy connection visualization caps displayed hops at 40, leaving the actual target outside the rendered chain on long paths.","delta":"Clearly state omitted hop count and display selected target as a separate navigation action, never an inferred direct edge. Test true distance and capped displayed prefix on a synthetic chain.","design":"Reuse private in-memory WPF dialog and existing BFS, no source changes or personal data persistence.","tests":"Prior exact run 52098633009 succeeded; new bounded-path regression authored, not executed.","paths":["src/Chronikologio.Wpf/GenealogyConnectionWindow.cs","tests/Chronikologio.Core.Tests/GenealogyConnectionTests.cs"],"preserve":["Stable OPSIS.UI","Private GEDCOM data","Original source and rights holds","No release change"],"limitations":"No new native capture or acceptance; target is not presented as an adjacent node."} -->

- Ιδιωτική γενεαλογία: αναζήτηση και απεικόνιση συντομότερης αλυσίδας ρητών οικογενειακών συνδέσεων μεταξύ δύο προσώπων, χωρίς εικασία συγγένειας ή αποθήκευση.

<!-- R5-CONTINUITY {"id":"R5-CHR-PRIVATE-GENEALOGY-CONNECTION-20261227","baseline":"fa9bd3016730f9ffbac31d7cbb27ca4b8390253c","requirements":["CHR-01"],"existing":"540 core and 98 plugin tests passed; private GEDCOM preview, family graph and review already present.","delta":"Add shortest explicit family membership chain between selected people, bounded linear family traversal, native private dialog, recorded role and family identifiers, navigation and synthetic regression/smoke.","design":"Same read-only GEDCOM data and privacy restrictions, no inferred biological relationship, no persistence, export or capture of private data.","tests":"New exact serial certification pending.","paths":["src/Chronikologio.Wpf/GenealogyWorkspace.cs","src/Chronikologio.Core/GenealogyConnection.cs","src/Chronikologio.Wpf/GenealogyConnectionWindow.cs","tests/Chronikologio.Core.Tests/GenealogyConnectionTests.cs"],"preserve":["Stable OPSIS UI","Existing privacy and source rights gates","No release change"]} -->

- Μουσεία: εικονική έκθεση πραγματικών αντικειμένων του ενεργού φίλτρου, κατανομές πολιτισμού, υλικού και συλλογής, επαληθευμένες τοπικές εικόνες και σύνδεση με Met.

<!-- R5-CONTINUITY {"id":"R5-CHR-MUSEUM-EXHIBITION-20261227","baseline":"b86ecaa8be10d100dac0405e7f85d07363847e90","requirements":["CHR-01","R45-CHR-02"],"existing":"539 core/98 plugin tests and WPF smoke passed, existing Met catalogue and optional pinned expansion, verified local image reader.","delta":"Add bounded native virtual exhibit and recorded metadata distributions; reuse exact existing filter predicate and SHA-verified images, source links and original record navigation. Add regression and real pack render smoke.","design":"Existing DialogChrome, WorkspaceUi, local Met records and image decoder. No inferred history, image reconstruction, network or rights promotion.","tests":"New exact serial Windows run pending.","paths":["src/Chronikologio.Core/MuseumCatalog.cs","src/Chronikologio.Wpf/MuseumWorkspace.cs","tests/Chronikologio.Core.Tests/MuseumCatalogTests.cs","src/Chronikologio.Wpf/MuseumExhibitionWindow.cs"],"preserve":["Original source bytes and rights hold","Existing stable OPSIS.UI","No release or default branch change"]} -->

- Θεματικές ιστορικές διαδρομές ανάγνωσης: επιλογή έως 12 πραγματικών επαληθευμένων και χρονολογημένων γεγονότων με πηγές, πλοήγηση και άνοιγμα πλήρους εγγραφής.

<!-- R5-CONTINUITY {"id":"R5-CHR-01-READING-JOURNEYS-20261227","baseline":"6355b2e45aabd51f66cd0db0a46697b09e731444","requirements":["CHR-01","R45-CHR-01"],"existing":"538 core and 98 plugin tests passed, existing search lenses and chronology visualization.","delta":"Deterministic thematic reading route across actual dated verified events with admissible recorded sources; native WPF stop navigation, evidence, and full-entry action; actual source-derived regression and render smoke.","design":"Use existing HistoryCatalog, filters, WorkspaceUi and DialogChrome; not a new historical database or inferred causal/geographic route.","tests":"New regression and actual dialog smoke pending.","paths":["src/Chronikologio.Core/HistoryCatalog.cs","src/Chronikologio.Wpf/HistoryWorkspace.cs","tests/Chronikologio.Core.Tests/HistoryCatalogTests.cs","src/Chronikologio.Wpf/HistoryJourneyWindow.cs"],"preserve":["No new unverified historical facts or replacement of sources","Stable UI 0.7.0 pins","No publication"]} -->

- Ενοποίηση του R5 κλάδου με τα ακριβή επίσημα OPSIS.UI 0.7.0 DLL του main, διατήρηση των νέων λειτουργιών και κοινών ελέγχων, σειριακός έλεγχος WPF με πραγματικές απεικονίσεις.

<!-- R5-CONTINUITY {"id":"R5-CHR-UI070-RECONCILE-20261227","baseline":"2381c16a3e8f7e4210b8203472623a5f6e453d19","requirements":["CHR-01","CORE-04","UI-PRODUCER"],"existing":"R5 integration branch incorporates historical-reference-transfer but diverged one stable-adoption commit from main. Central run 52061137700 passed exact stable normal builds on main 089a3239 (95 plugin tests and WPF smoke).","delta":"Merge only the exact main stable DLLs, manifests and packaging/build guards while preserving all R5 source deltas and journals; use same owner and shared styles. Add one serial Windows source/core/plugin/WPF smoke and real new dialog capture lane, no publication.","design":"Use DialogChrome and actual native rendered content for both new dialogs. No mockups.","tests":"New candidate not yet certified; exact central main PASS not transferable. New serial run retains TRX, source SHA, source register, rights inventory, renders and dependency reports.","paths":[".github/workflows/final-candidate-2.yml","Directory.Build.targets","libs/Opsis.UI.dll","libs/Opsis.UI.manifest.json","src/Chronikologio.Wpf/libs/Opsis.UI.Wpf.dll","src/Chronikologio.Wpf/libs/Opsis.UI.Wpf.manifest.json","tools/check-plugin-package-abi.ps1","src/Chronikologio.Wpf/Chronikologio.Wpf.csproj","src/Chronikologio.Wpf/AtlasWorkspace.cs","src/Chronikologio.Wpf/AtlasRevisionWindow.cs","src/Chronikologio.Wpf/HistoryWorkspace.cs","src/Chronikologio.Wpf/ChronologyWindow.cs","src/Chronikologio.Wpf/DialogRenderEvidence.cs",".github/workflows/r5-serial-chronikologio.yml"],"preserve":["Exact existing stable UI release bytes and ABI","R5 integration history","One Windows runner, no installer/release change","Content rights hold and distinct physical acceptance"]} -->

- Ιστορική βιβλιοθήκη: διαδραστικός επιλογέας πραγματικών ετών και οπτικοποίηση γεγονότων, γεννήσεων, θανάτων και κάλυψης πηγών του ενεργού φίλτρου. Τα άγνωστα έτη παραμένουν άγνωστα.

<!-- R5-CONTINUITY {"id":"R5-CHR-01-REAL-CHRONOLOGY-20261227","baseline":"728bda2ce18144c02a32e487b26bada2a0864431","requirements":["CHR-01","R45-CHR-01"],"existing":"HistoryCatalog search and timeline list already exist; existing AtlasRevisionReview metadata and source review screen. No prior chart/slider of actual matched years.","delta":"Refactor exact search predicate into common iterator and derive actual date-count profile. Add native WPF slider of recorded years, count bars and evidence coverage, open selected year through same search owner. Add real-data regression and WPF smoke. Strengthen atlas review fixture linkage to original source hash and fix selection when new point absent.","design":"Use existing DialogChrome, WorkspaceUi, resource styles and history library; do not invent dates, duplicate event records or infer historical frequency.","tests":"Core tests plus WPF smoke authored, cumulative Windows certification pending.","paths":["src/Chronikologio.Core/HistoryCatalog.cs","src/Chronikologio.Wpf/HistoryWorkspace.cs","src/Chronikologio.Wpf/AtlasRevisionWindow.cs","src/Chronikologio.Wpf/AtlasWorkspace.cs","tests/Chronikologio.Core.Tests/HistoryCatalogTests.cs","tests/Chronikologio.Core.Tests/AtlasRevisionReviewTests.cs","src/Chronikologio.Wpf/ChronologyWindow.cs"],"preserve":["Existing DayStore and source IDs, query filters, historical atlas and source rights gate","No replacement of production data","No separate Windows queue"]} -->

- Άτλαντας: επισκόπηση 31 πραγματικών μεταβολών πηγών Pleiades, με παλιές/νέες αντιπροσωπευτικές συντεταγμένες, μετατόπιση, πεδία και πηγές. Μόνο για έλεγχο, χωρίς αντικατάσταση ή άδεια διανομής.

<!-- R5-CONTINUITY {"id":"R5-CHR-01-ATLAS-REVISION-REVIEW-20261227","baseline":"fffcb511ec916c9ee3add868e7468d6169bcd8a2","requirements":["CHR-01","R45-CHR-01"],"existing":"Existing atlas, historical timeline, source register, Pleiades retained source-review 31 records and assessment, no replacement or public approval.","delta":"Derive factual review-only metadata from exact retained records and assessment. Add native WPF source revision view with source links, old/new representative coordinates, displacement, changed fields and assessment status. Preserve unknown positions and original atlas. Regression for actual retained review.","design":"Reuse existing AtlasMap, EvidenceWorkspace, WorkspaceUi and OPSIS resource styles; no duplicate historical database or external automatic downloads.","tests":"New core regression authored; current source-only branch not yet certified. No source replacement, no release authorization.","paths":["src/Chronikologio.Wpf/AtlasWorkspace.cs","src/Chronikologio.Core/Chronikologio.Core.csproj","src/Chronikologio.Core/Data/atlas-review-metadata.json","src/Chronikologio.Core/AtlasRevisionReview.cs","src/Chronikologio.Wpf/AtlasRevisionWindow.cs","tests/Chronikologio.Core.Tests/AtlasRevisionReviewTests.cs"],"preserve":["Existing R5 branch, source review, baseline and rights restrictions","No full raw review prose packaged","No claim of approved redistribution","Existing historic atlas and UI"]} -->

- Επιδιόρθωση εγκατάστασης: ο installer της ίδιας έκδοσης επαναφέρει τα αρχεία του προγράμματος χωρίς να αλλάξει προσωπικά δεδομένα και επιλογές (και με /REPAIR).
- Ιδιωτική γενεαλογία: «Έλεγχος εγγραφών» με πιθανές διπλοεγγραφές και σχέσεις προς έλεγχο, χωρίς καμία αλλαγή στο αρχείο.
- 77 ακόμη βίοι αγίων, ελληνικά και αγγλικά, από τον «Μέγα Συναξαριστή» του Κ. Δουκάκη (κοινό κτήμα).
- 9 ακόμη ελληνικά γεγονότα, ελληνικά και αγγλικά, για ημέρες που είχαν λίγα· από τις στήλες «Σαν σήμερα» και το greekrewind.gr, με δικά μας λόγια.

## 2.0.0 — 2026-12-13

- Εικόνες (CC0, The Met) στη Μουσειακή συλλογή.
- Όλες οι μνήμες έχουν πλέον κείμενο: 49 πήραν νέο βίο από την ελληνική Βικιπαίδεια (CC BY-SA 4.0), με δικά μας λόγια, και όσες δεν έχουν τεκμηριωμένο βίο (1.302) δείχνουν σύντομη εγγραφή που το λέει καθαρά, χωρίς στοιχεία για το πρόσωπο.
- Ο Άτλαντας και η Μουσειακή συλλογή έρχονται με έτοιμα δεδομένα (Pleiades CSV, ακτογραμμή Natural Earth, εγγραφές Met JSON) μαζί με τον installer.
- Κινούμενο εικονίδιο και αριθμός έκδοσης κάτω από τον τίτλο· τα αγγλικά αρχεία διαβάζονται μόνο όταν χρειάζονται.
- Νέα εφαρμογή (WPF, .NET 11) που αντικαθιστά την 1.2.1 στην ίδια θέση· οι ρυθμίσεις και το προσωπικό ημερολόγιο μεταφέρονται, και τα παλιά αρχεία διατηρούνται.
- Νέα αρχική: καρτέλες, χρωματιστά φίλτρα, γραμμή ετών με φωτογραφίες, κάρτες, πλαϊνό πάνελ ανάγνωσης, μήνας με ονόματα που εορτάζουν.
- Ένα πεδίο αναζήτησης με επιλογή κατηγορίας, και αναζήτηση μέσα στις ρυθμίσεις.
- Ενημέρωση με ένα πάτημα, όπως στο GearWin: λήψη, έλεγχος SHA-256, σιωπηλή εγκατάσταση, η εφαρμογή κλείνει και ανοίγει ξανά· σημειώσεις έκδοσης, παράλειψη έκδοσης, καθημερινός έλεγχος όσο μένει ανοιχτή (εφόσον τον έχετε ενεργοποιήσει).
- Κουμπί «Πίσω» σε κάθε σελίδα που ανοίγει μέσα από άλλη· το Esc κλείνει και την εικόνα πλήρους οθόνης.
- Νέα λίστα αγίων από την ελληνική Βικιπαίδεια, με νέους βίους και αφαίρεση διπλών εγγραφών.
- Ιδιωτική γενεαλογία: αναζήτηση στα πεδία του GEDCOM και αυστηρότερος έλεγχος των εγγραφών.
- Ρυθμίσεις συμμαζεμένες: κατηγορίες αριστερά, ένα πλαίσιο δεξιά, και ενημερώσεις, ροή, διαγνωστικά ανοίγουν μέσα στη σελίδα.
- Οδηγός καλωσορίσματος 4 βημάτων στην πρώτη εκκίνηση (και από τη Βοήθεια)· ενημερωμένη Βοήθεια.
- Προαιρετική εισαγωγή OPSIS (15 δευτ., με παράλειψη) στην τελευταία σελίδα της εγκατάστασης.
- Αγγλικά: μεταφράστηκε και το υπόλοιπο περιεχόμενο (τίτλοι αγίων, ετυμολογίες, αργίες, νηστείες, σημειώσεις πηγών, χώρες)· τα ονόματα εορτής γράφονται με λατινικά και βρίσκονται και με ελληνική αναζήτηση. Η μετάφραση είναι αυτόματη και δεν έχει ελεγχθεί από άνθρωπο.
- Γνωστές εκκρεμότητες: 1.302 μνήμες χωρίς τεκμηριωμένο βίο· ο έλεγχος δικαιωμάτων περιεχομένου (Pleiades, συγκρίσεις εικόνων) δεν έχει ολοκληρωθεί· το πρόσθετο δεν έχει δοκιμαστεί σε πραγματικό Opsis.

## 1.2.1 — 2026-11-26

- Διόρθωση του ελέγχου ενημερώσεων: μετά τη μετονομασία του λογαριασμού (`gs-applabs`) απέρριπτε κάθε νέα έκδοση με το μήνυμα «δεν μπορεί να επαληθευτεί». Δέχεται πλέον και το νέο και το παλιό όνομα, μόνο για το repo `san-shmera`. **Από 1.2.0 ή παλαιότερη χρειάζεται μία χειροκίνητη εγκατάσταση.**
- Όριο λήψης του installer 700 MB (ο installer είναι ήδη κοντά στα 400 MB).

## 1.2.0 — 2026-11-26

- Ανεξάρτητη διασύνδεση με το Opsis News Crawler: το «Σαν σήμερα» δεν απαιτεί πλέον Opsis. Το Χρονικολόγιο (αυτόνομο ή plugin) αφήνει τις γραμμές των επόμενων 7 ημερών στο μικρό αρχείο `%LocalAppData%\Opsis\feeds\san-simera.json` (γράφεται μόνο όταν αλλάζει το περιεχόμενο) και ο Crawler, όταν τρέχει ως ξεχωριστό πρόγραμμα, δείχνει τις γραμμές της ημέρας στις μπάρες του. Μέσα στο Opsis δεν αλλάζει τίποτα (το feed του plugin έχει προτεραιότητα). Το Opsis χρειάζεται μόνο για το widget ημερολογίου (Χρονικολόγιο) και τα widgets ειδήσεων (Crawler). Απαιτεί Crawler 0.30.0 ή νεότερο για την ανάγνωση. Δοκιμές: 199 + 73 πράσινες· δεν έχει δοκιμαστεί ζωντανά σε Windows με τα δύο προγράμματα μαζί. Νέο και στην Ιστορία και τη Βοήθεια της εφαρμογής.

## 1.1.0 — 2026-11-25

- Αγγλικές μεταφράσεις για όλες τις βιογραφίες των 3.311 προσώπων και για όλες τις αναλύσεις των ιστορικών γεγονότων.
- Νέα τοπικά γεγονότα για ημέρες που δεν είχαν, με ημερομηνίες επιβεβαιωμένες από δύο πηγές (Ελλάδα και Κύπρος).
- Νέοι έλεγχοι για τα αγγλικά κείμενα.
- Γνωστή εκκρεμότητα: οι βίοι περίπου 2.100 αγίων περιμένουν αξιόπιστη πηγή.

## 1.0.0 — 2026-11-24

- Η εφαρμογή έχει πλέον μία οθόνη, την Ημέρα. Καταργήθηκαν οι διατάξεις Κάρτες, Ροή και Καρτέλες, και μαζί τους το μενού Διάταξη και το Ctrl+L.
- Καταργήθηκε το μενού Ctrl+M (και η γραμμή μενού). Οι επιλογές του βρίσκονται στις Ρυθμίσεις (Ctrl+,): θέμα, χώρα, γλώσσα και ο αυτόματος έλεγχος ενημερώσεων, και η Βοήθεια (F1) ανοίγει από το πλευρικό μενού.
- Νέο πλευρικό μενού στο στυλ του Opsis: κινούμενο λογότυπο με τον τίτλο και την έκδοση της εφαρμογής από πάνω, και τα κουμπιά Σήμερα, Θέμα, Ρυθμίσεις και Σχετικά με τα ονόματά τους.
- Περισσότεροι βίοι αγίων από τον Συναξαριστή του Νικοδήμου του Αγιορείτου (δημόσιο κτήμα) και πλήρης διατήρηση όσων είχαν ήδη γραφτεί.
- .NET 11: η εφαρμογή και το plugin τρέχουν σε .NET 11 και **απαιτούν .NET 11 Desktop Runtime** (ο installer το εντοπίζει και προσφέρει τη σελίδα λήψης· ίδιο runtime με το Opsis 2.6.0).
- Νέο συμβόλαιο plugin 1.0.0.0 του Opsis: το plugin δηλώνει από πού ενημερώνεται (`gs-applabs/san-shmera`, αρχείο `Chronikologio-Plugin.zip`) και παίρνει τη γλώσσα και την ένδειξη «ο Opsis διαχειρίζεται τις ενημερώσεις» από τον Opsis. Απαιτεί Opsis 2.6.0.
- Βιογραφίες: και τα 3.311 πρόσωπα των γεννήσεων και θανάτων έχουν σύντομη βιογραφία, που εμφανίζεται στο πλήρες κείμενο του προσώπου (στα ελληνικά, με δικά μας λόγια).
- Αναλύσεις για όλα τα ιστορικά γεγονότα της Ελλάδας και του κόσμου, ετυμολογίες ονομάτων και πρόσθετοι βίοι αγίων.
- Φωτογραφίες: περίπου 2.500 πορτρέτα προσώπων από το Wikimedia Commons (μόνο ελεύθερες άδειες, με δημιουργό και άδεια), και όλες οι εικόνες σε WebP.
- Διορθώθηκαν ημερομηνίες γεννήσεων και θανάτων και αφαιρέθηκαν διπλές εγγραφές.

## 0.9.0 — 2026-11-11

- Ενημέρωση της αυτόνομης εφαρμογής: έλεγχος για νέα έκδοση στα επίσημα releases του GitHub (30 δευτερόλεπτα μετά την εκκίνηση και μία φορά την ημέρα, χωρίς να κολλά το παράθυρο), με επιλογές Εγκατάσταση, Αργότερα και Παράλειψη αυτής της έκδοσης.
- Το αρχείο κατεβαίνει σε προσωρινό φάκελο και ελέγχεται με το δημοσιευμένο SHA-256 (και με την ψηφιακή υπογραφή, αν υπάρχει) πριν τρέξει· αν δεν ταιριάζει, διαγράφεται και δεν τρέχει τίποτα. Δεν χρησιμοποιείται κρυφό PowerShell.
- Στο μενού Βοήθεια: «Έλεγχος για ενημερώσεις…» και διακόπτης «Αυτόματος έλεγχος ενημερώσεων». Μέσα στο Opsis το plugin δεν κάνει δικό του έλεγχο· ενημερώνεται από το κουμπί ενημέρωσης του Opsis.
- Προστέθηκαν φωτογραφίες προσώπων και γεγονότων από το Wikimedia Commons με ελεύθερη άδεια.
- Βίοι αγίων με δικά μας λόγια: 94 από γνωστή εκκλησιαστική ιστορία και 120 του Σεπτεμβρίου από τον Συναξαριστή του Νικοδήμου του Αγιορείτου (δημόσιο κτήμα). Οι βίοι που δεν έχουν ακόμη αγγλική μετάφραση δεν εμφανίζονται στο αγγλικό περιβάλλον.
- Κινητές εορτές: 23 νέες εορτές και Κυριακές του Τριωδίου και του Πεντηκοσταρίου και πλήρη κείμενα για τις κύριες κινητές εορτές.

## 0.8.0 — 2026-11-11

- Αγγλικά δεδομένα: όταν η γλώσσα είναι English, τα γεγονότα, τα πρόσωπα (γεννήσεις και θάνατοι), οι μνήμες αγίων και οι βίοι εμφανίζονται στα αγγλικά (περίπου 10.000 κείμενα σε αρχεία data\i18n).
- Πολύ περισσότερα γεγονότα: όλοι οι μήνες από την Wikipedia και το Ιστορικό Ημερολόγιο του greekrewind.gr (με δικά μας λόγια), πάνω από 100 νέα γεγονότα της Κύπρου και της αρχαιότητας, και μόνο όσα έχουν τεκμηριωμένη ημερομηνία πριν το 1500.
- Βίοι για ακόμη περίπου 460 αγίους, γραμμένοι με δικά μας λόγια (ο έλεγχος από επίσημη πηγή εκκρεμεί).
- Οι φωτογραφίες προσώπων εμφανίζονται ολόκληρες, χωρίς κόψιμο, και το τρεμόπαιγμα του εικονιδίου αναζήτησης διορθώθηκε.
- Στις Πηγές της Βοήθειας προστέθηκαν η Βικιπαίδεια και το greekrewind.gr.

## 0.7.4 — 2026-11-11

- Οι φωτογραφίες προσώπων στις γεννήσεις και στους θανάτους εμφανίζονται ολόκληρες, χωρίς κόψιμο.
- Διορθώθηκε το τρεμόπαιγμα του εικονιδίου αναζήτησης: η κεφαλίδα με τα κύματα και τα στοιχεία πάνω της ζωγραφίζεται ξανά σε έναν κοινό buffer. Μετρήθηκε με δείγματα οθόνης: πριν έλειπε το εικονίδιο στο 2% των καρέ, τώρα σε κανένα.

## 0.7.3 — 2026-11-11

- Οι κάρτες γεγονότων και προσώπων γεμίζουν όλο το πλάτος του παραθύρου (όσες στήλες χωράνε), με ψηλότερη φωτογραφία και περισσότερο κείμενο σε μεγάλα παράθυρα.
- Τα κύματα της κορυφής ζωγραφίζονται ακριβώς όπως στην κεφαλίδα του Opsis (τρεις λεπτές γραμμές με ευθύ ζωγραφισμό και απλό buffer), για να μη τρεμοπαίζουν.

## 0.7.2 — 2026-11-11

- Τα κύματα στην κορυφή κινούνται ομαλά (30 καρέ το δευτερόλεπτο, με ταχύτητα από το πραγματικό ρολόι) και η κεφαλίδα ζωγραφίζεται σε έναν buffer, ώστε να μη τρεμοπαίζουν το εικονίδιο της αναζήτησης και τα κουμπιά.

## 0.7.1 — 2026-11-11

- Το κινούμενο φόντο έγινε όπως στο Opsis: λεπτές διάφανες γραμμές που ρέουν σαν κύματα, πίσω από τον τίτλο κάθε οθόνης (και στις τέσσερις διατάξεις) και στην περιγραφή της κατηγορίας. Ένα κοινό ρολόι κινεί όλα τα κύματα και σταματά όταν το παράθυρο ελαχιστοποιείται.
- Περισσότερα δεδομένα: γεγονότα Φεβρουαρίου και Μαρτίου, πορτρέτα προσώπων και φωτογραφίες γεγονότων από το Wikimedia Commons με ελεύθερη άδεια.

## 0.7.0 — 2026-11-10

- Λωρίδα ημερών στο πάνω μέρος της οθόνης «Ημέρα» (τρεις ημέρες πριν και μετά) και λωρίδα χρόνου με τελείες για κάθε γεγονός, γέννηση και θάνατο της ημέρας, από την αρχαιότητα ως σήμερα· ο δείκτης δείχνει τι είναι και το κλικ ανοίγει την κάρτα.
- Ζωντανό φόντο στην περιγραφή της κατηγορίας (όπως στο Opsis): ήρεμο, χαμηλής κατανάλωσης, σταματά όταν το παράθυρο ελαχιστοποιείται.
- Όπου το κείμενο είναι μεγαλύτερο από το πλαίσιο υπάρχει πλέον scroll, και κάθε κάρτα γεγονότος ανοίγει με κλικ σε πλήρες παράθυρο με το κείμενο και τις πηγές.

## 0.6.0 — 2026-11-10

- Νέα οθόνη «Ημέρα» (προεπιλογή): ο άγιος της ημέρας σε μεγάλη κάρτα με εικόνα, σύντομο βίο και τα ονόματα που γιορτάζουν ως ετικέτες, φίλτρα Ελλάδα/Κόσμος/Γεννήσεις/Θάνατοι και κάρτες γεγονότων με φωτογραφία. Το κλικ στη φωτογραφία την ανοίγει μεγάλη, και το «Διάβασε τον βίο» ανοίγει το πλήρες κείμενο. Οι παλιές τρεις διατάξεις μένουν στις Ρυθμίσεις. Ctrl+K για αναζήτηση.
- Περισσότερα δεδομένα: 3.450 μνήμες αγίων από τον Μέγα Συναξαριστή (με παραπομπή στη σελίδα τους και με τα ονόματα που γιορτάζουν) και περίπου 1.460 γεννήσεις και 1.460 θάνατοι γνωστών προσώπων από την ελληνική Wikipedia (μόνο ονόματα, χρονολογίες και περιγραφή του προσώπου).
- Οι αναπτυσσόμενες λίστες (θέμα, διάταξη, χώρα, γλώσσα, μήνας) και το πλαίσιο επιλογής έχουν πλέον τα χρώματα του θέματος, όπως στο Opsis, χωρίς λευκά πλαίσια.
- Ο εγκαταστάτης έχει εικονίδιο και εικόνες στις σελίδες του, σελίδα περιγραφής της εφαρμογής και σελίδα άδειας χρήσης στα ελληνικά και στα αγγλικά· η άδεια αντιγράφεται και στον φάκελο της εφαρμογής.
- Οι φωτογραφίες και οι εικόνες αγίων ζωγραφίζονται με σωστά περιθώρια, στρογγυλεμένες γωνίες και σωστό μέγεθος σε όλες τις οθόνες· το παλιό ημερολόγιο λέγεται μία φορά.

## 0.5.0 — 2026-11-10

- Αγγλικό περιβάλλον: νέο μενού Προβολή › Γλώσσα (Αυτόματη, Ελληνικά, English). Η γλώσσα είναι ανεξάρτητη από τη χώρα όταν τη διαλέξεις· στην «Αυτόματη» ακολουθεί τη χώρα. Και η ροή «Σαν σήμερα» του Opsis μιλά την ίδια γλώσσα. Τα κείμενα των αγίων και των γεγονότων παραμένουν ελληνικά μέχρι να μεταφραστούν.
- Νέο παράθυρο Ρυθμίσεις (το γρανάζι της πλευρικής μπάρας, Προβολή › Ρυθμίσεις ή Ctrl+,): θέμα, διάταξη, γραμμή μενού, χώρα και γλώσσα, με άμεση εφαρμογή και επαναφορά της εμφάνισης.
- Διόρθωση στο ημερολόγιο: ο κύκλος της επιλεγμένης ημέρας, ο αριθμός και η τελεία κάτω από αυτόν μένουν πλέον μαζί, ακόμη και στο ψηλό μικρό ημερολόγιο των διατάξεων. Οι κάρτες και τα πλαίσια έχουν λεπτή γραμμή στο χρώμα έμφασης.
- Οι φωτογραφίες και οι εικόνες είναι πλέον WebP: τα αρχεία δεδομένων έπεσαν από 116 σε 60 MB. Το εργαλείο tools\ImageConvert μετατρέπει όσες εικόνες προστίθενται (Optimize-Images.ps1).
- Η ροή «Σαν σήμερα» του Opsis ετοιμάζεται σε νήμα παρασκηνίου και ανανεώνεται τα μεσάνυχτα και όταν αλλάζει η χώρα ή η γλώσσα· οι γραμμές για τις μπάρες είναι σύντομες (έως 3 άγιοι, 4 γεγονότα, 200 χαρακτήρες) και η γραμμή των ονομάτων μένει πάντα πλήρης.
- Σταθερά αναγνωριστικά για κάθε εγγραφή και έλεγχοι της μορφής των δεδομένων· νέα κατηγορία «Πέθαναν σαν σήμερα» (χωρίς δεδομένα ακόμη).

## 0.4.0 — 2026-11-04

- Νέα βοήθεια με καρτέλες: Οδηγίες χρήσης, Ιστορικό εκδόσεων, Άδεια χρήσης και Πηγές, με κάρτες στα χρώματα του θέματος. Ανοίγει από την πλευρική μπάρα, το F1 ή το μενού Βοήθεια.
- Το κουμπί «Σήμερα» της πλευρικής μπάρας πηγαίνει στη σημερινή ημέρα σε όλες τις διατάξεις και ανάβει για λίγο, ώστε να φαίνεται ότι πατήθηκε.
- Το αριστερό πλαίσιο δείχνει μία μεγάλη εικόνα του αγίου που γιορτάζει· οι φωτογραφίες των γεγονότων μένουν μόνο στα πλαίσια των γεγονότων, και δεν επαναλαμβάνονται.
- Νέες εικόνες αγίων για 32 μεγάλες εορτές και 41 νέες φωτογραφίες σε ελληνικά και κυπριακά γεγονότα, όλες με ελεύθερη άδεια.
- Βίοι αγίων και εορτών με δικά μας λόγια για όλες τις μνήμες του ελληνικού εορτολογίου (355) και τους τοπικούς αγίους της Κύπρου, στις λεπτομέρειες κάθε ημέρας. Για τους λιγότερο γνωστούς αγίους οι βίοι είναι σύντομοι και δεν έχουν ακόμη επαληθευτεί.
- 21 νέα ελληνικά και κυπριακά γεγονότα για ημέρες που δεν είχαν.
- Καλύτερη εμφάνιση: οι αργίες και οι νηστείες έχουν δεύτερη γραμμή στην κεφαλίδα, τα πλαίσια γεγονότων δεν επικαλύπτονται και δεν κόβονται τα κείμενα, και το κείμενο πάνω στο χρώμα έμφασης διαβάζεται σε όλα τα θέματα.
- Η αναζήτηση βρίσκεται πάνω αριστερά στο παράθυρο, όπως στο GearWin: γράφεις όνομα, άγιο ή γεγονός και εμφανίζεται λίστα· με κλικ ή Enter πηγαίνεις στην ημέρα (Ctrl+F). Το εικονίδιο της πλευρικής μπάρας για τη βοήθεια έγινε «Σχετικά», με το εικονίδιο του Opsis.
- Ακόμη περίπου 95 εικόνες αγίων και εορτών (πάνω από 140 συνολικά) και 13 νέα γεγονότα της Κύπρου, από τον Ριχάρδο Λεοντόκαρδο και την οθωμανική κατάκτηση ως το άνοιγμα των οδοφραγμάτων και το ευρώ.
- Ακόμη 28 γεγονότα για ημέρες με λίγα (Γοργοπόταμος, συνθήκη του Νεϊγύ, Ένωση της Κρήτης και άλλα του κόσμου).
- Νέα γεγονότα από την αρχαιότητα και το Βυζάντιο (Ακτιο, Γαυγάμηλα, Ισσός, Κάννες, Αγία Σοφία, Νίκαια και άλλα).
- Έλεγχος διπλοτύπων σε όλες τις ημέρες: το ίδιο γεγονός δεν εμφανίζεται πια δύο φορές, και ένα τεστ το ελέγχει.
- Αυτόματος έλεγχος της εμφάνισης σε κάθε διάταξη, θέμα και μέγεθος παραθύρου.
- Όταν αλλάζει η σημαία, το πλαίσιο «Σαν σήμερα» δείχνει την ιστορία της χώρας που επιλέχθηκε (π.χ. «στην Κύπρο») και το δεύτερο πλαίσιο όλα τα υπόλοιπα. Νέα γεγονότα για την Ελλάδα, την Κύπρο και τον κόσμο, και μηνιαία πακέτα γεγονότων για όλους τους μήνες του έτους. Κάθε ημέρα έχει πλέον συνήθως ένα ελληνικό και δύο έως τρία γεγονότα του εξωτερικού· για μερικές ημέρες υπάρχουν περισσότερα.
- Ακόμη περίπου 220 φωτογραφίες γεγονότων από το Wikimedia Commons, με την άδεια, τον δημιουργό και την πηγή της καθεμιάς.
- Μικρότερος installer: οι εικόνες αλλάζουν μέγεθος για την οθόνη (μέγιστο 900 px) και συμπιέζονται, και ο installer χρησιμοποιεί ισχυρότερη συμπίεση. Οι πηγές και οι άδειες των εικόνων μένουν ίδιες.

## 0.3.0 — 2026-11-03

- Πλευρική μπάρα με εικονίδια (σήμερα, οι τρεις διατάξεις, αναζήτηση, θέμα, βοήθεια). Το μενού εξακολουθεί να εμφανίζεται και να κρύβεται με Ctrl+M.
- Σκούρες γραμμές κύλισης και σκούρες καρτέλες στα σκούρα θέματα, όπως στις άλλες εφαρμογές Opsis. Μεγαλύτερο παράθυρο, που θυμάται το μέγεθός του.
- Σε κάθε ημερομηνία φαίνεται σε παρένθεση και η ημερομηνία του παλαιού ημερολογίου, π.χ. «παλαιό ημερολόγιο: 19 Δεκεμβρίου».
- Διασταύρωση ημερομηνιών: οι περισσότεροι άγιοι και τα γεγονότα έχουν πλέον κατάσταση «διασταυρώθηκε» αντί «δεν έχουν επαληθευτεί».
- Κουμπί σημαίας για την επιλογή χώρας: αλλάζει το εορτολόγιο και τη γλώσσα της εφαρμογής (πρώτη επίσημη γλώσσα της χώρας). Οι σημαίες είναι οι επίσημες εικόνες υψηλής ανάλυσης.
- Τρεις διατάξεις της εφαρμογής, με επιλογή από τον χρήστη (Προβολή › Διάταξη ή Ctrl+L): κάρτες «Σήμερα», ροή ημέρας και καρτέλες (Σήμερα, Ημερολόγιο, Ονόματα, Χρονογραμμή, Νηστείες και εορτές).
- Άγιοι και εορτές για 354 από τις 366 ημέρες, με ετυμολογία ονομάτων.
- Ιστορικό γεγονός για κάθε ημέρα του έτους, με τα ελληνικά πρώτα, και περισσότερες γεννήσεις προσώπων.
- Εικόνες αγίων για ακόμη εννέα εορτές. Οι μεγάλες εορτές σημειώνονται στο ημερολόγιο.
- Μεγαλύτερο πλαίσιο σύντομου κειμένου κάτω από το ημερολόγιο.
- Νέα βοήθεια: οδηγίες χρήσης και αυτό το ιστορικό εκδόσεων.

## 0.2.0 — 2026-11-02

- Εορτολόγιο της Εκκλησίας της Κύπρου, με τοπικούς αγίους, αργίες και ιστορία.
- Θέματα εμφάνισης (φωτεινό, σκούρο και άλλα) από την κοινή βιβλιοθήκη Opsis.UI. Ctrl+M για το μενού, Ctrl+T για αλλαγή θέματος.
- Γεγονότα «Σαν σήμερα» με επίσημες παραπομπές, για περίπου 300 ημέρες.
- Εικόνες αγίων και γεγονότων μέσα στη βάση, δίπλα στο κείμενο.

## 0.1.0 — 2026-11-01

- Πρώτη έκδοση: ημερολόγιο με αγίους, ονόματα που γιορτάζουν και ετυμολογίες.
- Νηστείες και κινητές εορτές που υπολογίζονται από το Πάσχα.
- Αναζήτηση ονόματος και πλήρες κείμενο με πηγές.
- Widget και ροή «Σαν σήμερα» για το Opsis.

<!-- R5-CONTINUITY {"id":"R5-GOV-CONTINUITY-V2-DEV","baseline":"cbf035bd6820c57f052abc0f8feb387c1bee7037","requirements":["R45-GOV-01","R45-GOV-04"],"existing":"V1 reusable check 9ea53a9ea823db4dfe0fdef574ff30402bc99c8e; validated V2 c29935ac59491fa303cf9ad36843440a22bdcaed, central run 50835892359 (30 regression cases, both jobs PASS).","delta":"Change only the existing reusable workflow pin to V2; record this exact governance delta in the existing journal.","paths":[".github/workflows/r5-continuity.yml"],"preserve":["Existing application source and branch history","All prior approved requirements, assets and local journals","Native CI, editorial, design and release gates"],"design":"Nonvisual governance-only change; no application or artwork modifications.","tests":"Central V2 30/30 PASS; exact repository invocation pending.","limitations":"Structural validation only; no branch protection or application certification."} -->

<!-- R5-CONTINUITY {"id":"R5-CHRONIKOLOGIO-RECONCILE-20261223","baseline":"fdd7347c26d4726e2b2292f0b40fabc04edd7efa","requirements":["R45-GOV-01","R45-GOV-04"],"existing":"feat/r4-calendar-nonvisual fdd7347; chatgpt/historical-reference-transfer 1e709b3 (two continuity commits); feat/lives-doukakis 048c038 (77 Doukakis lives, 9 Greek events); main 0477c9e is an ancestor of the first two.","delta":"Local integration of the three lines with explicit merge commits and no conflicts: continuity instructions plus the lives and events data. No application code edited.","paths":[".github/workflows/r5-continuity.yml","AGENTS.md","CLAUDE.md","data/ids/ids.tsv"],"preserve":["All source branches unchanged","Existing lives, events, stable IDs, assets and pins"],"design":"Nonvisual integration; no UI or artwork change.","tests":"Windows local, .NET 11 Release: Core 531/531, Plugin 98/98, WPF smoke exit 0, pack-media 2/2, rights audit 1/1, source register 11/11 and schema check, access policy 6/6.","limitations":"Not pushed, no CI, no installer lifecycle, no real OPSIS host or physical acceptance, no rights clearance."} -->
<!-- R5-CONTINUITY {"id":"R5-CHRONIKOLOGIO-REPAIR-GEDREVIEW-20261224","baseline":"626b4d11ccad08c4b6b25dd8e6cdd58e794a114b","requirements":["R41-INSTALL-REPAIR","CHR-03"],"existing":"Same-version repair existed only in ChronikologioHeritagePreview.iss; production Chronikologio.iss had none. GEDCOM preview had no duplicate or relationship review.","delta":"Repair mode in the production installer (same version and folder only, /REPAIR refuses otherwise, keeps tasks, components, plugin approval and private data); disposable-machine lifecycle script; read-only GEDCOM review with tests and a page action.","paths":["installer/Chronikologio.iss","tools/test-installer-repair.ps1","src/Chronikologio.Core/GenealogyReview.cs","src/Chronikologio.Wpf/GenealogyWorkspace.cs","tests/Chronikologio.Core.Tests/GenealogyReviewTests.cs"],"preserve":["AppId and install identity","Personal calendar, settings, plugin approval","GEDCOM consent, in-memory only, no export"],"design":"One existing button row and the existing list dialog pattern; no new artwork.","tests":"Core 536/536, WPF smoke exit 0, Windows Sandbox repair lifecycle 16/16 (network off).","limitations":"ARP Modify and in-app repair entry not implemented; no Opsis plugin in the sandbox; no interactive wizard or screenshot review; CHR-03 evidence-link notebook and GEDCOM round-trip not implemented."} -->

## Επόμενη έκδοση — OPSIS.UI 0.7.0 stable (27/12/2026)

Κανονικός WPF αναγνώστης και WinForms plugin χρησιμοποιούν τα ακριβή επίσημα DLL. Οι έλεγχοι build, installer και plugin ABI παραμένουν ενεργοί με τις νέες τιμές SHA-256. Run 52057591603 πιστοποίησε τα ίδια bytes στο προηγούμενο source SHA. Δεν αποτελεί νέα έκδοση εφαρμογής ή εγκατεστημένη αποδοχή.

<!-- R5-CONTINUITY {"id":"R5-CHRON-UI070-STABLE-ADOPTION-20261227","baseline":"0477c9efc3f50e73966f715d2289bfb5cbbac97e","requirements":["UI-PRODUCER","CORE-04"],"existing":"Both normal WPF reader and plugin pin previous binaries.","delta":"Adopt official stable core DLLs, normal-build and packaging checks, manifests and rollback.","paths":["Directory.Build.targets","src/Chronikologio.Wpf/Chronikologio.Wpf.csproj","src/Chronikologio.Wpf/libs/Opsis.UI.Wpf.manifest.json",".github/workflows/final-candidate-2.yml","tools/check-plugin-package-abi.ps1","libs/Opsis.UI.dll","src/Chronikologio.Wpf/libs/Opsis.UI.Wpf.dll","libs/Opsis.UI.manifest.json"],"tests":"95/95 plugin tests and WPF smoke on the exact new binaries in run 52057591603; post-adoption test pending.","limitations":"Existing published app release unchanged; physical and installer acceptance pending."} -->
