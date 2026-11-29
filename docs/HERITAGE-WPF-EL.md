# Heritage WPF shell — εγκεκριμένη κατεύθυνση

Προτεραιότητα: WPF και κοινόχρηστο Opsis.UI πριν από οποιαδήποτε νέα εισαγωγή δεδομένων. Το παρόν βήμα οργανώνει την πλοήγηση και προσθέτει άμεση αλλαγή θέματος. Διατηρεί το υπάρχον ThemeScope, τους handlers, τα δεδομένα και τον WinForms host adapter.

Επόμενα gates: dashboard με πραγματικές εγγραφές, Heritage palette μέσω κοινόχρηστου Opsis.UI, πλήρης parity UI-01–14, Windows smoke/keyboard/DPI/EL-EN/high contrast, startup/RAM, εγκατάσταση και upgrade. Καμία κατάργηση legacy πριν από πιστοποίηση. Καμία νέα εισαγωγή δεδομένων στο παρόν branch.

Pass 2: δύο Heritage palettes στο vendored shared WPF assembly, default για νέες ρυθμίσεις, εναλλαγή ζεύγους, πραγματικός τίτλος ημέρας και τέσσερις συντομεύσεις. Προστέθηκαν smoke assertions. Εκκρεμεί upstream Opsis.UI συγχρονισμός και Windows CI. Δεν εισήχθησαν δεδομένα.

GIGA 3: CI build f496619 succeeded with 0 warnings/errors; smoke produced 26 captures but old assertion expected 22. Replace with explicit expected filenames for all eight themes plus compact view. Add live daily counters, featured entry navigation, reset-to-home and collapsible navigation. Pending new Windows CI and upstream UI synchronization. No data changes.

GIGA 4: previous WPF CI 46291419894 passed. Added offline historical image previews and attribution, bounded 480px thumbnails, image release when changing workspace, vector icons on seven main navigation buttons, fixed localization preserving bound content, and thumbnail smoke assertion. Existing image rights remain pending review; no data import. New build and runtime certification pending.

GIGA 5: WPF CI 46291724001 passed for 359fa5e. Dedicated settings workspace, persistent opt-out of thumbnail loading, clear image credit tooltips, preserve settings view on locale changes, settings screenshot and smoke assertions. New CI pending; full parity and upstream shared UI still pending. No new data.

GIGA 6: bilingual offline help, F1/Esc navigation, additional subsection icons, visible image status, help screenshot and smoke check. No data changes. GIGA 5 CI was in progress at start; new certification pending. Updates/installer/full parity and upstream UI remain open.

GIGA 7: WPF CI passed for GIGA 5 and 6. Added manual official-release check through existing Core UpdateChecker; no install until WPF-specific packaging is certified. Read-only legacy migration of supported theme, locale and animation settings, preserving existing WPF settings and original legacy file. Added migration smoke assertions and update workspace capture. No new data. Full update install, other legacy settings, shared UI upstream and installer remain open.

GIGA 8: fix missing System.IO and System.Net.Http in updater from CI 46292450531; previous core/package gates passed. Add default data path, strict entry launch, application icon and isolated per-user Inno preview installer with packed data smoke and SHA256 CI artifact. No stable installer, plugin or URI registration changes. Cultural development pack deliberately excluded from preview installer pending rights/distribution gate. Windows runtime prerequisite and installer E2E/upgrade remain pending. No new data.

GIGA 9: previous installer CI still running at start. Consolidated compiler/publish script, explicit Python setup, runtime prerequisite, bilingual installer, installed smoke with default library, clean install/reinstall/uninstall gate, normal launch and graceful shutdown, settings preservation and 30-second resource sampling. No true cross-version upgrade or long-running soak certified yet. No data changes; stable installer and plugin untouched.

GIGA 10: confirmed WPF/Inno build 46293779407 success. Added persistent astronomy site including legacy migration and region default, reused visible image thumbnails without global cache, Ctrl+Home returns to daily view, wrapped navigation labels, updated parity matrix with CI evidence. New CI pending. No new data.

GIGA 11: previous three CI gates green; installer artifact 15323760383. Compare shared Controls.xaml to upstream c6967f6: identical. Upstream CI fails with unavailable logs; retain proven vendored snapshot and Heritage extensions. Translate astronomy and personal calendar controls/status and add English smoke coverage. No new data.

GIGA 12: WPF/installer and footprint passed on 36ba2cd, Windows tests in progress at start. Localize history catalogue, sources and quiz UI; opt-in startup-only local personal reminder count with setting migration and smoke assertions. No network/background reminder worker, no personal data transfer or new historical data. Full calendar tools localization and long resource certification pending.

Installer requirement (29/11/2026): use Inno WizardStyle=modern dark, administrative x64 Program Files default (separate Chronikologio Heritage Preview directory), no reuse of prior preview directory, post-install launch as original user. E2E now uses default location without /DIR and asserts HKLM registration and its removal. Existing per-user preview is not automatically removed; stable WinForms installer and plugin untouched. Settings/personal data remain per-user. Pending Windows CI and visual wizard inspection.

GIGA 13: previous history/reminder WPF CI 46296056858 passed. Calendar conversion controls, automation names and computed results bilingual; English conversion smoke and screenshot. Installed idle resource gate extended to five minutes with provisional CPU/private memory/handle/thread budgets, excluding first minute. Dark Program Files requirement retained. New CI pending; no new data.

GIGA 14: dark Program Files installer CI 46296416242 passed. Interactive day dashboard counters filter events, celebrations and people; visible section label/reset; responsive shortcut columns and no residual sidebar gap. Reuse finite opt-in transition for settings/workspace/day, respecting reduced motion/high contrast/minimized state. Strict thumbnail resize failure. Compact sidebar screenshot and group filter smoke. Five-minute gate pending, visual wizard audit pending. No new data.

GIGA 15: GIGA 13 WPF build, loose/packed smoke and Inno compilation succeeded; five-minute gate still running at start. Add visible active-filter accent and accessible count/status, Ctrl+F day search, empty search state, disabled image action when no image, retained selection when still present, refreshed reminders after returning from personal calendar, settings combo styling and localized accessible names. New CI pending; no data changes, dark Program Files installer unchanged.

GIGA 16: shared UpdateChecker explicitly selects Heritage asset and isolated state; rejects legacy or mixed assets with tests. No automatic download/launch yet. Preview advances to alpha.2; E2E downloads the pinned certified alpha.1 Program Files installer (run 46296416242), verifies its SHA256, installs then upgrades, checks HKLM version, changed DLL, unmanaged file and settings retention, reinstall/uninstall. Dark Program Files preserved. Pending CI; earlier five-minute runs still executing at start. No new data.

GIGA 17: confirmed five-minute installed resource CI 46296675004 passed. Shared UpdateInstaller now validates exact selected channel for asset/hash/filename, prunes only channel files and rejects empty payload. Heritage WPF offers manual cancellable verified downloads with progress and copyable path/hash; no launch before upgrade gate. Added offline fake-server tests for channel isolation, mixed hash, mismatch and empty payload. New CI pending; no new data.

GIGA 18: alpha.2 upgrade and updater CI queued at start; launch remains gated. Localized atlas/museum/genealogy accessible names; added clear-filter actions and explicit no-data messages in atlas/museum, Enter search in atlas, filter reset smoke and English assertions. Verified update download path copy action with missing-file/clipboard handling. No automatic external data download, no new data or installer changes. Pending CI.
