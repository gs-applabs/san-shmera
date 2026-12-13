# Cultural data — development preview

Exact validated snapshot retained at commit 60c39a7ac570fd4de20e198b8ccadb31be0ed877, from source review run 46382904567 / artifact 15358544552 (2026-11-30).

- Pleiades GIS: 42,439 places; 16,658,231 bytes; no temporal columns.
- Natural Earth: 1,429 modern coastline lines, not ancient borders.
- Met Open Access: 8 explicitly public-domain objects; metadata only, no image bytes.

See manifest.json for source URLs, byte lengths, SHA-256, terms and attribution. Offline WPF CI validates retained bytes and parser counts; new source reviews are separate. No public release approval; full contributor attribution review remains pending. Outside the installer data tree.

Git checkout policy: the three snapshot files use `-text` in the root `.gitattributes` to preserve exact source bytes on Windows and Unix. Do not normalize these files; the manifest hashes and lengths refer to the original bytes.

Fresh external review uses `source-staging/cultural-data`, never this retained snapshot. Only the smoke test can select the isolated review root. Wikidata and Commons review artifacts are separate evidence-only datasets and are not installed or automatically merged.

`images/` holds the 39 CC0 pictures of those objects (The Met, primaryImageSmall, retrieved 2026-12-13); `images/index.tsv` records each SHA-256 and source address.
