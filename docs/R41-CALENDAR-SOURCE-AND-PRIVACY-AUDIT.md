# R4.1 calendar source and privacy audit — 2026-12-18
Baseline: 8fd5fed107e28dde9ddb30da520e926cbb94d06b; inspected successor 99874392c7b1af8b629160b418c9e7387d145127.
No duplicate replacement of existing genealogy graph, calendar ICS, atlas or source tooling.

## Existing scoped evidence
- Windows run 50275021858 job 155066626336: rights inventory, lossless footprint and source register/schema/access policy steps PASS, despite two subsequent unrelated historical identity Core failures (520/522). Full run not accepted.
- Exact inventory: 3267 image files, 3267 declared paths, 3267 image declarations; 546 source review tasks including 18 high priority; 736 creator-unknown declarations. License labels: CC BY 2.0 172, 2.5 20, 3.0 88, 4.0 182, CC0 137, Public Domain 2668. These are metadata labels, not clearance.
- Synaxarion rows in the audited filename scope: zero; the explicit dataset rights status remains permission-not-established. Do not infer general text clearance or removal of all derivative material.
- tools/source-register.json: 17 candidates, 16 pending, 1 restricted. Candidate inventory is not external access permission. Source evidence and retained cultural pack already exist.
- WPF run 50275021954 job 155066626984 PASS: retained offline cultural snapshot, real-library WPF smoke, theme captures, scale checks and installed preview acceptance. 125/150/200% heritage render dimensions and large 3840x2160 virtual viewport passed; not physical monitor evidence. Existing genealogy RunSmoke tests search, relation navigation, back, graph, pagination and clear. The smoke is synthetic, not a private user dataset.
- Existing Core GEDCOM parser bounds file size, people/family/relationship counts, rejects cycles/dangling references and ignores attachments; preview is intentionally memory-only, no GEDCOM export. Personal calendar ICS export and import/preview/merge already exist separately. Do not conflate the two.

## New privacy hardening
Require explicit affirmative import confirmation before reading GEDCOM; cancellation performs no read. On rejected input preserve previous preview and avoid displaying exception paths or private content. Implement IDisposable for existing workspace teardown: clear loaded document references, search, pager, relations and back stack; reject further import after disposal. This is reference cleanup, not guaranteed memory erasure. Extend existing WPF smoke using synthetic input only to verify cancellation, acceptance, failure privacy and disposal. No export or network path introduced.

## Criterion boundaries
GS2-C01.1 inventory of calendar sources and declared rights: supported by exact scoped inventory and register step; rights approval not granted.
GS2-C03.1 WPF navigation and genealogy integration: supported by previous exact WPF smoke success; newest changes require new CI.
GS2-C01.2 offline provenance and data safety remains broader than tested schema and snapshot integrity.
GS2-C03.2 all-culture accessibility remains broader than virtual render and EL/EN GR/CY fixtures.
GS2-C03.3, GS2-C01.3, GS3-C06.2 require independent rights/source decisions; no public production acceptance.
GS3-C06.3 remains partial pending final consent/privacy matrix and GEDCOM export scope decision (currently unsupported).

## ULTRA GIGA 12 — atlas and plugin reconciliation
- Existing historical timeline filters, literary atlas layer (16 candidate author locations), source links, retained Pleiades catalog and map picking already implemented; no duplicate data acquisition or claims of independent historical accuracy.
- Atlas UI: fit mapped points on the current page; world fallback for wide/dateline-spanning sets; explicit mapped/unmapped page counts; disabled coordinate actions for unknown locations; copy WGS84 in invariant format; keyboard +/- and End plus accessible zoom labels. Extended actual WPF smoke for fit, overlaps, unknown coordinates, page status and dateline fallback. No official boundaries inferred.
- Recovered GS3-C05 scope in central TASKS.json is a reconstruction from R3-NEXT-40, not the original byte-verified specification. Existing plugin implements IPluginWidgetProvider/IPluginHostSettingsAware, calendar replacement declaration, san-simera feed, stable numeric version, host-managed updates, start/stop and pause/resume; ContractTests, HostLoadingTests and PluginTests already cover core contract and idempotent retirement. Exact earlier hosted coexistence evidence is recorded under GS3-C05.3. Do not duplicate the adapter or change ABI. Original scope and host fallback after crash/stop require separate owner-side exact evidence; GS3-C05.1/.2 remain open.

## ULTRA GIGA 13 — exact CI follow-up and matrix extension
- 10 Windows 50303161927 and WPF 50303161846 PASS; 11 Windows 50304376099 and WPF 50304375223 PASS (privacy smoke, packed and installed acceptance).
- 12B Windows 50305515004 PASS: 526 Core and 98 Plugin primary cases, zero skipped/failed; targeted repeats also passed. WPF 50305514928 embedded resources PASS but preview failed with "Atlas to history text search failed." Newly added smoke left UNKNOWN POSITION selected instead of the existing UNKNOWN DATE fixture. Restore prior fixture after the unknown-location test and assert both the preserved cross-search action and disabled coordinate actions; no regression test removed.
- Extend the existing render-only WPF smoke to exercise 2 regional stores × 2 explicit UI languages × 9 themes (36 combinations) using the existing UIA names/patterns, calendar language, header layout and selection checks. No extra screenshot count, no repeated full installed smoke matrix, no physical screen-reader certification. Fresh exact CI required.

## ULTRA GIGA 15 — private query and picker hardening
- Exact 14 candidate 1f37500: Windows 50336775114 and WPF 50336774992 completed success; no physical acceptance.
- GEDCOM picker opts out of recent documents; private query disables WPF undo/redo and spell-check, shares Core search length limit, handles oversized programmatic queries without replacing results. Raw owned UTF-8 byte buffer cleared in finally on success/failure; managed strings, OS caches, shell history outside this dialog and explicit user copies are not guaranteed erased.
- Synthetic regression coverage: consent cancellation with an existing preview, sanitized access/format/argument failures, oversized queries, clear/reimport/disposal, picker configuration, invalid UTF-8 and exclusive file access after reading. No GEDCOM export or network integration added; exact new CI required. No historical criterion credit until accepted.

## ULTRA GIGA 16 — source register fail-closed syntax
- Reused the existing offline register validator and required workstream coverage. Reject ambiguous whitespace/control/backslash URLs before parsing; reject IP literals, single-label and local DNS suffixes, malformed DNS labels, credentials and nonstandard ports. This is syntax validation, not DNS resolution, SSRF protection or permission to access a source.
- Reject malformed source records/status types, noncanonical EXT IDs, empty blocker strings and duplicate JSON object keys at the CLI load boundary. Synthetic tests exercise each rejected class; preserve all 17 actual pending/restricted records and current rights declarations. No network request, automatic source approval or release authorization added. Exact CI required.

## 2026-12-19 ULTRA GIGA 17 — historical workspace keyboard and query admission
- Reuse the current history/atlas cross-navigation and paging. Reject oversized programmatic and cross-catalogue queries as well as manual inputs; clear old results, sources and map actions rather than applying a truncated query. Add synthetic smoke assertions. Plain Enter in search and year fields submits; modified/repeated keypresses do not. Mark result status as polite live region. No invented historical sources or approval; exact WPF CI and physical accessibility required.

## 2026-12-19 ULTRA GIGA 18 — isolated intro controls
Existing installer-only WPF intro gains accessible EL/EN mute and volume, focus on skip, single-start guard, smaller work-area sizing, reduced motion before opening video and bounded video size. Existing video hash, decoder timeout, no settings/network and fallback remain intact. R7 bytes and branding still reviewed separately. No native playback claim; exact CI pending.

## 2026-12-19 ULTRA GIGA 19 — intro preferences
Existing Appearance card gains Never (default), Once per explicit selection (one persisted attempt, including skip), Always, and explicit modal preview. Existing player reused; app-owned preview suppresses process exit status, honors system reduced motion/high contrast, never runs in review/smoke or automatically over deep links. Once is persisted before showing; a failed write suppresses playback and retains old state. Preview does not consume Once. Settings remain in the WPF preview profile. Synthetic persistence/control tests added to existing smoke. Current media unchanged; recovered R7 branding and candidate admission separate. Native playback/splash remain open.

## 2026-12-19 ULTRA GIGA 20 — branded startup splash
Integrated a theme-aware, non-interactive startup overlay into the existing WPF shell, reusing the existing static calendar BrandMark and current localized version/title; no invented logo asset or second startup process. One render followed by 240 ms fade only if the existing motion preference and Windows accessibility settings allow it; otherwise immediate dismissal. No artificial hold, no network, no second animation timer. Explicit review/smoke/deep-link launches bypass the overlay, and the optional intro runs after dismissal. Smoke exercises motion matrix and overlay cleanup. Physical screenshots/native acceptance pending; no R7 production activation.

## 2026-12-19 ULTRA GIGA 23 — startup visual evidence
Extend the existing isolated WPF smoke and artifact (no parallel gallery) with 16 required PNG captures of the actual startup overlay and Appearance settings, EL/EN × heritage light/dark × 96/192 DPI × two surfaces. Verify dimensions, PNG density and accessible localized controls; restore smoke state. No media playback, physical monitor review or production approval claimed. Exact CI pending.

## 2026-12-19 ULTRA GIGA 27 — repair implementation (Heritage Preview scope)
Existing installer now detects the exact registered same-version HKLM64 preview identity and exposes EL/EN repair mode with explicit /REPAIR. Original registered path required; intro and relaunch suppressed. Existing disposable lifecycle damages the assembly/removes poster, verifies restored complete payload against publish, repeats repair, runs installed smoke and rejects repair after uninstall; private calendar/settings/unmanaged file evidence retained. No production installer or review identity interchange. Exact CI pending; no commercial maintenance entry or release approval claimed.
