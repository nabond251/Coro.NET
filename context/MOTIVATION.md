# Motivation — why this library exists

Status: LIVE (2026-12-31). Distilled from the verbatim chat in
`archive/MOTIVATION_CHAT_2026-12-31.md` and from Simon Tatham's essay (see
`TATHAM.md`). This is the *why*, not a spec.

## The problem coroutines solve

Whenever an operation has to pause — user input, an API call, a game frame, a
network packet — most programming forces a choice between two bad options:

1. **Block the thread** — wastes resources, freezes the system.
2. **Shred the code** — callbacks, event handlers, reactive pipelines, or
   manual state machines (`enum State { Step1, Step2... }`) scatter one
   cohesive story across a dozen disconnected methods.

Coroutines cheat that trade-off: sequential logic stays intact when the
outside world refuses to be sequential.

## Four appeals

1. **Right-side-out code.** Event-driven programming inverts logic: external
   events poke your code, and you reconstruct "where was I?" from fields and
   flags every time. Coroutines put code back in the driver's seat — a linear
   top-to-bottom narrative while the runtime handles pausing and resuming.
2. **Reified control flow.** Execution becomes grabbable: a suspended
   coroutine is a tangible object in memory. You can hold it, pass it over a
   channel, cancel it cleanly, step through it one yield at a time. Functions
   become controllable machines. *This is Coro.NET's core bet: an
   `IResumable` handle is exactly that pauseable object.*
3. **Grand unification.** Generators, async/await, cooperative multitasking,
   state machines/workflows, algebraic effects — all variations on pause and
   resume. One primitive, many faces.
4. **Calibration without a product goal.** Tinkering sharpens the mental
   model: suspension points, cancellation propagation, backpressure.

## Tatham's themes, mapped to design

- **Activation energy** → `CreateAsync` runs the body synchronously until the
  first yield and returns `(handle, first-yield)`. Cheap to start.
- **Easy to abandon** → capacity-1 channel: the body advances only at yield
  boundaries; cancellation is cooperative (`CloseAsync` = cancel + join).
  Tatham's caveat — discardability is a virtue only for computations you're
  *allowed* to abandon; the consumer end should be "normal" code — is why the
  scope is a tracker, not a scheduler (OPEN_ISSUES Issue 2).
- **Input queues / type-ahead** → a gap, not a feature (yet): the driver can't
  queue resumes ahead of yields. Candidate future direction, see `VISION.md`.
- **Ambient pre-filters** → deliberately absent (D6: explicit cancellation
  tokens, no ambient `AsyncLocal`).

## Use cases (target shapes)

- UI workflows / wizards — linear steps, awaiting user input.
- Game AI / game loops — per-frame turns, deterministic.
- Sagas / multi-step processes — without manual state enums.
- Structured concurrency — `CoroutineScope` as nursery semantics
  (launch / join / cancel).
- Effect systems — yield a request, the caller interprets and resumes with an
  answer (the algebraic-effects lens).
- Lazy generation — the record-breaking-values pattern: space (discard each
  value instead of building a list) and time (never compute what the consumer
  doesn't need).

## What this library is not

- Not a thread replacement, not a scheduler (no dispatchers, no work
  stealing).
- Not a reactive pipeline (no hot/cold streams — see `PARITY.md` for where
  those live).
- Not a replacement for `async`/`await` I/O; the kernel is a channel-mediated
  handshake that composes with `async`, not instead of it.