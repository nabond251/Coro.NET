# Workflow — build, test, commit, rules

**Status:** LIVE (2026-12-31). Durable engineering rules for this repo; the monolith's §Runner Quirks + root standing rules, consolidated.

## Standard workflow (user rule)

```bash
dotnet build --verbosity minimal && dotnet test --verbosity minimal
```

Gate = **0 warnings / 0 errors** and **29/29 tests green** (see `TESTS.md`). Both projects set `TreatWarningsAsErrors=true` and `EnforceCodeStyleInBuild=true`, so any warning or style violation fails the build. Run the gate after every logical change; commit only on green.

## Standing rules (user)

- **TDD red/green/refactor** — tests before code; RED tests committed first when fixing defects.
- **Granular commits** — one logical change each; never leave the tree dirty.
- **No null-forgiveness (`!`)** — guards or type design instead.
- **No pragmas** — never `#pragma warning disable`; fix the cause.
- **No type erasure.**
- **xUnit1051:** pass `TestContext.Current.CancellationToken` at call sites — never suppress.
- **Execute a committed plan as written**; deviations evaluated only after the plan completes.
- **Analyzer conflicts** (rules vs. each other or vs. project conventions): stop and let the user adjudicate — never self-resolve by picking a side or suppressing.
- **Update context files** after finishing work (root `CONTEXT.md` stays slim; narratives go to `context/`).

## Style conventions

- File-scoped namespaces (`namespace X;` — IDE0160 at warning).
- **Explicit `this.` qualifier** on instance member access — IDE0003 is silenced in `.editorconfig` (`severity = none`), the one approved suppression; fix IDE0xxx violations by editing code, not by adding more `none` rules.
- XML doc comments on every public member (SA16xx / CS1591; `GenerateDocumentationFile=true` in both projects, test project included).
- SA1638 (file header filename), SA1202 (member ordering), SA1116/SA1117 (one arg per line in multi-line calls).

## Build configuration

- Target: **net11.0** (preview); `OutputType=Exe` (scratch `Program.cs`), `ImplicitUsings`, `Nullable` enable.
- Packages: SonarAnalyzer.CSharp 10.38.0.16364, StyleCop.Analyzers 1.3.180 (dev-only), xunit.v3.mtp-v2 (test-only); kernel runtime dependencies: **zero** (Funcky removed 2027-01-01, `6ce4793`); `stylecop.json` wired in.

## Runner quirks

- **No `--filter` flag** — the xUnit v3 runner doesn't support it.
- **Rebuild before `--no-build`** — the test runner sometimes uses stale assemblies.
- **Union `Result<T>`:** construct via `new Ok<T>(v)` / `new Error(ex)`; inspect with exhaustive `switch` — compiler-enforced coverage (CS8509). No `.Success` property, no combinators.
- **`execute_code` cells cap at 300s** — use `terminal` with timeout ≥120s for long test runs.
- **CS4014 trap:** `Assert.Single(taskCollection)` *returns* the element (a `Task`) — discarding it as an expression statement triggers CS4014. Capture it: `var only = Assert.Single(scope.Children); Assert.Same(child, only);`
- **Meaningful assertions (S2699):** every test must assert something observable; tests without assertions fail the build.

## Delegation lesson (session 9)

Do not re-dispatch large refactors to Qwen3.5-9B-Q5_K_S unchanged — context exhaustion is deterministic at ~200–224 API calls on this task (`5ad2e86` partial + dirty tree, reverted). Main-session takeover completed the work.
