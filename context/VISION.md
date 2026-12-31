# Vision — long-term direction

**Status:** VISION (2026-12-31) — no commitments. Raw design-session notes preserved verbatim in `archive/DESIGN_SESSION_2026-12-30.md`. Nothing here is scheduled; this is the shape of where the library could go.

## 1. BCL Channel shape

`Coroutine` should mirror the BCL `Channel`: Channel has a producer (`ChannelWriter`) and a consumer (`ChannelReader`); Coroutine has a producer `IYielder` (`CoroutineYielder`) and a consumer `IResumable` (`CoroutineResumer`). The plan: rename the interfaces accordingly, and have `Coroutine<TYield,TResume>` implement both producer and consumer interfaces — just as `Channel` implements both. The factory shape already mirrors Channel's. Potentially a big lift — stay the course and start with IYielder etc.; this is the shape of the long-term vision.

## 2. Step type — handle + result

The tuple of handle + result that comes out of the create methods is a real, meaningful abstraction in this system. Candidate name: **step** (TBD). It would kind of pair with `Task` — which means wanting a struct counterpart like `ValueTask` for efficiency purposes (a `ValueStep`?).

## 3. Step return from ResumeAsync proper

The step return could also be something we get from `ResumeAsync` proper. The handle part doesn't do squat in the resume context (that's what we're resuming to begin with) — but hear me out, combined with #4.

## 4. Variable-type step model

A couple of flavors of coroutine running around:

- **Fixed-type (current):** same yield type and same resume type throughout.
- **Variable-type:** yield a response channel out and that response be of a variable type. Inverts the whole async/await structure — await can handle different types, so would this. The handle/resumable/CoroutineResumer would be able to take on a variety of different channel content types, get spit back each resume, and a new step get kicked off with the specific type of that step's input.

Not sure just how well this will all work in practice, or how easy it is to switch between the fixed-type model and the variable-type step model — but I like the idea. In theory. Feasibility unproven.

## 5. Surviving future extensions (from the old ARCHITECTURE.md)

- **Channel configuration:** make channel capacity configurable.
- **Coroutine chaining:** support coroutine composition.
- **Debugging:** state visualization for debugging.
- **Testing:** async test helpers for coroutines.

Superseded and dropped: "add CancellationToken to Coroutine (currently implicit)" — `CreateAsync` already takes an explicit `CancellationToken`.

## 6. Enumerable bridges

Coro.NET coroutines are producer-shaped streams; the BCL's lazy-sequence shapes are the interop target.

- **`IAsyncEnumerable<T>` first.** A coroutine whose `TYield` is `T` and whose `TResume` is the default/`Unit` type is a generator in all but name; bridge it with an `AsAsyncEnumerable()`/`ToAsyncEnumerable()` extension. Precedent: the sibling `Coroutines` repo already ships `ToAsyncEnumerable()` (see `PARITY.md`); the driver + channel-relay + lifecycle shape (noseratio's `AsyncCoroutineProxy` pattern) is the reference implementation. The bridge owns the lifecycle: disposal maps to cancel + join. Backpressure already works via the capacity-1 channel.
- **Reverse direction:** consume an `IAsyncEnumerable<T>` as a coroutine's input source — the coroutine-as-adapter shape from Tatham's taxonomy (`TATHAM.md`).
- **`IEnumerable<T>` — questionable.** The library is async-only (D7); a sync bridge would need sync-over-async or a sync-only body shape. Maybe, but only if a real use case shows up — don't build it speculatively.
