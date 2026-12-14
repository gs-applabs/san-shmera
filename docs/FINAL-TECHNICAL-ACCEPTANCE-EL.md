# FINAL — τεχνική αποδοχή ΧΡΟΝΙΚΟΛΟΓΙΟΥ (04/12/2026)

**Status: certified internal technical baseline, latest combined candidate not yet accepted. No public release authorized.**

| Gate | Exact evidence | Status |
|---|---|---|
| Fully green prior baseline | dbb6db1568bd8fa311a52ef7d3f6a4d20daf2728, 25/25 checks | PASS |
| Core and plugin restart | d53380953c7b2c8841268e850a7914e0a0a89ea6 job 144916125673, 452 Core / 95 Plugin + targeted runs | PASS |
| ICS | d5338095 job 144916125761, 106 tests | PASS |
| Pinned native OPSIS source host | d5338095 job 144916125938, upstream 29364bc, calendar replacement, san-simera, ABI 1.0.0.0 | PASS |
| Exact plugin package ABI | d5338095 job 144916125504 | PASS |
| Full installed WPF, data payload, upgrade/uninstall, resource audit | dbb6db15 job 144911703336, artifact 15822237362; 18/18 matched, 3536 data files | PASS on prior baseline |
| Latest combined CI | d5338095: 22 success, 2 in progress, 1 failure at checkpoint | NOT COMPLETE |
| Limited internal installer | d5338095 job 144916125515, stage_limited_installer.py line 25 "Unreviewed non-data file type" | FAIL, parallel rights lane |
| Physical UI, accessibility and installed simultaneous host | 0/9 owner-reported checks | NOT RUN |
| Distribution rights, final scope, owner authorization | parallel rights lane, no approval | BLOCKED |

Exact retained evidence references:
- [Core](https://github.com/gs-applabs/san-shmera/actions/runs/47296158799), [ICS](https://github.com/gs-applabs/san-shmera/actions/runs/47296158776), [Host](https://github.com/gs-applabs/san-shmera/actions/runs/47296159092), [Prior WPF](https://github.com/gs-applabs/san-shmera/actions/runs/47294830238).
- Prior installer audit artifact 15822237362 SHA256 c2dec6b70ab8737dcf2109fe211383bd06424fc0028f2f31a246e91d2769ed55 (downloaded and verified). Startup 1069ms, private bytes samples approximately 99 MiB; runner-only observations.
- Latest native host artifact 15821404533 SHA256 af74ec436a348f958e1947bf266c9360fb723a71a3864bfd74ff2b5b1bac2890 (downloaded and verified). Actual summary: plugins=1 replaced=True widget=calendar ids=chronikologio versions=chronikologio@1.2.1 pluginDlls=chronikologio@1.0.0.0 feeds=san-simera.
- Prior internal preview installer artifact 15821214858 SHA256 1145530d2198de8251bf47360d6d71657a3cbcc4cebb2a75b0beaf0a3763abe5 (GitHub metadata only, not downloaded here; not rights-cleared). Do not publish.

Remaining acceptance actions: fix parallel limited staging failure without broad allowlist, complete exact latest CI, collect actual physical and installed-host evidence, obtain explicit distribution scope and authorization. No additional feature development by default. Existing full source/corpus remains intact. No claim of 100% final application or rights approval.

## FINAL CLOSURE 10/10 — latest evidence supersedes earlier checkpoint

- Exact certified internal baseline: `644e8b2421f79e44df20505383b4a02bc25cab85` — 25/25 successful CI checks; full and limited internal installer gates passed. [WPF](https://github.com/gs-applabs/san-shmera/actions/runs/47298618918), [Core](https://github.com/gs-applabs/san-shmera/actions/runs/47298618673), [ICS](https://github.com/gs-applabs/san-shmera/actions/runs/47298618657), [Host](https://github.com/gs-applabs/san-shmera/actions/runs/47298618652).
- Internal full preview installer: [artifact 15824038879](https://github.com/gs-applabs/san-shmera/actions/runs/47298618918/artifacts/15824038879); archive SHA-256 `7d766ba694bfcf78b26cbc0d8e6d3e3eedff3e896a38eba109863a29edafffe5` (metadata, not independently downloaded). Not a rights-cleared public release.
- Parallel source-only bbc584a4: 24/25 checks; [single failing regression](https://github.com/gs-applabs/san-shmera/actions/runs/47299753129/job/144928047909) assumes last source is required. Test corrected to cover each of 12 mandatory IDs and optional/order independence. New exact CI not yet certified. No source or production implementation changes in this closure.
- Ten planned/reserve technical sessions completed; technical baseline accepted internally only. Physical UI/installed simultaneous host NOT RUN (0/9), rights NO-GO for full public release per FINAL-RIGHTS-DECISION-EL.md, parallel content research remains separate. No more feature work assumed, no permission to release. New exact CI must be checked before accepting a later candidate.

## Alpha 3 → Final follow-up — 06/12/2026

- Exact 61468566: 39 successful runs (453 Core, 95 Plugin); Editorial-31/Research-25 verified, full release not cleared. Hybrid Windows and newer plugin version contract failures identified; exact checkout and numeric host version fixes submitted, new CI required. ABI unchanged. Full physical acceptance and rights remain blocked; preserve all earlier evidence.

## Hybrid-31 runtime acceptance — 06/12/2026

- Exact f76a7d29 run 47610585035 / 145959096609 PASS: full isolated copy audit and WPF loose/packed smoke; 31/31 image bytes and attached calendar positions for GR/CY in both modes. Artifact 15971192093, SHA256 d7c2eba7a0b42c5c9c728d779802aee90264b47039255a382aa3f895f1824922. Source unchanged. The product-version test in ABI run 47610585042 failed; corrected to assert product and host versions separately, package check now also verifies product metadata. New exact CI not yet accepted. Physical 0/9 and full rights NO-GO unchanged.

## Alpha 3 exact base accepted; stable-numbered draft candidate (06/12/2026)

- 658f404cf3399793d857ef7182414e7ff80d601f: 40/40 GitHub Actions successful, no pending or failed. Release candidate on separate branch with new exact installer and Hybrid-31 tests. Owner requested release; draft metadata only. Public scope not yet established, physical tests remain 0/9. No public final publication inferred.
