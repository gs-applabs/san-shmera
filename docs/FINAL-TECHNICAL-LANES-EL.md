# Συντονισμός FINAL — διακριτές εργασίες (04/12/2026)

Owner direction: no overlapping work. This is the technical lane plan, not an authorization to publish or a change to the existing rights roadmap.

| Lane | Ownership |
|---|---|
| Rights / source evidence / Commons registry / Synaxarion / NuGet notices / embedded resource and installed byte scope | Parallel rights conversation, its five-pass plan in FINAL-SPRINT-PLAN-EL.md |
| Functional WPF, UIA, OPSIS ABI and feed lifecycle, update behavior, reminders, ICS regression, runtime reliability | This technical conversation |
| Installer | Rights conversation checks actual distributed content; technical lane checks runtime behavior only, coordinates before editing installer or shared workflow |
| MASTER ROADMAP | Append evidence only on current head, never overwrite parallel sections |

Technical sprint 5: fix cooperative feed ownership for one-shot callers; no ABI/schema change. Sprint 6: verify update/launch and lifecycle; prefer existing tests and avoid touching packaging files under active parallel work. Sprint 7: exact consolidated CI and manual host/UI evidence; Sprint 8: technical RC acceptance separately from distribution decision. Physical and actual native host tests must be reported as NOT RUN until evidence. No public release until the owner and rights lane authorize actual distribution scope.

Before each write compare current branch against the read base; if paths overlap, fetch fresh and reconcile; never force push. Do not independently trigger Commons acquisitions or modify cycle registry from this lane. No claims of asynchronous coordination: this file communicates the allocation to other contributors.

## Technical sprint 6 checkpoint
Update metadata and size validation hardened; six synthetic tests added. No rights/packaging or registry changes. Next sprint: verify exact CI and investigate actual native host and manual acceptance, preserving the parallel rights lane.

## Technical sprint 7 checkpoint
Verified prior exact Core 452, plugin 95, ICS 106 tests; pinned source host 29364bc produced calendar replacement, feed and ABI diagnostic. Harden historical installed-host diagnostic gates, extend plugin restart test, add opt-in read-only manual evidence collector. No rights/packaging or source acquisition changes. Physical monitor and installed production host acceptance remain unreported; final exact CI and release scope separate.

## Technical sprint 8 checkpoint
Eight planned sessions consumed. Exact dbb6db15 baseline 25/25 PASS; d5338095 core/plugin/ICS/host and package gates PASS, 22/25 overall at checkpoint, two running, one failure in parallel limited installer staging. Technical RC evidence retained in FINAL-TECHNICAL-ACCEPTANCE-EL.md; no public authorization. Manual recorder v2 binds managed runtime as well as EXE; physical tests remain NOT RUN. Only outstanding blockers justify up to two reserve sessions, not new feature scope.

## Technical closure 10/10
644e8b24 exact 25/25 CI PASS. Parallel bbc584a4 24/25; sole failure is an obsolete test assumption after optional source expansion. Correct test only, preserve rights lane. All ten technical sessions consumed; physical and rights gates remain independent. New exact CI pending.
