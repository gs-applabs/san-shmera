# Τελική αποτίμηση — GIGA alternatives 10/10 (04/12/2026)

**NO-GO για δημόσια διανομή πλήρους περιεχομένου.** Ο κύκλος δέκα συνεδριών εξαντλήθηκε. Δεν διαγράφηκε αρχικό περιεχόμενο, δεν δημοσιεύτηκε νέα έκδοση και δεν θεωρήθηκε ότι έχει δοθεί έγκριση από δικαιούχο. Οι επιτυχείς τεχνικές δοκιμές δεν ισοδυναμούν με νομική πιστοποίηση.

## Πραγματικά τεκμήρια
- Πέντε δημόσια κανάλια πρόσβασης επέστρεψαν δεδομένα (run 47302863674, artifact 15825126396). AIC εικόνα HTTP 403, LOC στοχευμένη ανάκτηση timeout· σεβασμός robots και περιορισμών, χωρίς παράκαμψη.
- Run 47303716812, artifact 15825482136 SHA256 a982c148d381265b736fdbc96cdc1f6ea2c0a25193951ad72710f859179b4eb4: 5 εικόνες με δήλωση CC0 και pixel-exact lossless WebP, 36 μοναδικές εγγραφές, OCR 5639177 bytes/97867 γραμμές. Το OCR αφορά αναστατική ανατύπωση 1954 της έκδοσης 1902, όχι πιστοποιημένο σύγχρονο ημερολόγιο.
- GIGA 4: 25/25 workflows success στο 309308f0. Απομονωμένη αντικατάσταση Αγίου Γεωργίου (εκτός 31 priority paths) artifact 15826593622.
- Run 47316299910 job 144984129328: 80/80 δίγλωσσες εγγραφές, ακριβής GR/CY Core φόρτωση, 71 OCR-bound παραφράσεις + 9 ανεξάρτητες εορτές, 80 ημερομηνίες, 12 μήνες. Artifact 15831034267 SHA256 1ea3089e8fe3f22e9a38b5833a96acddcea56e9033a8d2c235240d436a14415d. 80/365 = 21.92% ημέρες, όχι πλήρης Συναξαριστής. Η αντιπαραβολή σαρώσεων και σύγχρονων ημερομηνιών εκκρεμεί.
- Run 47317185682 job 144987111729 SUCCESS, artifact 15830429349: 73/73 ταξινομημένες εγγραφές (7 exact source byte candidates, 14 build outputs, 11 BAML name candidates, 14 icon candidates, 24 exact NuGet parent bytes, 3 packed corpus). Ούτε η ταξινόμηση ούτε η αντιστοίχιση parent DLL συνιστούν έγκριση κάθε πόρου. 5 δηλώσεις/5 runtime matches, 3 NuGet archive notice gaps, 4 upstream exact LICENSE/NOTICE files; εκκρεμεί αξιολόγηση υποχρεώσεων (συμπεριλαμβανομένων TZDB και vendored code).
- Run 47318045011 job 144990048928: WPF compile/publish, package/notice/resource inventory success, staging failure Calendar TSV changed. Verified downloaded pinned calendar ZIP has 81 CRLF lines in each TSV. Fix exact known CRLF serialization while preserving archive SHA256 and exact content comparison. New historical installer CI remains pending; no installation/uninstallation PASS claimed for 80-row candidate. Existing 9-row internal installer previously passed. 
- Prior 260/591 Commons technical comparisons (43.99%); remaining 331 not counted as reviewed. 31 priority files: zero certified replacements. Original 12 restricted Synaxarion files /3450 rows on hold. Earlier 59-path exclusion rehearsal and 46 proposed decisions /3495 no decisions remain separate; no inferred approvals.

## Απόφαση ανά πεδίο
| Πεδίο | Κατάσταση |
|---|---|
| Πλήρης legacy συλλογή | NO-GO public distribution |
| Νέες 80 εγγραφές /5 εικόνες | Internal review only, όχι ισοδύναμο πλήρους συλλογής |
| Installer 80 rows | CI-only, no publication; corrected staging pending retest |
| Installer 9 rows | Previously verified internal smoke only |
| Άδειες βιβλιοθηκών | Texts retained, obligations review not complete |
| Πρωτότυπα δεδομένα | Διατηρούνται ανέπαφα |
| Άδεια δικαιούχου / τελική απόφαση | Δεν αποκτήθηκε |

Δεν επιτεύχθηκε ο στόχος της πλήρους νομικής πιστοποίησης εντός του συμφωνημένου αριθμού συνεδριών. Δεν προγραμματίζεται αυτόματα άλλη συνεδρία. 
