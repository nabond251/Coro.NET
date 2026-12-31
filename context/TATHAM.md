# Tatham — where Coro.NET sits in the philosophy of coroutines

Status: LIVE (2026-12-31). Source: Simon Tatham, *The Philosophy of
Coroutines* (chiark greenend quasi-blog, 2023). Local extract of the essay
text lives outside the repo at
`C:\Users\nabon\AppData\Local\hermes\cache\scratch\tatham.txt` (scratch —
pruned after idle; re-fetch from chiark if lost). Prior local analyses of the
same essay: `Coroutines/docs/TathamComparison.md` (about the sibling repo),
plus Tatham comparisons in the CoroCombo and Corolla repos.

## Tatham's taxonomy

Four coroutine shapes:

- **Generators** — produce values for a consumer.
- **Consumers** — pull input and do the work.
- **Adapters** — bridge two coroutines whose shapes don't match.
- **Protocols** — two-way conversation where each side's output decides the
  other's next input. Tatham on PuTTY's SSH key exchange: "The whole structure
  of SSH is almost designed to be three coroutines stacked on top of each
  other!"

Four paradigms (the essay's conclusion):

1. **TAOCP coroutines** — symmetric, utterly stackless; Knuth calls them "a
   'generalisation' of subroutines."
2. **A subroutine that can resume from where it last left off.**
3. **Cooperative threads that identify which thread to transfer to next.**
4. **A named object identifying a program activity.**

Recurring themes: **activation energy** (cheap to create and discard),
**easy to abandon** ("another nice thing about coroutines is that they're easy
to abandon" — vs. threads blocked on locks), **combine with input queues**
(type-ahead), **combine with ambient pre-filters** (a runner that sees every
yield), and the producer/consumer split: "it generally makes sense to have the
producer end of the system be an easily discardable coroutine, and the
consumer end be 'normal' code."

## Where Coro.NET sits

| Tatham shape | Coro.NET |
|---|---|
| Generator | Build on top — the `IAsyncEnumerable` bridge (`VISION.md` §6). The record-breaking-values example is exactly the generator use case (space + time wins, naturally infinite sequences). |
| Consumer | The driver is ordinary code by design, per Tatham's producer/consumer split. |
| Adapter | The kernel is the adapter primitive: `YieldAsync`/`ResumeAsync` mediate between any two shapes. |
| Protocol | Closest fit at the API level: a coroutine is a two-way conversation, not a one-way stream. |

Paradigms: **resumable subroutine** is the kernel's identity — the body
suspends at `YieldAsync`, the driver resumes via `ResumeAsync`. **Named
object** fits the ergonomics: `Coroutine<TYield, TResume>` has methods
(`YieldAsync`, `ResumeAsync`, `DisposeAsync`) and exposed state (`Status`,
`CompletionTask`). **Cooperative threads** only partially — `CoroutineScope`
gives structured turn-taking, but there is no scheduler. **TAOCP symmetric** —
deliberately not: the handshake is asymmetric, one side drives and one side
yields (D1: ping-pong is sacred).

Tatham's C-preprocessor caveat — abandoning a stackless coroutine requires a
hand-written function that frees its state structure — doesn't apply here:
the C# GC and `IAsyncDisposable` handle teardown (`DisposeAsync` = await
completion + complete the writer).

## Theme-by-theme verdict

- **Activation energy: met.** `CreateAsync` returns `(handle, first-yield)`;
  the body runs synchronously until the first suspension; disposal is
  `DisposeAsync`.
- **Easy to abandon: met, with Tatham's caveat.** Capacity-1 channel means the
  body advances only at yield boundaries; cancellation is cooperative. The
  caveat — don't make computations you must *not* abandon discardable — is why
  the scope tracks rather than drives (OPEN_ISSUES Issue 2).
- **Input queues: not met (gap).** The driver cannot queue resumes ahead of
  yields; the capacity-1 resumes channel blocks. Tatham's early-PuTTY problem
  applies directly: keystrokes thrown away while waiting for network packets,
  no type-ahead. Candidate for `VISION.md`.
- **Ambient pre-filters: deliberately absent.** D6 locks in explicit
  cancellation tokens; no ambient runner. (The sibling `Coroutines` repo uses a
  runner-as-pre-filter — see `PARITY.md`.)

## Gaps vs Tatham's full picture

- **No exception injection.** The driver cannot throw *into* a suspended step.
  Tatham: if you want "exceptions to be able to travel in both directions …
  then you really have a challenge on your hands."
- **No two-coroutine examples at the API surface.** `CoroutineScope` is the
  closest thing; Tatham's adapters/protocols suggest explicit pairing helpers
  as future work.
- **No consumer type.** The driver is anonymous ordinary code. Fine per
  Tatham, but worth noting.

## Honest summary

Coro.NET is an asymmetric, channel-mediated, resumable-subroutine kernel with
named-object ergonomics. Tatham's generator/consumer/protocol layers are
things you *build on top* of it — which is precisely the bridge work queued in
`VISION.md` §6.