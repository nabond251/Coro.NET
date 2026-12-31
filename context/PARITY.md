# Parity — sibling coroutine repos

Status: LIVE (2026-12-31). Survey of local repos attempting the same
territory, per user request. Focus: `Coroutines`, `CoroutineInteractions`,
`KotlinStyleCoroutines`. Lineage: `CoroCombo` and `Corolla` are earlier
attempts (each keeps its own Tatham comparison); `CoSharp` is a different
animal (preprocessor-based).

## Coroutines — the closest sibling

- Kernel: capacity-1 ping-pong; `IYielder<TYield, TResume>` (same interface
  name as Coro.NET!), `CoroutineStep<TYield, TResult>` = `Yielded |
  Completed`, `YieldFromAsync`, `ToAsyncEnumerable()`.
- Design doc: "four primitives, three composites, one owner" — working name
  **Loom**; milestones M1–M6, where M1 is "interop: IAsyncEnumerable bridges,
  LINQ — first interop proof."
- Parity items for Coro.NET:
  - `CoroutineStep` ≈ our step vision (`VISION.md` §2/§3) — they already
    named and shipped it; ours is still TBD.
  - `ToAsyncEnumerable()` ≈ the bridge we want (`VISION.md` §6) — precedent
    exists; shape is borrowable.
  - `YieldFromAsync` ≈ coroutine chaining (`VISION.md` §5).
  - Runner-as-ambient-pre-filter (per their `TathamComparison.md`) — a
    pattern we deliberately rejected (D6: explicit tokens).

## CoroutineInteractions

- Elm-style effect producers: `Correspondance<TRequest, TResponse>` — a
  channel carrying a reply handle; mock-free tests that assert exact effect
  sequences. Lineage acknowledged in its README: Seemann's *Pure Interactions*,
  Redux-Saga, Android Messenger `replyTo`.
- Its own README concedes: "calling this a coroutine system may be premature"
  — it is effects *on top of* a handshake, not a handshake itself.
- Parity items:
  - The effect layer is an adapter/composite over ping-pong. Coro.NET has no
    effect abstraction yet; this is the shape to study when we add one (the
    algebraic-effects lens from `MOTIVATION.md`).
  - The test pattern (assert exact effect sequences, no mocks) transfers
    directly.

## KotlinStyleCoroutines

- Zero-dep net11/C# 15: `Continuation<T>` primitive → scope/job → dispatchers
  → channel-based Flow → Shared/StateFlow → operators → Blazor lifecycle
  bridge (`LaunchedEffect`, `CollectAsStateWithLifecycle`).
- Parity items:
  - Cold/hot stream semantics (Flow vs SharedFlow) — use cases Coro.NET
    deliberately does not cover (reactive pipelines). Noted here so the
    absence is a choice, not an oversight.
  - `Continuation<T>` is the symmetric-coroutine primitive Coro.NET lacks
    (TAOCP-style). Not planned — D1 asymmetric handshake.
  - Lifecycle binding (Blazor) — the UI-workflow use case has a production
    shape there; if Coro.NET grows a UI story, that is the reference.

## Verdict — borrow vs leave

| Item | Source | Verdict |
|---|---|---|
| Step type (`Yielded`/`Completed`) | Coroutines | Borrow the shape; naming still open (`VISION.md` §2) |
| `ToAsyncEnumerable` bridge | Coroutines | Borrow as starting point for `VISION.md` §6 |
| Effect/interpreter layer | CoroutineInteractions | Future; study the shape first |
| Effect-sequence test pattern | CoroutineInteractions | Adopt when the effect layer lands |
| Flow hot/cold, dispatchers, lifecycle | KotlinStyleCoroutines | Leave — different product |
| Symmetric `Continuation<T>` | KotlinStyleCoroutines | Leave — D1 asymmetric handshake |
| Runner as pre-filter | Coroutines | Leave — D6 explicit tokens |