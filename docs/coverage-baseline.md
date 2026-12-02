# Coverage Baseline

> **Historical record — not current state.** Measured 2026-05-30 at commit
> `0006205` as the input artefact for the Phase 1 test-hardening plan. The
> figures below are the *starting* point of that work and have long since been
> superseded: CI now enforces line floors via `scripts/assert-coverage-floor.ps1`
> (the current values are the `-MinimumLineRate` arguments in `.github/workflows/ci.yml`;
> the 65% and 70% floors named below were the earlier ones). Kept as the record of where Phase 1
> started; do not read it as today's coverage. Commit hashes cited here predate
> the repository's October 2026 history reset and do not resolve in it.

## Overall
- Line coverage: 32%
- Branch coverage: 19%

Raw counts: 1,627 covered lines / 5,072 coverable lines; 294 covered branches / 1,546 total branches.
Method coverage: 30.2% (278 / 919 methods).

## Core namespaces (Phase 1 priority — lowest first)

Aggregated from the per-class JsonSummary report. Line % = covered lines ÷ coverable lines; Branch % = covered branches ÷ total branches (null branch counts are treated as 0/0 and excluded from the denominator).

| Namespace | Coverable lines | Covered lines | Line % | Covered branches | Total branches | Branch % |
|-----------|----------------:|--------------:|-------:|-----------------:|---------------:|---------:|
| `FixPortal.FixAtdl.Model.Reference.*` | 263 | 0 | 0% | 0 | 6 | 0% |
| `FixPortal.FixAtdl.Model.Controls.*` | 713 | 43 | 6% | 12 | 240 | 5% |
| `FixPortal.FixAtdl.Model.Types.*` | 1,049 | 138 | 13% | 55 | 530 | 10% |
| `FixPortal.FixAtdl.Validation.*` | 188 | 37 | 20% | 9 | 122 | 7% |
| `FixPortal.FixAtdl.Fix.*` | 198 | 51 | 26% | 2 | 56 | 4% |
| `FixPortal.FixAtdl.Model.Collections.*` | 496 | 131 | 26% | 33 | 169 | 20% |
| `FixPortal.FixAtdl.Model.Elements.*` | 539 | 209 | 39% | 41 | 165 | 25% |
| `FixPortal.FixAtdl.Xml.Serialization.*` | 558 | 392 | 70% | 117 | 184 | 64% |

_The table covers the core namespaces only (~4,004 of ~5,072 coverable lines); the remainder is non-core code (marker/DTO/utility types) that is counted in the overall figure but not gated._

**Notable outliers within buckets:**
- `Model.Reference`: `Regions` is a 263-line static lookup table (0% — never exercised). **Superseded 2026-09-13:** exercised directly by `RegionCountriesTests` (a 242-row schema-conformance theory) and earlier by `KeyedCollectionTests` / `ParameterTypeFeatureTests`. This bullet kept tripping reviewers who read it as current state — see the banner above.
- `Model.Controls`: `EnumState` (209 coverable, 0%) and `BinaryControlBase` (119 coverable, 0%) dominate.
- `Model.Types`: almost all concrete types are 0%; `UTCDateTimeTypeBase` (89%) and `Percentage_t` (45%) are the outliers on the high side.
- `Xml.Serialization`: the best-covered core namespace thanks to the XML round-trip tests — `ElementFactory` (71%) and `StrategiesReader` (72%) carry it.

## Mutation testing
`stryker-config.json` now sets `mutate: ["**/*.cs"]` — the whole library, not just the original `ParameterCollection.cs` pilot scope.

## Finalized coverage bar

> Roadmap deliverable **D2** of the 1.0 roadmap (an internal planning document, not published).

The provisional ≥80% line / ≥70% branch target is **not achievable** against the current baseline (32% line / 19% branch overall; worst core namespaces are at 0–6% line). Setting that bar as a Phase 1 exit gate would require the entire codebase to be written green from scratch.

The realistic Phase 1 targets, calibrated against what a focused test-hardening pass can move:

> **Target for Phase 1 exit: ≥ 60% line / ≥ 45% branch on the core namespaces** (excluding trivial marker/DTO types such as `Country_t`, `Market_t`, `Region_t`, `SecurityType_t`, `StrategyEdit_t`, and the pure exception subclasses).

Rationale: the two best-covered namespaces (`Xml.Serialization` at 70%/64% and `Model.Collections.ParameterCollection` at 100%/94%) demonstrate that focused test coverage can reach 60–70%+ line coverage on complex production code. Extending that effort to `Model.Controls`, `Model.Types`, `Validation`, and `Fix` — which together represent the majority of the uncovered lines — makes 60%/45% a stretch-but-achievable bar that meaningfully improves confidence without requiring exhaustive coverage of every DTO property accessor.

The ≥80%/≥70% bar should be re-evaluated in a future coverage pass after Phase 1 numbers are in.

---

## Phase 1 achieved (2026-05-30)

Measured at end of phase-1-test-hardening branch. 557 tests passing.

### Overall

| Metric | Value |
|--------|-------|
| Line coverage | **69.3%** (3,519 / 5,072 lines) |
| Branch coverage | **59.1%** (915 / 1,546 branches) |
| Method coverage | 69.6% (640 / 919 methods) |

Baseline was 32% line / 19% branch (commit `0006205`). Phase 1 added **+37.3 pp** line and **+40.1 pp** branch coverage.

### Per-namespace line coverage (Phase 1 exit)

| Namespace | Phase 1 line % | Baseline line % | Target | Met? |
|-----------|---------------:|----------------:|--------|------|
| `Model.Types` | **71.2%** | 13% | ≥65% | Yes |
| `Validation` | **81.3%** | 20% | ≥65% | Yes |
| `Fix` | **87.8%** | 26% | ≥65% | Yes |
| `Model.Collections` | **63.3%** | 26% | ≥60% | Yes |
| `Model.Elements` | **64.5%** | 39% | ≥55% | Yes |
| `Model.Controls` | **55.5%** | 6% | ≥50% | Yes |
| `Xml.Serialization` | **≥70%** | 70% | hold | Yes |

### Mutation testing

Stryker 4.14.2 run on 2026-05-30 against the full committed scope (4 namespaces):

```
mutate:
  **/Model/Types/**/*.cs
  **/Validation/**/*.cs
  **/Fix/**/*.cs
  **/Model/Collections/**/*.cs
```

| Metric | Value |
|--------|-------|
| Mutation score | **72.64%** |
| Killed | 522 |
| Survived | 0 |
| Timeout | 285 |
| NoCoverage | 304 |
| CompileError | 303 |
| Total mutants in scope | 3,240 |
| Tested (covered) mutants | 807 |
| Run time | ~20 minutes |

`coverage-analysis: perTest` was used — Stryker only ran covering tests per mutant. 0 mutants survived; all covered mutants were killed or timed out (timeouts count against the score denominator). Score exceeds the ≥70 target.

### CI coverage floor

A floor of **65% line coverage** was originally enforced via `.github/workflows/build-and-test.yml`, set 4 percentage points below the achieved 69.3%. That workflow and floor were lost when `coverlet.collector` was dropped in commit `0a7f903` — coverlet emits invalid IL on .NET 10 under instrumentation (`InvalidProgramException`) — and for a period **no floor was enforced at all**, while this document still claimed one was. An adversarial review caught the contradiction (finding A3, 2026-08-23).

**A floor is enforced again as of 2026-08-24**, in `ci.yml`'s `Build and test` job:

- Coverage is collected by **`dotnet-coverage`** (a local tool in `.config/dotnet-tools.json`) wrapping the unchanged `dotnet test` command. Not coverlet — that is the tool whose .NET 10 breakage started this.
- `scripts/assert-coverage-floor.ps1` gates **`FixPortal.FixAtdl` at 70% line coverage**.

The floor is on the **library package specifically, not the report's top-level `line-rate`**. The top-level figure averages in the test assembly, which covers itself almost completely: measured when this was reinstated, the whole report read **84.3%** while the library alone was **73.3%**. Gating the flattered number would have let real library coverage rot roughly eleven points before anything failed.

The script fails — rather than passes — when the report is missing, unparsable, empty of packages, or contains no package by that name. A renamed assembly would otherwise end coverage enforcement silently, which is the same class of defect as the one this section records.

Figures when the floor was reinstated (2026-08-24), 729 tests all passing: library **73.3% line, 64.7% branch**. The live numbers stay in `ci.yml`.

Measured on CI run [37605237315](https://github.com/FixPortal/fixportal-fixatdl/actions/runs/37605237315) at `36bfd6c` (2026-10-07, 1,501 tests): `FixPortal.FixAtdl` **87.056% line, 76.475% branch**, `FixPortal.FixAtdl.Contracts` **78.926% line, 66.242% branch**. The Contracts floor of 70% sat 8.9 points under that measurement.

Measured again locally on `reviewer-findings-batch41` with `dotnet-coverage` 18.11.2 (1,580 tests): `FixPortal.FixAtdl` **87.198% line, 76.965% branch**, `FixPortal.FixAtdl.Contracts` **85.450% line, 72.865% branch**. `ci.yml` now gates Contracts at **82%** line, about 3 points under that figure. The core floor stays at **70%**. The same finding recorded the core rate and did not ask to retune it.
