# Χρονικολόγιο 2.0 — απογραφή ισοδυναμίας
Baseline application: PR #19, SHA 9a79290a07a37ce1e9339e38b7d418c4233018d4; roadmap SHA e01f6004. 275 Core + 94 WinForms/plugin, όλα τα gates επιτυχή. Startup 769 ms. Η παρακάτω απογραφή στηρίζεται σε πραγματικές διαδρομές κώδικα και δοκιμών, όχι σε WPF υλοποιήσεις.

| ID | Υπάρχουσα λειτουργία / κώδικας | Στόχος WPF και gate |
|---|---|---|
| UI-01 | MainWindow, SideRail, SearchBar, Layouts | Shell, grouped navigation, Ctrl+K, focus, shortcuts, responsive navigation |
| UI-02 | DayOverviewLayout, CalendarGrid, CalendarPanel, EventCarousel | Σήμερα, εορτές, αργίες, νηστείες, γεννήσεις/θάνατοι, GR/CY και ημερολογιακή πλοήγηση |
| UI-03 | ImageLoader, ImageStrip, PhotoBox, Flags | Ορατές εικόνες μόνο, credits, detail viewer, fallback και resource disposal |
| UI-04 | TimeToolsPage, CalendarTools, WorkdayCalendar | 5 ημερολόγια, χειροκίνητα έτη, ISO, επέτειοι, προφίλ αργιών |
| UI-05 | AstronomyPage, SkyCalendar, MoonPhaseVisual | Ημερήσια/ετήσια, εκλείψεις, τοπικές θέσεις, ακύρωση υπολογισμών |
| UI-06 | PersonalCalendarPage, PersonalCalendar, PersonalIcsImport | CRUD, επαναλήψεις, backup, safe merge, ICS, opt-in reminders, privacy |
| UI-07 | HistoryCatalogPage, HistoryCatalog, HistorySourcesDialog, HistoryLink | Πηγές, ακριβή IDs, αναζήτηση, pagination, filters, external --entry |
| UI-08 | HistoryQuizDialog | Verified-only quiz, evidence, scoring, empty state |
| UI-09 | SettingsDialog, UiSettings, Localizations | EL/EN, GR/CY, themes, animations, updates, settings migration, guide/help/history |
| UI-10 | UpdateUi, Updates, Program, PaintAudit | Safe update/verification, explicit protocol, feed publish, diagnostic equivalents |
| UI-11 | ChronikologioPlugin, PluginDataRoot, DailySnapshotService, FeedExchange | Host ABI, calendar widget, san-simera feed, stable assembly version and lifecycle |
| UI-12 | MediaArchive, TextLibrary, DayStore, pack_media.py | Identical read-only shared content, no second database; verify packed and loose paths |
| UI-13 | Inno installer, build-installer.bat | Upgrade, uninstall, optional protocol, legacy/custom file retention; no data loss |
| UI-14 | Missing modules | Atlas, museum, people identity, thematic timelines, GEDCOM, extended ICS, source approvals; explicitly not yet complete |

Current host evidence: ChronikologioPlugin.CreateCalendar returns WinForms Control and constructs CalendarPanel; GetWidgets supplies PluginWidget, BuildFeed returns public snapshot items. Preserve this ABI as a temporary compatibility adapter; full native WPF widget requires coordinated host contract verification. Standalone WPF must not load a duplicate data store or privately publish calendar records.

Shared design evidence: Opsis.UI master b2a4f8cd already exports six WPF ResourceDictionaries from canonical palettes (design/wpf, tools/export-ui6-tokens.py). New Opsis.UI.Wpf branch feat/wpf-shared-controls, candidate SHA 84d4913021def8b63effd71535c2c0a71b6f38d9, PR #4. Use this shared assembly after green CI; do not copy styles into Chronikologio independently. At this pass WPF smoke not certified; initial workflow failures lack logs and retries requested.

All UI IDs initially WPF-pending. Acceptance requires actual Windows screenshots, behavior, DPI, keyboard/accessibility, localization, performance and upgrade tests. Keep current WinForms standalone and host adapter until parity; no release or legacy deletion based on this document alone.

## Heritage — διασταύρωση 29/11/2026

| ID | Κατάσταση με αποδεικτικά | Υπόλοιπο |
|---|---|---|
| UI-01–03 | WPF smoke 46292185108: shell, day, image decode, eight themes | visual review, DPI, keyboard automation, rights |
| UI-04–08 | existing workspaces included in smoke; shared Core | full comparison against legacy, localization, startup reminders |
| UI-09 | settings/help smoke 46292185108; migration added later | all settings, full EL/EN, release history |
| UI-10 | manual update check; no install | verified WPF release asset, diagnostics/feed |
| UI-11 | unchanged host ABI | coordinated native host verification |
| UI-12 | packed and loose preview CI 46293779407 passed | distribution clearance for cultural pack |
| UI-13 | preview Inno build 46293779407 passed | installed E2E pending, true version upgrade, stable replacement |
| UI-14 | atlas/museum/GEDCOM preview | complete identities, timelines, source approval, extended ICS |

GIGA 10 adds astronomy location preference/migration, two-slot image reuse, Ctrl+Home return and wrapped vector labels. New CI pending. No new data; do not retire WinForms.

GIGA 11: all three CI workflows on 8e23dfb passed (46294279553, 46294279482, 46294279511). Installer E2E and short resource sample passed; artifact 15323129092. Shared Controls.xaml is byte-for-byte identical to upstream candidate c6967f6; upstream CI failed, logs unavailable (BlobNotFound). No merge of uncertified upstream. Astronomy and personal UI bilingual changes pending CI.

GIGA 12: history catalogue and quiz bilingual UI, local startup reminder option and migration added; new CI pending. Reminder uses private WPF calendar only and has no background worker. Other UI-06/09 gaps remain.

GIGA 13: English calendar tools and calculation smoke added (UI-04/09); five-minute installed idle resource regression gate added. Budget thresholds provisional, not measured results. Program Files/dark installer retained. Pending CI.

GIGA 14: UI-01/02/03 dashboard grouped filters, section state and compact layout, bounded thumbnail output; finite transitions. Dark Program Files E2E passed on e5bc758. New CI pending.

GIGA 15: UI-01/02/03 accessible day filters, keyboard day search, empty state and disabled image action; UI-06 refresh reminders on return from personal workspace. UI automation checks assert filter status and disabled action; screen-reader/manual DPI review pending.

GIGA 16: UI-10 channel-specific shared release check with isolated state, UI-13 actual alpha.1→alpha.2 upgrade gate using pinned previous artifact, retention assertions. Pending CI. Verified download/launch for WPF and release publishing still pending.

GIGA 17: UI-10 channel-specific download and SHA-256 UI, cancellation and synthetic test coverage. Installer launch remains gated; alpha.1→alpha.2 E2E pending. Five-minute idle resource CI passed 46296675004. No new data.

GIGA 18: UI-14 local cultural and genealogy accessibility/localization, explicit no-catalogue states, filter reset smoke. UI-10 copy verified download path; launch blocked pending upgrade evidence. New CI pending.

GIGA 19: UI-06 explicit legacy private calendar merge and upcoming filter; UI-09 window size/state persistence and migration; UI-01 deduplicated vector templates. Prior GIGA15 WPF and GIGA16/17 plugin gates green. New CI pending; no updater launch or data import.

MEGA 20: all five CI workflows passed on 548a809, including real alpha.1→alpha.2 upgrade and WPF five-minute resource gate; separate ten-minute gate is legacy WinForms. UI-10 explicit Heritage installer launch after repeat hash, channel and signature check, isolated log, initial button guard and negative tests. End-to-end live release download/launch pending official Heritage release; no silent updates.

MEGA 21: UI-01/03 reading mode and splitter, UI-10 local non-sensitive diagnostics, UI-09 updated help and shared headings. New WPF ten-minute installed gate (previous ten-minute gate was WinForms). All five previous gates green; live release update, DPI review and upstream Opsis.UI failures remain open.

MEGA 22: UI-02/07 calendar annual regional holidays and selected-year name/feast search, global holiday category, keyboard opening; actual data rules reused, official holiday verification remains open. New CI pending.

MEGA 23: UI-03 image viewer bounded zoom and accessible navigation; UI-07 reset and selection guards; UI-08 feedback and completion smoke. MEGA22 loose/packed smoke and plugin gate passed; installed E2E ten-minute gate pending. New CI pending.

MEGA 24: repair UI-08 test failure with explicit empty real catalogue case and isolated synthetic quiz UI scoring; verified-only production policy retained. UI-01/09 persisted reading/sidebar settings and keyboard shortcuts. Prior ten-minute installed WPF gates passed; latest WPF gate failed smoke, new CI pending.

MEGA 25: UI-01/03/09 adjustable reading text and accessibility localization; UI-02/07 shared bounded annual projection reused during search. MEGA24 loose WPF smoke green; new CI pending, real DPI and visual audit still open.

GIGA 26: UI-02 manual event carousel and UI-05 static lunar phase graphic migrated from legacy behavior, shared existing data/calculations. Smoke checks carousel and stale graphic reset. No new historical data; new CI pending.

GIGA 27: UI-02 full day text; UI-07 source navigation and copy; UI-10 explicit public-only feed preview/publication, isolated smoke. Automatic production feed lifecycle and concurrent writer ownership still pending. No new historical data, no installer changes.

GIGA 28: UI-10 producer/consumer contract test with pinned actual News Crawler code and canonical DLL; separate opt-in JSON copy. Automated shared feed ownership and actual running Crawler UI test remain pending. GIGA26 all five gates passed; GIGA27 installed E2E pending; new CI pending.

GIGA 29: UI-10 real consumer contract passed; cooperative writer ownership and opt-in automatic WPF lifecycle implemented, old binary coexistence and live simultaneous UI test pending. GIGA27 full WPF CI green. New CI pending.

GIGA 30: UI-14 atlas hit testing and keyboard navigation; museum reactive filtering, provenance display, source action guard; private genealogy clear. GIGA29 real consumer and loose smoke green, remaining gates pending. New CI pending.

GIGA 31: UI-01 responsive header, active navigation accessibility and group expansion, UI-01/03 common workspace splitter; smoke assertions. GIGA30 WPF smoke and real Crawler contract passed, installed E2E pending. Upstream Opsis.UI failed and logs unavailable; actual DPI and final visual audit pending. New CI pending.

GIGA 32: UI-10 Heritage prerelease discovery and numeric ordering, exact asset channel and hash, separate list cache; synthetic HTTP/download tests. Live release upgrade still pending, legacy stable unchanged. GIGA31 WPF smoke passed, installed E2E pending. New CI pending.

GIGA 33: UI-01/09/13 explicit per-monitor DPI manifest, installed-process awareness gate, header geometry and scaled render matrix 125/150/200%. Physical monitor transitions, screen-reader and manual visual checks pending. GIGA30 full WPF CI green. GIGA32 updater Windows tests pending at start. New CI pending.

GIGA 34: UI-09/13 alpha.3 source preparation, single version source for installer, DLL/install version checks, alpha.2->alpha.3 upgrade fixture, private calendar retention. GIGA31 full WPF CI green; GIGA33 smoke/scaled render gate passed, installed gate pending. Live release updater and physical monitor audit remain open. New CI pending.

GIGA 35: UI-13 repair GIGA34 build-script corruption, syntax gate, pinned baseline reconstruction fallback and audit. Alpha.3 not certified yet. Rebuild uses same source but not guaranteed byte-identical installer. New CI pending.

GIGA 36: UI-06/14 explicit yearly ICS subset and preview/merge; preserve existing conservative default, reject Feb 29 semantic mismatch and unsupported recurrence. UI-13 valid populated synthetic retention fixture. Alpha.3 and new CI pending.

GIGA 37: UI-14 complete catalogue traversal with bounded page UI/map, shared pager and synthetic multi-page smoke; no new data. Alpha.3 CI remains pending; GIGA34 failed packed script, GIGA35 loose smoke green at initial check.

GIGA 38: repair CS0119 pager build failure and installer version validation failure; explicit version resources and numeric comparison. UI-14 sibling membership and bounded private back navigation. Alpha.3 not yet certified; new CI pending.

GIGA 39: UI-07 shared pagination and stable submitted filters, chronological list mode, reuse evidence view with citations; UI-14 sibling membership unit tests. GIGA38 compiled and reached installed gate; final CI pending. No new data.

GIGA 40: UI-09 appearance reset preserving unrelated preferences; UI-10 opt-in one-shot startup update check, isolated cache, notification and explicit download handoff; smoke opt-in without network, real release pending. GIGA33 full WPF CI green. New CI pending.

GIGA 41: UI-02 restore domestic/world classification using shared Core Countries, localized counters/filters and expandable daily names/variants; reading mode respects visibility; real-library assertions. GIGA40 CI queued at initial check. New CI pending.

GIGA 42: UI-02 restore interactive daily historical year sequence, source numeric years, filtered virtualized list and keyboard selection, reading mode; UI-01 align new sidebar items. GIGA38 full alpha.3 WPF installer CI 46355397192 green. New CI pending.

GIGA 43: UI-09 system appearance preference, focus-return refresh, high-contrast refresh and Ctrl+T parity; preserve existing Opsis palette scope and no polling; 44 capture expectations. New CI pending.

GIGA 44: UI-01/09 common list item selected/focus states, existing native list semantics retained, actual container visual-state smoke and 45 capture matrix. GIGA39/40 full WPF passed, GIGA43 Windows/footprint passed. Upstream shared controls still blocked by failed CI; local vendor change only. New CI pending.

GIGA 45: UI-01/09 shared noneditable combo popup appearance and focus, native editable fallback, popup state smoke; UI-04 annual holiday year selection. GIGA41/42/43 full WPF CI green, GIGA44 installed gate pending. New CI pending; manual accessibility pending.

GIGA 46: UI-01/09 shared DialogChrome for four dialog paths, owner resource release smoke; repair GIGA45 popup synchronization failure with explicit binding and dispatcher-aware state assertions. GIGA44 full WPF passed. New CI pending.

GIGA 47: UI-06 prevent filter-induced edit ID loss, memory-only draft restoration and explicit discard confirmation; preserve original revision for writes, test same-ID edit. GIGA46 all six CI green. New CI pending.

GIGA 48: UI-06 conservative ICS series exception/cancellation and duplicate local ID guard with tests; UI-14 persistent source attribution and hash independent of action status. GIGA47 all six CI green. New CI pending.

GIGA 49: UI-14 bounded private genealogy paging and complete relation navigation; shared source dialog across history/atlas/museum with HTTPS guard. GIGA48 four CI green and WPF smoke passed, installed/resource gates pending at check. New CI pending.

GIGA 50: UI-01/04/09 shared static chrome localization, bound data protection, localized themes/date picker, calendar keyboard activation and accessible labels; bilingual round-trip smoke. GIGA48 full WPF passed, GIGA49 smoke and four CI passed. New CI pending.

GIGA 51: UI-09 repair failing GIGA50 bilingual smoke with explicit local labels, preserved bindings and separate diagnostics; UI-14 distinguish pack manifest consistency from independent provenance and preserve coastline attribution. GIGA50 smoke failed, new CI pending; no claim of corrected runtime until green.

GIGA 52: UI-10/11 integrate candidate plugin ZIP ABI gate and harden shared-feed producer size, bounded equality check and invariant wire-date contract. Regression tests added; exact-head CI pending. No new source approvals or release.

GIGA 53: UI-10/11 repair shared Core compile regression (CS1739) with portable bounded read loop; retain canonical byte comparison, EOF, invariant dates and size checks. Prior independent plugin/host/Crawler gates green on f31f808, GIGA52 failed. New CI pending.

GIGA 54: UI-14 reduce repeated relationship projection and cap inline presentation while retaining complete chooser, show explicit IDs for homonyms/unnamed people, regression and synthetic smoke. Prior corrected Core builds in real Crawler and packed host passed; new CI pending.

GIGA 55: UI-14 local cultural catalogue validation hardening (malformed CSV header, invalid JSON IDs, duplicate rights fields, array size and file stability), regression tests. No new rights certification or data; new CI pending.

GIGA 56: UI-14 cultural pack integrity (bounded manifest, unique keys/names, length and SHA-256 independently verified, stable coastline read), unit tests. GIGA55 all seven CI passed; no new data or release approval. New CI pending.

GIGA 57: UI-14 Pleiades GIS compatibility for date-less place exports, honest unknown temporal ranges and disabled year filter, regression/smoke, existing external-source CI trigger. Exact rolling archive and contributor review remain pending. No new historical data committed.

GIGA 58: UI-14 actual Pleiades/Met/Natural Earth source pack passed Core and WPF smoke (46382904567). 42,439 actual places, no invented temporal bounds. Retention workflow added; Git bytes, individual source rights and public packaging not yet certified.

GIGA 59: UI-14 retain exact real Pleiades in Git (60c39a7); permanent offline Core and loose WPF pack regression gate. GIGA57 all eight CI passed. New exact-head CI pending; public package remains excluded.

GIGA 60: UI-14 fix probable Windows checkout EOL conversion of Met JSON with exact-source -text attributes; preserve hash/length contract, diagnostic filenames and byte counts. Prior WPF gate failed retained check after atlas/coast passed. Seven other gates green. New CI pending.

GIGA 61: global search full pagination, one shared CataloguePager, active query/category snapshot and bounded display details; real-library navigation smoke. GIGA60 offline data and loose WPF gates passed; exact-head CI pending.

GIGA 62: name search partial/exact, variants, full shared pagination, stable submitted filters, clear and empty action state; real annual projection smoke. GIGA61 real-library WPF smoke passed. New CI pending.

GIGA 63: history context same year and exact recorded-name candidate references, bilingual WPF actions, existing pagination, no identity inference, Core and WPF smoke. New CI pending.

GIGA 64: atlas/history cross-catalogue text-search navigation in both directions, no inferred links, missing catalogue handling, shared pager and shell smoke. Full relationship graph and temporal/geographic evidence remain pending. New CI pending.

FINAL GIGA 1 batch A/B: UI-07 numeric timeline range presets; UI-14 private ancestor/descendant navigation and combined recorded museum facets; Core and WPF tests. Remaining functional parity and release gates are not closed. New CI pending.

FINAL GIGA 1C/D: UI-06 supported full ICS export, opt-in private notes, equivalent P1D import, preserved IDs and conservative leap-date policy; WPF actions and preview. Timed/multi-day/complex recurrence and closed-app notifications remain open. New CI pending.

FINAL GIGA 1E/F: UI-06 daily closed-app reminder implementation through per-user Windows Task Scheduler, no permanent worker, explicit opt-in, private counts only; real registration gate added. Uninstall cleanup and scheduled notification E2E pending. New CI pending.

FINAL GIGA 1G/H: UI-06/13 actual scheduler registration gate green; exact-action/SID uninstall cleanup, foreign-task retention fixture, reconciliation of stale enabled preference. Actual notification execution and new installer CI pending.

FINAL GIGA 1I: UI-05 independent 2026 USNO/NASA time fixtures, DST civil-day bounds, bilingual annual event labels and local/UTC display. Certification pending new CI; no claim of full astronomical accuracy.

FINAL GIGA 1J/K: UI-07/14 transparent keyword topic timelines and shared exact HTTPS source navigation; existing index/pager/dialog reused, matched terms/URLs visible. Verified taxonomy and identity assignments remain pending source work; astronomical sample reference tests passed in Windows CI 46399662060. New CI pending.

FINAL GIGA 1L: UI-07/14 single shared pager upgraded with first/last/direct jump, validation and accessible page number; applies to history, atlas, museum, name/global search and genealogy reference dialogs. Atlas WPF regression added. New CI pending.

FINAL GIGA 1M/N: UI-06 selective ICS import and conflict preview, stable local type for full export, existing private data retained. Core regressions and WPF selection smoke. Timed/multi-day/complex recurrence remains open; no schema migration yet.

FINAL GIGA 1 functional consolidation: UI-06 extended one-off UTC/floating and all-day spans, v1/v2 storage guard, WPF editor/preview and date-based reminders, old storage protected. Complex recurrence, TZID and actual notification E2E remain open; verified taxonomy/identity requires phase 2 source evidence. Candidate freeze and exact CI required before closing stage.

FINAL GIGA 1 recurrence/notification follow-up: prior exact candidate 8/8 PASS; UI-06 advanced bounded all-day cadence and v3 storage, WPF editing, actual task-launch installer E2E added. New CI required. BYxxx, TZID and exception sets remain open; UI-14 verified identities/taxonomy source review remains open.

FINAL GIGA 1 date-set follow-up: 8/8 previous exact candidate PASS, installed scheduled reminder gate PASS. UI-06 EXDATE/RDATE with RRULE for single-day all-day events; canonical storage v4 guard, WPF edit, tests. TZID/BYxxx/detached exceptions remain unsupported; new CI pending.

FINAL GIGA 1 TZID: explicit optional import conversion for one-off known IANA time zones using installed system rules, UTC timestamps preserved across midnight and DST, no new storage version. Unknown zones, invalid/ambiguous local times, mixed zone endpoints and all TZID inputs when VTIMEZONE definitions are present remain excluded. WPF opt-in and warning, Core regressions for Greece and UTC roundtrip. Custom VTIMEZONE, BYxxx, detached exceptions and timed recurrence remain open; new CI pending.

FINAL GIGA 1 extended ICS: bounded weekly BYDAY (plain weekdays, Monday week start), monthly BYMONTHDAY (positive/negative day numbers), DTSTART must match; all-day spans can recur with date sets, timed UTC/floating spans can recur with COUNT or no end; export concrete dates with shifted span, version 5 guard, WPF editor/display and regression fixtures. Remaining unsupported: other BYxxx, WKST overrides, custom VTIMEZONE, detached RECURRENCE-ID, timed UNTIL/EXDATE/RDATE and zoned recurring local time. No claim of full RFC 5545 support. Exact new CI required.

FINAL GIGA 1 extended ICS follow-up: strictly validated single STANDARD VTIMEZONE with equal TZOFFSETFROM/TZOFFSETTO, opt-in UTC conversion, reject any changing/unsupported embedded definitions without substituting system rules. Detached all-day STATUS:CANCELLED with exact date RECURRENCE-ID, matching supported master and valid occurrence, converted to EXDATE without altering COUNT. Orphans or ambiguous series rejected; no automatic overwrite. Core regression fixtures and WPF disclosure updated. Remaining unsupported: changing VTIMEZONE/DAYLIGHT rules, moved or edited detached instances, further BYxxx selectors/WKST, timed UNTIL/exception sets and local-zone recurrence. Exact new CI pending.

FINAL GIGA 1 selector expansion: previous exact SHA 28bfc8cde8c6ded0e074d0197b4862fec0fa367e 8/8 CI PASS (46418066724, 46418066804, 46418066690, 46418066695, 46418066823, 46418066966, 46418066726, 46418066673). Added bounded date-only period candidates for BYDAY (plain and monthly/yearly ordinal), BYMONTHDAY, BYMONTH, BYSETPOS and weekly WKST, with DTSTART validation, COUNT/UNTIL and EXDATE precedence, v6 guard, WPF labels and regression fixtures; based on RFC 5545 section 3.3.10 https://www.rfc-editor.org/rfc/rfc5545.html. Remaining unsupported include BYWEEKNO, BYYEARDAY, time selectors/subdaily frequencies, dynamic VTIMEZONE, moved/edited detached instances, timed UNTIL/date-time exceptions and zoned recurring local time. New CI pending.

FINAL GIGA 1 annual selector extension: supports bounded YEARLY BYYEARDAY and BYWEEKNO, negative values, week-year boundaries, WKST for week numbering, and no ordinal BYDAY with BYWEEKNO. Version 7 storage guard, roundtrip and date-boundary fixtures. BYYEARDAY combined with BYWEEKNO remains excluded, as do subdaily selectors, variable embedded VTIMEZONE, moved detached instances and timed exceptions. Previous exact CI partially complete at start (five passes); new certification required.

FINAL GIGA 2 source review consolidation: isolated fresh staging and atomic pack publication under source-staging/cultural-data; refuse retained cultural-data overwrite and stale pack reuse. WPF smoke alone can select the fresh review root; runtime remains offline. All 12 source workstreams reviewed/documented with specific prerequisites (11 pending, 1 restricted, zero blanket approvals). Official CC0/CC BY/public-domain evidence recorded. Bounded official Wikidata review of five preselected QIDs preserves source revision, exact statements, qualifiers, ranks and references; no automatic identity matching or release. Commons high-priority file metadata review uses exact file pages and no media download, no automatic rights grant; original hash is not local derivative proof. New review artifacts and tests; actual network results and new CI pending. Existing offline snapshot remains byte-for-byte unchanged. Final GIGA 1 remaining ICS limitations are unchanged; neither phase marked complete.

FINAL GIGA 1 timed-series extension: exact UTC/floating date-time UNTIL, converted to an inclusive date cutoff only for a single fixed start clock per day; original timestamp retained for export. EXDATE/RDATE with matching timestamp type and original start clock normalized to date sets, emitted as date-time values; incompatible clocks and mixed types rejected. Version 8 guard and Core roundtrip fixtures. WPF edits retain rules and dates. Arbitrary timestamp additions, time-of-day BY selectors, dynamic zones and edited detached occurrences remain unsupported. FINAL GIGA 2 isolated pack unit test passed in 46424401294; actual external results still pending at last check. New CI required.

FINAL GIGA 2 actual evidence: external source staging run 46424401294, job 141867531710, all steps PASS; 42,439 places, 1,429 coastlines, 8 museum records (identical retained hashes), 5 Wikidata authority candidates and 18/18 priority Commons file pages resolved. Artifact 15379274928, SHA-256 11970b1a803483be16c9fd4ad9c9ba90022013c0be3b85523553706272de37c6, expires 2027-02-28. Evidence only; no automatic identity linkage or local image equivalence. Source register updated with actual evidence hashes and run. Retain evidence permanently before expiration; release approvals remain pending.

FINAL GIGA 1 interoperability consolidation: optional explicit finite occurrence import via pinned stable iCal.NET 5.2.4 (MIT; NodaTime 3.2.2 Apache-2.0), isolated in Chronikologio.Ics so Core and OPSIS plugin do not acquire the new dependency. Supports time-of-day selectors, subdaily evaluation, combined selectors, fixed-window expansion of known IANA zoned series and detached single-occurrence moves/cancellations. Input 128 KiB / 100 components / 366-day window / 20,000 scanned occurrences / 5,000 imported rows; exact original occurrence identities; existing local data wins, no network/alarms/attachments. Existing normal ICS import and persistent series unchanged. Advanced mode is explicitly a snapshot, not an editable recurring series or synchronization; custom embedded dynamic VTIMEZONE and RANGE=THISANDFUTURE remain unsupported. iCal.NET v6 custom VTIMEZONE support is prerelease; do not claim full RFC 5545 or phase completion. New CI, dependency/installer verification and regression tests required. Source: https://www.nuget.org/packages/Ical.Net/5.2.4 and https://github.com/ical-org/ical.net/releases .

FINAL GIGA 1 advanced importer repair: exact prior SHA 38561e8d44245e0f5b406b6f8f9203299c44471a failed WPF compilation (46426992333, job 141876388896, CS0104 ambiguous Calendar). Qualify Ical.Net.Calendar explicitly. Add input validation for UID, calendar scale, frequency, interval and seconds; actual hourly / arbitrary-clock RDATE+EXDATE regression; WPF smoke exercises advanced file parsing, selectable preview, isolated save and repeat merge. New exact CI must pass before any further changes. Advanced import remains finite expansion, not full persistent series; custom embedded dynamic VTIMEZONE and ranged overrides remain unsupported. No phase completion claim.

FINAL GIGA 1 persistent originals: exact preceding candidate 1698d231b0625096aed0169b72d9b85d78d37cad passed all eight workflows (Windows 46427816092, WPF 46427815956, long resource 46427815996, footprint 46427816036, external source 46427816004, OPSIS 46427815960, ABI 46427815962, Crawler 46427816030). Added local content-addressed ICS series archive (50 originals, max 128 KiB each), explicit unencrypted metadata consent, hash validation, immutable exact original storage, deduplication, date-window re-evaluation after restart, selectable occurrence import, exact original export without overwrite, explicit removal, Core and WPF smoke fixtures. Existing private JSON remains unchanged; archive originals require separate export/backup and do not automatically feed reminders or synchronize edits. Advanced evaluation still excludes custom embedded dynamic VTIMEZONE and ranged THISANDFUTURE; archive accepts only inputs passing supported evaluation. This is persistent original preservation, not native editable advanced series. New CI pending; do not mark phase complete.

FINAL GIGA 1 archive integration: exact preceding candidate 3243fcd15951c8cc31e2f7035065eb8eaf70fd7e passed 8/8 (Windows 46454547385, WPF 46454547340, long resource 46454547267, footprint 46454547313, sources 46454547347, OPSIS 46454547312, ABI 46454547304, Crawler 46454547322). Added explicit complete JSON bundle (separate format; private calendar backup plus exact hashed originals), validated merge with local records winning, no overwrite, rollback of newly added archive files on ordinary failure. Not crash-atomic across both stores. Legacy JSON backup retained. Opt-in archive reminders for startup and scheduled count-only task, starts within chosen dates (UTC for zoned events), deduplicate materialized IDs, flag unavailable originals; no new resident process. Tests for restore, duplicate merge, local conflicts, hash tampering, opt-in. Remaining: dynamic custom VTIMEZONE, THISANDFUTURE, native editable advanced series, plus actual certification of this commit. No phase completion claim.

FINAL GIGA 1 complex-series editing and range overrides: add explicit WPF RFC 5545 source editor with validation/occurrence preview before save, confirmation and content-addressed replacement with stale-id check; unchanged text preserves original bytes. Already imported rows remain independent. Support bounded THISANDFUTURE in all-day, UTC and floating series (shift/duration <=366 days), cancellation, later range changes, single-instance overrides and stable original occurrence IDs; named-zone ranged changes remain rejected. Added regression tests. Replacement writes new content before deleting old; ordinary deletion failures roll back, not crash-atomic. Dynamic embedded VTIMEZONE, named-zone ranged overrides and graphical structured series editor remain open; no phase completion claim. Exact new CI required.

FINAL GIGA 1 embedded zone extension: bounded custom VTIMEZONE evaluator for fixed offsets or exactly two coherent annual STANDARD/DAYLIGHT transitions (ordinal weekday/month; same starting year; evaluation after both initial observances), using declared TimeZoneInfo custom rules, not an installed replacement. Wall-clock recurrence transformed only for matching UID and homogeneous custom zone; exact original remains archived. Reject unknown custom patterns, embedded UTC UNTIL, DURATION, mixed zones, offset-crossing duration, gaps/folds and dates before validated rules. Known IANA THISANDFUTURE accepts wall-clock shifts with anchor shift/duration consistency and per-instance duration check, including DST on different dates. Added independent expected-offset fixtures and stable IDs. Remaining: other dynamic/historical VTIMEZONE rule sets, custom UNTIL/DURATION, crossing-transition ranges, graphical rule editor and crash-atomic multi-store changes. New CI pending. No phase completion claim.

FINAL GIGA 1 visual RRULE editor and custom time limits: master VEVENT selection, FREQ/WKST combos and separate fields for every supported BY selector, INTERVAL/COUNT/UNTIL. Add/change/remove RRULE only, preserving unrelated properties and folded source on unchanged rules; validate actual occurrence window before applying to draft, then existing explicit archive save. Core and WPF smoke tests. Custom embedded zone UTC UNTIL converted to equivalent unambiguous local boundary; bounded positive DURATION accepted where no offset transition changes elapsed length, and DTEND/DURATION mutual exclusion enforced. Reject ambiguous cutoff, crossing-transition duration and unsupported historical/multiple observance patterns; no full RFC 5545 claim. Remaining: broader historical VTIMEZONE, crash-atomic multiple-store operations, certification; graphical controls do not edit all event fields or detached exceptions. Previous exact CI 6/8 passed at last check, WPF and resource gate running. New CI pending.


### FINAL acceptance — 17ace68 exact baseline and legacy keyboard parity (02/12/2026)

- Exact 17ace68fde1f2b5411ff5811dfed07b14ce30a9c: 22/22 CI passed, no cancellations; Windows 46868952438, WPF 46868952338, long resource 46868952375, installer footprint 46868952293, atlas assessment 46868951983, ICS 46868952285. ICS production frozen; 106 unit and six process-kill cases previously certified.
- Actual legacy MainWindow.HandleShortcut has Ctrl+comma and Ctrl+1–4 missing from WPF PreviewKeyDown. Restore these five routes, central dispatch used by keyboard and smoke, test exact modifiers, Escape and F1, preserve WPF Ctrl+K global search and existing draft retention path. Bilingual guide documents shortcuts, private backup/resume and accurate preview status.
- UI-01/09 keyboard dispatch implementation complete subject to new WPF gate; physical monitor/screen-reader manual acceptance, public release update, upstream shared UI native host contract, remaining content rights and owner release authorization remain outstanding. No production ICS, cultural catalogue or installer changes. No overall 100% claim.


### FINAL acceptance — automatic country language and resilient legacy migration (02/12/2026)

- 4ab48e0 at checkpoint: 17/22 CI passed, five running, zero failures; keyboard WPF smoke not yet certified.
- Actual legacy UiSettings.Language supports auto/el/en and MainWindow resolves through Countries.Resolve. WPF omitted auto and discarded it on migration. Restore third picker option, preserve existing explicit-language indices, use the same country resolver on startup, locale change and scheduled reminder, roundtrip auto without replacing explicit selection. Existing WPF defaults unchanged; do not silently enable startup updates from legacy settings.
- Harden legacy width/height migration against null/string/nonfinite numbers without losing other valid settings. WPF smoke tests auto migration, invalid dimensions, exact unchanged legacy bytes, country switch and explicit override. No production ICS, cultural data, installer or legacy host changes. New CI pending.


### FINAL acceptance — astronomy location settings parity (02/12/2026)

- Restore missing central astronomy location setting from legacy SettingsDialog; use the actual SkyCalendar.Sites list and shared bilingual site labels, including automatic country selection. Explicit workspace changes synchronize to central settings; resetting to auto is available without editing JSON. Reopening already active astronomy workspace no longer discards in-progress results or cancels an annual calculation.
- New Windows WPF smoke verifies persisted explicit location, synchronization between workspace/settings, same-page identity, automatic Cyprus/Greece selection and preserved auto preference. Existing astronomical calculations and data unchanged. No ICS or installer changes; exact CI pending.


### FINAL acceptance — active workspace navigation parity (02/12/2026)

- Legacy MainWindow.OpenPage returns without rebuilding when already on the selected page. WPF was eagerly creating a new workspace on repeated navigation, resetting filters and potentially private genealogy selections. Introduce lazy generic OpenWorkspace factory, reuse only the currently visible instance across eight newly covered routes (calendar tools/browser, names, global search, history, atlas, museum, genealogy); astronomy and help use the same path. Personal workspace retains its separate draft mechanism. Real departure continues disposal and release; no persistent private genealogy cache. Explicit feed/diagnostic/update/day-text actions retain their refresh semantics.
- WPF smoke checks active identity, actual release on departure and fresh instance on return for eight workspaces, plus preservation of historical search and atlas state. Existing data, astronomy calculations, ICS, installer unchanged. New exact CI pending. At start 2178bc5 5/22 PASS, 9407824 18/22 PASS, 4ab48e0 20/22 PASS; no failed workflows at checkpoint.


### FINAL SPRINT 3/8 — accessibility contracts and physical UI review (04/12/2026)

- 35dedd69 exact checks initially 18/24 successful, six running, zero failures; rights/payload synthetic gate passed. WPF actual published payload verification still running at checkpoint. Pilot 47289483979 job 144894147286 PASS, 16 originals and 18 additional different-decoded-pixels, no provider stop. Exact artifact 15819572962 SHA256 fe14c1ee4cffecc96b8e18e6dc127ad18a4c5ded304d023779af9cc3a856a2c6 appended to registry. Cumulative 231/591 tasks, 216 pages, 360 pending; prior cycle retained at 68eaddde.
- Add stable automation IDs and explicit bilingual names for shell, search, list and settings controls, actual WPF automation peer name/ID/pattern assertions in existing EL/EN smoke. Shared WorkspaceUi buttons get accessible names. Add large virtual 1920x1080 viewport at 200% render in two Heritage themes and metadata check (not physical 4K). New --review-ui uses temporary preview settings/private calendar, startup checks suppressed by existing smoke guard; no installer changes. Add manual BAT and checklist; not a sandbox and physical results remain NOT RUN. New exact CI pending. No changes to shared Opsis.UI vendor framework, production ICS, cultural corpus or public release authorization. Rebased on concurrent docs-only 0c44498a, preserving the parallel plan.


### FINAL SPRINT 4/8 — cultural navigation resilience and virtual viewport repair (04/12/2026)

- 7d83bd5f WPF 47290442019: build, retained snapshot and actual smoke passed; new large PNG validator failed because HWND limited by runner display (1976x1418). Keep strict 3840x2160 target; explicitly measure/arrange actual content at 1920x1080 DIPs independent of HWND, render without subsequent parent layout, restore original size. New CI needed, physical review remains open.
- Pilot 47290442144 job 144897271198 PASS, 14 originals, 15 new differing decoded samples, no provider stop. Exact artifact 15820019240 SHA256 f81ed680d15bfba356665ee96f1f7a5a5b312c0cb7dc2674e78ca05fa5d7ae70 appended to registry. 246/591 tasks, 230 pages, 345 pending. Previous cycle retained at 91a9777d.
- Atlas: accent-insensitive title, exact identifier or full source URL, strict Pleiades-only HTTPS action from recorded HTTP source without mutating original evidence. Museum: exact object ID / URL and folded text search; reject bad optional expansion without hiding base, explicit warning. Authority: same safe fallback for pinned optional expansion with warning; no inferred identity. GEDCOM: reject duplicate version/charset and nonempty HEAD. Add four new Core test methods and one existing test extension. Preserve concurrent embedded-resource audit e4eea259, development-only cultural pack policy; no additional external source acquisition, source modification, atlas geometry acceptance or Synaxarion permission. No public release authorized. New CI pending.
