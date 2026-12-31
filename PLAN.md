# Plan — finish the Coroutine factory split (post a676e86)

State: HEAD `a676e86` "Separate static and generic members" (user), tree clean.
User did the split: `Coroutine.cs` = non-generic static holder (4 public `CreateAsync` + 3 private `StartAsync*`);
`Coroutine{TYield,TResume}.cs` = generic class (100 lines). Build broken: 23 error lines.

## Error inventory (verified from last build)

| ID | Where | Fix |
|----|-------|-----|
| CS0117 ×6 | CoroutineScope.cs:77,124,141,243,268; Program.cs:7 | call sites still `Coroutine<TY,TR>.CreateAsync` → `Coroutine.CreateAsync<TY,TR>` |
| CS8130/CS8183 | Program.cs:7 | same fix (explicit type args on holder call) |
| CS0117 (tests) | CoroutineTests.cs:16,32,82,98,117,133,151,181,200,214,233,247,263 | same mechanical rewrite (~13 sites) |
| S8949 | Coroutine.cs:152 `WriteAsync(final)` | pass `cancellationToken` — cancelled coroutine must surface Error, not false Success (OCE flows via CompletionTask → Result.Error) |
| S8949 | Coroutine{TY,TR}.cs:54 YieldAsync `ReadAsync()` | pass `this.cancellationToken` — consistent with lines 52-53; cancellation wins |
| S8949 | Coroutine{TY,TR}.cs:66,67 ResumeAsync `WriteAsync`/`ReadAsync` | explicit `CancellationToken.None` + comment — driver-side protocol, keeps Result contract (no new throw path; matches current implicit behavior) |
| S8949 | Coroutine{TY,TR}.cs:91,96 DisposeAsync `WaitToReadAsync` | explicit `CancellationToken.None` + comment — best-effort drain after Complete(); token would throw into the empty catch |
| S2486 ×2 + S108 ×2 | Coroutine{TY,TR}.cs:91-98 empty `catch { }` | explanatory comment inside each catch (satisfies both per Sonar guidance); restructure only if build still complains |
| SA1638 | Coroutine{TY,TR}.cs:1 | header says `file="Coroutine.cs"` → `file="Coroutine{TYield,TResume}.cs"` (keep user's filename) |
| SA1202 | Coroutine.cs:193 | move 4 public `CreateAsync` above 3 private `StartAsync*` (public before private) |
| SA1214 | CoroutineScope.cs:17 | readonly `children` field above non-readonly `cts`/`disposed` |
| S6966 | CoroutineScope.cs:182 (also :160, :102) | `cts.Cancel()` → `await cts.CancelAsync()`; `CancelAll()` → `public async Task CancelAllAsync()`; update 4 test call sites (CoroutineScopeTests.cs:41,138,253,270). :102 is inside `ContinueWith(Action<Task>)` — leave unless flagged (can't await there) |
| SA1116/SA1117 | CoroutineScope.cs:74,94 | reformat `Task.Run(...)`: lambda arg on own line, `CancellationToken.None` on own line |
| S2930 | CoroutineScope.cs:69 | `childCts` never disposed (real leak). Dispose in the childTask continuation: drop `OnlyOnFaulted`, single continuation runs always → `if faulted: cts.Cancel(); childCts.Dispose();` |
| SA1402 (+SA1202/SA1204 @229) | CoroutineScope.cs:226-280 | split `CoroutineScopeExtensions` into `CoroutineScopeExtensions.cs`; re-triage SA1202/SA1204 after rebuild |
| EnableGenerateDocumentationFile + SA0001 | csproj | add `<GenerateDocumentationFile>true</GenerateDocumentationFile>`; then CS1591/SA16xx activate — document public members missing docs (generic ctor, generic `DisposeAsync`, audit rest); check stylecop.json for private-member doc settings |

## Commits (granular, one logical change each)

1. `fix: update CreateAsync call sites for Coroutine factory holder` — CS0117/CS8130/CS8183 (scope + Program + tests). Build compiles again.
2. `fix: pass explicit cancellation tokens per S8949` — 6 sites, semantics above.
3. `fix: document swallowed exceptions in DisposeAsync` — S2486/S108 comments.
4. `fix: header filename + member ordering in Coroutine files` — SA1638, SA1202.
5. `fix: CoroutineScope warnings` — SA1214, S6966 (CancelAllAsync), S2930 (childCts dispose), SA1116/SA1117, extensions split (SA1402).
6. `build: enable documentation file generation` — csproj + missing XML docs.
7. `docs: CONTEXT.md session N` — after green.

## Verification

- `dotnet build --verbosity minimal` → 0 errors, 0 warnings (TreatWarningsAsErrors on).
- `dotnet test --verbosity minimal` → all pass (expect 37; confirm count).

## Flagged decisions (done unless you veto)

- CancelAll → CancelAllAsync (forced by S6966; 4 test call sites updated).
- childCts disposed in always-run continuation (only sensible lifetime).
- Filename `Coroutine{TYield,TResume}.cs` kept as-is; header fixed to match. (Braces are shell-hostile — rename to e.g. `Coroutine.Generic.cs` if you prefer.)
