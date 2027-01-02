# PLAN — Port CoroutineInteractions demos into Coro.NET

- **Status:** ACTIVE — phase 1 (wizard demo) complete 2027-01-01
  (`d492267`–`832a543`, 6 commits, gate 0W/0E, 32/32 tests). Phase 2
  (runnable console demo) and phase 3 (Decompressor↔Parser) not started.
- **Created:** 2027-01-01 (pre-compaction snapshot so work survives context loss).
- **Source repo:** `C:\Users\nabon\source\repos\CoroutineInteractions` (sibling, NOT part of this repo).
- **Target:** inside the Coro.NET repo (user-locked: "Inside the Coro.NET repo").

## Goal

Ship runnable, testable demo projects that exercise the Coro.NET kernel
(eager ping-pong coroutine + interpreter driving it) by porting the Elm-style
effect demos from `CoroutineInteractions`:

1. **Wizard / Reservations CLI** — fully reverse-engineered below. PRIMARY.
2. **Decompressor ↔ Parser interactor** — NOT yet read. Phase 3, needs source study first.

Everything a fresh session needs is in this file. Do NOT re-read library source
or `context/API.md` for the facts below — they are source-checked. Only re-read
the *sibling repo* for the items under "Pre-port verifications".

---

## Verified Coro.NET API (source-checked 2027-01-01 — do not re-derive)

File `Coro.NET/Coroutine.cs` — `public static class Coroutine`, 4 eager `CreateAsync`
overloads, all returning `Task<(IResumable<TYield,TResume> Coroutine, Result<TYield> Yielded)>`,
all constrained `where TYield : notnull where TResume : notnull`:

| overload | body type | final value? |
|---|---|---|
| 1 | `Func<IYielder<TYield,TResume>, TResume?, Task>` | no (void body) |
| 2 | `Action<IYielder<TYield,TResume>, TResume?>` | no (sync void) |
| 3 | `Func<IYielder<TYield,TResume>, TResume?, Task<TYield>>` | YES — return value is written as a final yield |
| 4 | `Func<IYielder<TYield,TResume>, TResume?, TYield>` | YES (sync) |

All delegate to private `StartCoreAsync`, start **eagerly** (body runs synchronously
to its first suspension during the call), and hand back the first yield as `Result<TYield>`.

**Ping-pong primitives:**
- `IYielder<TYield,TResume>.YieldAsync(TYield value) -> Task<TResume>` — yields one value
  and awaits the driver's next resume value. This is the sacred handshake (D1).
- `IResumable<TYield,TResume>` — `Status`, `CompletionTask`, and
  `ResumeAsync(TResume? value = default) -> Task<Result<TYield>>`. **NOT disposable.**

**Lifetime (file `Coro.NET/CoroutineScope.cs`):**
- `CoroutineScope.Create()` / `Create(CancellationToken)` (linked CTS — D6 explicit token, no ambient AsyncLocal).
- `scope.Launch<TYield,TResume>(Func<IYielder<TYield,TResume>, TResume?, Task<TYield>> body, TResume? resumeValue = default, CancellationToken = default) -> Task<(IResumable, Result<TYield>)>`.
  Body shape is **`Task<TYield>`** (final-value). Registers the child's `CompletionTask`; a faulted
  body cancels the scope so siblings stop. Never throws for a faulted body.
- `scope.CloseAsync()` / `await using scope` → `DisposeAsync()` cancels the linked CTS and joins
  children, so a body **parked in `YieldAsync` unwinds** (no hang).

**Cancellation ownership (critical):** the token passed to `CreateAsync`/`Launch` is owned by the
yielder. When it fires, the channels complete and the read surfaces as `Error` via
`CompletionTask` — it does **not** throw directly. Abandoning a coroutine without cancelling its
token leaves a parked body hanging; always drive to completion or cancel.

**Union `Result<T>` consumption (proven idiom, `CoroutineTests.cs` / `ResultTests.cs`):**
exhaustive switch — `switch (result) { case Ok<T>(var value): ...; case Error(var ex): ...; }`
— CS8509 enforces completeness (no `default:` arm). Implicit conversions: `Ok<T>` ⇄
`Result<T>`, tuple elements convert (`(v, ex)`). Construct with `new Ok<T>(v)` /
`new Error(ex)`; `new Error(ex)` is the only failure constructor. No combinator surface
(no `.Switch`/`.Match`/`.GetOrElse`) — match exhaustively.

---

## Original wizard logic (verbatim from sibling `WizardCoroutines.cs` — do not re-read)

```
ReadQuantityAsync(cmd):
    await cmd.WriteLineAsync("Please enter number of diners:")
    line = await cmd.ReadLineAsync()
    if (!int.TryParse(line, out count)) { await WriteLineAsync("Not an integer."); return ReadQuantityAsync(cmd); }
    return count

ReadDateAsync(cmd):
    await cmd.WriteLineAsync("Please enter your desired date:")
    line = await cmd.ReadLineAsync()
    if (!DateTimeOffset.TryParse(line, out date)) { await WriteLineAsync("Not a date."); return ReadDateAsync(cmd); }
    return date

TryReserveAsync(cmd, api):
    count = await ReadQuantityAsync(cmd)
    date  = await ReadDateAsync(cmd)
    availableSeats = (await api.GetSlotsAsync(date)).Sum(s => s.SeatsLeft)
    if (availableSeats < count):
        await cmd.WriteLineAsync($"Only {availableSeats} remaining seats.")
        return
    await cmd.WriteLineAsync("Please enter your name:")
    name = await cmd.ReadLineAsync()
    await cmd.WriteLineAsync("Please enter your email address:")
    email = await cmd.ReadLineAsync()
    reservation = new Reservation { Date = date, Name = name, Email = email, Quantity = count }
    await api.PostReservationAsync(reservation)
```

Exact prompt strings to preserve: `"Please enter number of diners:"`, `"Not an integer."`,
`"Please enter your desired date:"`, `"Not a date."`, `"Please enter your name:"`,
`"Please enter your email address:"`, `"Only {n} remaining seats."` (interpolated).

---

## Pinned test effect sequences (from sibling `WizardTests.cs`)

**Test 1 — `PostsValidReservationAsync`** (happy path, invalid date retried once):
```
WriteLine "Please enter number of diners:"
ReadLine   -> "4"
WriteLine "Please enter your desired date:"
ReadLine   -> "2017-11-25 18-30-00Z"     (bad format)
WriteLine "Not a date."
WriteLine "Please enter your desired date:"
ReadLine   -> "2017-11-25 18:30:00Z"     (good)
GetSlots   (2017-11-25 18:30:00Z) -> [ Slot(2017-11-25, 4) ]
WriteLine "Please enter your name:"
ReadLine   -> "Mark Seemann"
WriteLine "Please enter your email address:"
ReadLine   -> "mark@example.org"
PostReservation Reservation{ Date=2017-11-25 18:30:00Z, Name="Mark Seemann", Email="mark@example.org", Quantity=4 }
```

**Test 2 — `PreventsOverbookedReservationAsync`** (bad integer retried, then overbooked):
```
WriteLine "Please enter number of diners:"
ReadLine   -> "four"                      (bad int)
WriteLine "Not an integer."
WriteLine "Please enter number of diners:"
ReadLine   -> "4"
WriteLine "Please enter your desired date:"
ReadLine   -> "2017-11-25 18:30:00Z"
GetSlots   (2017-11-25 18:30:00Z) -> [ Slot(2017-11-25, 2), Slot(2017-11-25, 1) ]   (sum=3 < 4)
WriteLine "Only 3 remaining seats."
(coroutine completes; no name/email/post)
```

These two sequences are the acceptance contract. The ported tests must reproduce them
exactly (same strings, same order), adapted to Coro.NET's ping-pong drive.

---

## API surface to mirror (sibling `CoroutineInteractions.Api`)

- `GET /Reservations/Slots?slotDate=...` → `IEnumerable<Slot>`; `Slot { SlotDate, SeatsLeft(int) }`.
- `POST /Reservations` → `Reservation { Date, Name(string?), Email(string?), Quantity(int) }`; logs it.
- Original controller generates random slots (`Random.Shared.Next(0,5)` slots, `Next(0,55)` seats).

---

## ⚠ Pre-port verifications (MUST resolve before writing code)

1. **Date-type discrepancy.** The catted `CoroutineInteractions.Api/Slot.cs` and `Reservation.cs`
   (namespace `CoroutineInteractions.Api`) declare `SlotDate`/`Date` as **`DateOnly`**, but
   `WizardTests.cs` constructs them with **`DateTimeOffset.Parse(...)`** and its `using` is
   namespace `CoroutineInteractions.ReservationsApi`. Either the tests use *different* model types
   than the ones catted, or the `Assert*` helpers convert. **Re-read the actual model + `Assert*`
   helper definitions the tests bind to** (search the sibling repo for `class Slot`, `class Reservation`,
   `AssertGetSlots`, `AssertPostReservation`) and pin the real field types before porting. Do not guess.
2. **OneOf availability.** Sibling uses `[GenerateOneOf]` (OneOf package). Coro.NET has **zero
   runtime dependencies** (Funcky removed, `6ce4793`) — OneOf is NOT present. Prefer **sealed record**
   effect/reply unions (no new dependency) unless the user wants OneOf added.
3. **Decompressor/Parser sources** (Phase 3) are unread: `YieldDecompressor.cs`, `YieldParser.cs`,
   `CoroutineInteractor.cs`, `InteractorCoroutines.cs`, `Correspondance.cs`. Read before Phase 3.

---

## Target design (proposed — resolve the forks below before building)

Elm architecture mapping onto the Coro.NET kernel:
- **Coroutine = business logic** (the wizard). Yields a single effect union `WizardEffect`.
- **Interpreter = effects.** A driver loop reads each yielded effect, performs it
  (console / HTTP / fake-for-tests), and resumes the coroutine with a `WizardReply`.

Proposed types (sealed records — see fork #2):
```
abstract record WizardEffect
  sealed record WriteLine(string Text)        : WizardEffect
  sealed record ReadLine()                    : WizardEffect
  sealed record GetSlots(DateOnly/Offset Date): WizardEffect
  sealed record PostReservation(Reservation)  : WizardEffect

abstract record WizardReply
  sealed record Line(string Value)            : WizardReply   // feeds ReadLine
  sealed record Slots(IReadOnlyList<Slot>)    : WizardReply   // feeds GetSlots
  sealed record Ack                           : WizardReply   // feeds WriteLine/PostReservation
```
- `WizardCoroutines.TryReserveAsync(IYielder<WizardEffect, WizardReply> yielder)` — the ported body.
  Each step: `var reply = await yielder.YieldAsync(new ReadLine());` then pattern-match the reply.
- **Driver/runner:** loop `ResumeAsync` until `Status == Completed`, dispatching on effect case.
- **Interpreters:** `FakeWizardInterpreter` (scripted replies + recorded effects — used by the two
  pinned tests), `ConsoleWizardInterpreter` (real console), optionally `HttpWizardInterpreter`
  (hits the API endpoints above).

### Design forks to resolve (flag to user; do NOT self-adjudicate)
- **F1 — Collaborator collapse.** Original takes two collaborators (`ICommandLine`,
  `IReservationsApi`) writing to a shared channel. Coro.NET's single-yielder model collapses this to
  ONE `WizardEffect` union + effect-case dispatch. This is an interface change, not a line-by-line
  port. Recommended (faithful to the Elm interpreter pattern) but **needs user confirmation**.
- **F2 — Reply/Effect representation.** Sealed records (recommended, zero new deps) vs OneOf
  (matches sibling, needs package). Confirm.
- **F3 — Body/launch shape.** `TryReserveAsync` is a **void** body (`Task`). `scope.Launch` requires a
  **`Task<TYield>`** (final-value) body. Options:
    - (A) `Coroutine.CreateAsync` overload 1 (void `Func<...,Task>`) + manual `ResumeAsync` loop +
      manual CTS. Faithful to the original void body; simplest. **Recommended for faithfulness.**
    - (B) `scope.Launch` + wrap body to return a final sentinel `WizardEffect`. Uses the library's
      recommended lifetime API but forces a final-value shape.
    - (C) Change `TryReserveAsync` to return a final `WizardEffect` and use `Launch` directly.
      Most Coro.NET-idiomatic, deviates most from the original.
  Confirm which. (Ping-pong handshake is sacred under all three — D1.)

---

## Work breakdown (TDD, one logical change per commit, never leave tree dirty)

### Phase 1 — Wizard demo (tests first)
1. **RED:** `Coro.NET.Demo.Tests/WizardTests.cs` — port the two pinned sequences to a
   ping-pong fake interpreter (scripted replies, recorded effects). Reference the not-yet-existing
   types → compile failure = red.
2. **GREEN (granular sub-commits):**
   - a. Models: `Slot`, `Reservation` (pin real date types from verification #1).
   - b. Effect + reply unions (`WizardEffect`, `WizardReply`).
   - c. `WizardCoroutines.TryReserveAsync` ported body.
   - d. Driver loop + `FakeWizardInterpreter`.
   - e. Run gate → both tests green.
3. **REFACTOR:** zero warnings, full XML docs (CS1591), file headers, `this.` qualification, gate clean.

### Phase 2 — Runnable demo
4. `Coro.NET.Demo` console project: wire wizard to `ConsoleWizardInterpreter` (+ optional HTTP
   interpreter). Run manually; capture expected transcript. Commit.

### Phase 3 — Decompressor ↔ Parser interactor (follow-on)
5. Read sibling sources (verification #3), then repeat the TDD port. Separate plan pass.

**Gate after every green:** `dotnet build --verbosity minimal && dotnet test --verbosity minimal`
(expect 0W/0E; test count grows from 30).

---

## Standing constraints (apply to every commit)

- TDD red/green/refactor; granular commits; never leave the working tree dirty.
- No null-forgiveness (`!`). No pragmas. No type erasure.
- xUnit1051: pass `TestContext.Current.CancellationToken` at call sites — never suppress.
- Tests build with **zero warnings**; full XML docs on all public members.
- File header: `// <copyright file="X.cs" company="Soli Deo Gloria Apps">` … `// </copyright>`.
- CRLF, 4-space indent, `dotnet_separate_import_directive_groups = false`, explicit accessibility,
  `this.` qualification for fields/properties/methods, predefined type names.
- Target `net11.0`; zero runtime dependencies (Funcky removed `6ce4793`); OneOf NOT assumed.
- Lifetime via `CoroutineScope` or explicit CTS — no ambient AsyncLocal (D6); async-only (D7);
  `Result` returned (not thrown) for expected outcomes.
- When a committed plan exists, execute as written; evaluate deviations only after completion.
- Analyzer/analyzer or analyzer/convention conflicts → STOP, let the user adjudicate.

---

## After completion
- Update the relevant live context file (TESTS.md / API.md as touched).
- Delete this plan and reset INDEX.md `## Active plan` to "None." (convention 10: plans are transient).
- Session narrative → `context/archive/SESSION_NN.md` (C7) if warranted.