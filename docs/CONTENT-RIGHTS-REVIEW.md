# Content rights review — Χρονικολόγιο

## Scope and distribution decision

The MIT licence covers application code, not third-party data or images.
Content metadata inventory is not a legal clearance. Do not publish a new public
installer as rights-cleared until outstanding material has documented permission,
a sound public-domain basis, or has been excluded from that distributable build.
Keep original source data and evidence intact; do not silently delete it.

Last measured inventory on commit b1fcc1f9a3422d0cb4944fb3e59d5efe4b6bb6e4:
3,267 images, all matched to TSV/JSON declarations; 736 unknown-creator
declarations require review. The Synaxarion-derived list has 3,450 rows, with
redistribution permission not established. These are review counts, not counts
of infringements. An unknown author is not by itself evidence of infringement.

## Reproducible review queue

Run from the repository root:

    python tools/test_audit_content_rights.py
    python tools/audit_content_rights.py --output audit-metrics/content-rights.json

The CI report includes an image review queue grouped by exact source URL and
every associated local path. Missing/incomplete metadata and attribution-required
licences with an unknown creator have high priority. All entries remain pending
until evidence is independently reviewed.

For each source record:
- inspect the original file page, not just a thumbnail or search snippet;
- record the source URL, date of review, original work author and publication
  date if known, uploader (not necessarily author), stated licence and rights basis;
- consider the original work and any separate reproduction/photograph rights,
  the applicable jurisdiction and relevant terms of reuse;
- verify the stored image actually corresponds to the original and retain credit
  and licence obligations (including format conversion/cropping where appropriate);
- decide retain, replace with documented alternative, or exclude from public
  distribution. Pending or ambiguous evidence is not approval.

Review the selection/database rights and textual material separately from dates
and names. The Synaxarion site's own permission for reproducing church publications
does not establish redistribution permission for this app. Obtain explicit
permission or rebuild a documented independently curated list from appropriate
sources before treating that dataset as cleared.

## Development boundaries

Development and CI can continue without claiming legal clearance. Do not
change the current app theme or migrate WinForms to WPF until requested.
The rights queue is read-only and does not change library records or installer
contents. This is a technical review workflow, not legal advice.

## Offline decision ledger for the complete Commons queue

The certified run 46590678946 produced 591 distinct source-page/local-hash tasks,
736 references and 145 duplicate-reference savings. The new exporter generates
a spreadsheet-safe CSV and an empty decision ledger; the validator reports progress,
never permission to distribute. From the repository root:

    python tools/build_derivative_review_queue.py --out source-staging/derivative-review/queue.json
    python tools/derivative_review_ledger.py source-staging/derivative-review/queue.json export --out source-staging/derivative-review

Edit only the decisions array of a private working copy of decisions.json. Each
decision requires taskId (from the CSV), status, reviewer, reviewedOn (YYYY-MM-DD),
evidenceUrls (HTTPS links; at least one unless deferred), and notes. Allowed
statuses: defer, identity-supported, identity-rejected, replace-proposed,
exclude-proposed. Record only non-sensitive reviewer identifiers and evidence
references; do not commit private working notes. Then validate with:

    python tools/derivative_review_ledger.py source-staging/derivative-review/queue.json validate source-staging/derivative-review/decisions.json --out source-staging/derivative-review/progress.json

Do not overwrite an existing ledger or reuse decisions after a queue byte change.
An identity-supported record is not a legal clearance. Licence, authorship,
attribution, separate reproduction rights, and the final distribution decision
require independent documented review. No corpus files are changed by these tools.

## Private offline visual review workbench

After building the exact queue, run from the repository root:

    python tools/derivative_review_workbench.py source-staging/derivative-review/queue.json --out source-staging/derivative-review/workbench.html

Open the generated HTML from that location in the local repository. It lists every
task, with priority and pending/recorded filters, search, exact local image
previews and explicitly opened source links. It copies no images and performs
no automatic network request. A standalone CI artifact contains metadata and
relative preview paths, not the image files; regenerate within the repository
for previews. Record evidence and export the JSON, then use the existing
validator. Resume using --ledger with a validated private decision file and a
new --out filename in the same folder. The browser does not persist decisions
automatically; export and verify the download before closing. Do not commit
private review files or publish them as cleared content. No decisions were
automatically made.

## Offline original raster comparison

Supply original files in a private directory, named by exact source page ID
(e.g. 30984771.jpg). Do not use a thumbnail in place of the pinned original.
The comparator verifies source SHA-1 (hex or MediaWiki base36) and exact byte
length, then verifies each local reference's SHA-256 and compares oriented
decoded RGBA dimensions and sample hashes. Color metadata differences remain
a separate review item. Unsupported formats, animated files, pixel/byte limits,
missing originals and pin mismatches are explicitly reported. A different
sample hash does not disprove derivation; equal samples do not grant rights.

    python -m pip install Pillow==12.2.0
    python tools/compare_derivative_originals.py source-staging/derivative-review/queue.json --originals private-originals --out source-staging/derivative-review/comparison.json

No downloads or data modifications are performed. The exact queue remains
unchanged; the CI baseline with an empty originals directory must report
all 591 tasks as original-not-supplied. Keep originals and decisions private.

## Bounded original-byte pilot

The first network pilot is pinned to eight small JPEG originals from the retained
Commons evidence, total 302415 bytes. It checks the exact queue and current official API
page ID, title, size, SHA-1, MIME and source declaration, accepts only direct
HTTPS upload.wikimedia.org originals, runs serially with a meaningful User-Agent,
maxlag=5 and a two-second gap, stops on provider error without retries.
Only the comparison report and hashes are retained; original bytes remain in
a temporary directory and are deleted. This is not a rights approval.
No repeat network request on unrelated pull-request commits.
References: https://www.mediawiki.org/wiki/API:Etiquette and
https://commons.wikimedia.org/wiki/Commons:Reusing_content_outside_Wikimedia .

Pilot run 46884052873: six unit tests passed, live API projection stopped on the local direct-URL validator, zero original downloads. The precise URL was not logged; do not infer a provider denial. Support protocol-relative official upload URLs (HTTPS only), require canonical hashed direct paths, reject encoded path separators and add reason-specific diagnostics. One new code-triggered pilot, no automatic retries. Official documentation: https://www.mediawiki.org/wiki/API:Filerepoinfo and https://www.mediawiki.org/wiki/API:Imageinfo .

Pilot run 46890632854: 8/8 tests passed; the official response reached the direct URL check but had a nonempty query or fragment. Zero originals supplied. Preserve bounded provider query verbatim on the validated HTTPS direct original origin, remove fragment, redact query values in the report, and still require exact original SHA-1 and byte count. No redirect, retry, host substitution or access-control bypass. The precise URL was not logged.

Pilot 46909243486 passed: 8 exact originals, 8 different decoded pixel comparisons, 583 not supplied. Artifact 15617174815, SHA-256 84cb6904e1b2ed458ee3ba76825a482b69c4949423c3f0bb4a8402652f36134c. The first plan is retained separately. The next batch is 24 previously untested JPEG originals (2291198 bytes, 24 tasks, 33 local references), from the same retained non-restricted public-domain declarations. Total byte ceiling remains 4 MiB, serial two-second spacing and stop-on-error unchanged. First report retention verifies exact artifact/queue and task identity before the second batch. No rights or identity decision is made.

## Cumulative technical pilot evidence

Exact successful run 46910414107 compared 24 additional source pages, all with differing decoded pixels. The first eight were retained from the earlier pinned artifact. The new offline combined report validates the exact second artifact (15622295550) and both plans, with expected 32 distinct compared tasks and 559 not yet compared. These are comparison results, not identity or licence decisions. No original image downloads are repeated; permanent evidence retention is still required before artifact expiry. New gate results must be checked before certification.

The report-only ZIP is pinned to source-evidence/commons-pilot-46910414107/pilot-reports.zip. Once committed by the restricted retention job, the comparison gate reads this exact archive offline. No source images are included; do not treat successful archive retention as rights clearance. The retention job must complete and its resulting branch SHA must be verified before claiming permanent storage.

The third pilot plan excludes all 32 prior compared pages; the deterministic selector independently checks the exact queue, selects at most 24 eligible JPEG source pins within the existing byte budget, and requires the committed plan to agree before retrieval. Third-batch comparison is pending; no identity or distribution decisions are made.

Third pilot: 60 cumulative tasks across 56 pages, all differing decoded samples; no identity decision. Fourth bounded plan derives from validated third report and excludes all 56 pages. Third report retention and fourth acquisition require new exact CI verification.

Fourth successful pilot adds 26 tasks, cumulative 86 tasks across 80 source pages and 110 local references. The next acquisition is limited to two serial disjoint batches with a shared 4 MiB original-byte budget. No release approval. Fourth retention and new acquisition require exact CI confirmation.

Fifth and sixth successful pilots add 50 tasks, cumulative 136 across 128 source pages and 179 references. Seventh/eighth selection is 31 pages under the existing 4 MiB shared cap. Technical comparison is not identity or distribution clearance. New retention and acquisition require CI verification.

Seventh/eighth pilots certified: 170 cumulative tasks across 159 pages. The new cycle registry replays exact retained archives offline and uses a bounded deterministic plan for the next acquisition; future successful cycles append a pinned artifact entry, not a new verifier. No image identity or redistribution approval. New CI and latest archive retention pending.

## FINAL sprint release scope
The current preview installer is not a rights-cleared release. Run `python tools/release_content_scope.py --out source-staging/release-scope` to inventory exact data and cultural-data bytes and produce an empty, digest-bound disposition ledger. Retain proposals are not approvals; Synaxarion remains blocked. No source or package modification. Next stage must independently validate an approved allowlist and actual packed payload.

## FINAL sprint 2 — packed preview verification
`python tools/release_payload.py audit --packed dist-wpf/app/data --out source-staging/payload-audit.json` independently verifies the full existing preview data against the current source inventory. `python tools/release_payload.py stage INVENTORY DECISIONS --out source-staging/review-candidate` stages only explicit retain proposals, without packing or publication. Empty proposals fail closed, original files remain intact. Neither command approves rights or creates a release. Embedded resources and final executable remain separate scope.

## FINAL parallel P0 — embedded resource inventory

`dotnet run --project tools/EmbeddedResourceAudit -c Release -- --self-test` tests raw managed resource enumeration and a real PE fixture. After publishing, `dotnet run --no-build --project tools/EmbeddedResourceAudit -c Release -- dist-wpf/app wpf-installer-audit/embedded-resources.json` inventories every file SHA-256, native PE resource leaves, managed manifest resources and encoded .resources entries without loading target assemblies or deserializing their values. Output must be outside scanned root and new. This is inventory only; source origin/rights mapping, BAML decoding, custom bundles, installer/installed comparison and explicit approval remain open. No source bytes or preview installer changed. Actual CI result pending.


## Independent embedded-resource gate and exact origin candidates

The WPF workflow now runs a separate Windows job that publishes the preview without depending on the UI smoke gate. `python tools/resource_origin_candidates.py --inventory wpf-resource-audit/embedded-resources.json --out wpf-resource-audit/origin-candidates.json` matches full files and raw resource pins to exact tracked source bytes (SHA-256 and length), reports zero/one/multiple source candidates, binds inventory digest and checkout SHA. Every rights status remains not-reviewed. Compiler transformations, dependencies and raw .resources encodings often cannot match; follow with separate source/build/dependency provenance. `python tools/test_resource_origin_candidates.py` tests the candidate-only contract. Report artifact: heritage-embedded-resource-audit. No actual metrics until CI passes.


## NuGet redistribution evidence

Run `python tools/nuget_rights_evidence.py --deps dist-wpf/app/Chronikologio.Wpf.Preview.deps.json --assets src/Chronikologio.Wpf/obj/project.assets.json --publish dist-wpf/app --out wpf-resource-audit/nuget-rights.json` after the existing publish. Reads the selected runtime target and local restored package archives; no extra network, no extraction or execution. Records exact archive/nuspec hashes, declared license expression or file, notice candidates and text, matching runtime asset bytes, missing archives and unresolved declarations. Restore hash declarations are not signature verification. The JSON is evidence for review, not a third-party notice package or approval. Keep separate review for vendored code, framework, installer tooling, content. See https://learn.microsoft.com/nuget/reference/nuspec and https://learn.microsoft.com/nuget/create-packages/package-authoring-best-practices. Five synthetic tests and actual Windows report pending.
