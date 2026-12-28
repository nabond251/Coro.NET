# Coro.NET Architecture

## Overview

Coro.NET is a lightweight C# coroutine library targeting .NET 11.0, providing two complementary coroutine implementations with shared algebraic interfaces:

- **Synchronous coroutines** via `Coenumerator` (generator-based, `IEnumerable`)
- **Asynchronous coroutines** via `Coroutine` (channel-based, direct `Channel<T>` communication)
- **Structured concurrency** via `CoroutineScope` (explicit cancellation support)

All implementations use `Funcky.Result<T>` for error handling and share the `IYielder<TYield, TResume>` / `IResumable<TYield, TResume>` interfaces.

## Core Design Principles

1. **Algebraic Effects**: Coroutines are modeled as monadic computations with explicit suspend/resume points
2. **Type Safety**: Generic yield types (`TYield`) and resume types (`TResume`) provide compile-time safety
3. **Result Monad**: Errors are handled via `Funcky.Result<T>` rather than exceptions
4. **Zero Dependencies**: Only `Funcky` for monads, rest is .NET standard libraries
5. **Explicit Cancellation**: No ambient `AsyncLocal` - cancellation is explicit and controlled

## Component Diagram

```
┌─────────────────────────────────────────────────────────────────┐
│                        Coro.NET Library                         │
├─────────────────────────────────────────────────────────────────┤
│  ┌──────────────────────┐         ┌──────────────────────────┐  │
│  │   Coenumerator       │         │     Coroutine            │  │
│  │  (Synchronous)       │         │    (Asynchronous)        │  │
│  │                      │         │                          │  │
│  │   - Generator-based  │         │ - Channel-based          │  │
│  │ - IEnumerable        │         │ - Async/Await            │  │
│  │ - Resume() sync      │         │ - ResumeAsync() async    │  │
│  └──────────┬───────────┘         └──────────┬───────────────┘  │
│             │                                │                  │
│             ▼                                ▼                  │
│  ┌──────────────────────────────────────────────────────────┐   │
│  │              IYielder / IResumable Interfaces            │   │
│  │                                                          │   │
│  │  interface IYielder<TYield, TResume>                     │   │
│  │    Task<TResume?> YieldAsync(TYield value);              │   │
│  │                                                          │   │
│  │  interface IResumable<TYield, TResume>                   │   │
│  │    TaskStatus? Status { get; }                           │   │
│  │    Task<Result<TYield>> ResumeAsync(TResume? value);     │   │
│  └──────────────────────────────────────────────────────────┘   │
│             │                                │                  │
│             ▼                                ▼                  │
│  ┌──────────────────────────────────────────────────────────┐   │
│  │              CoroutineScope (Structured Concurrency)     │   │
│  │                                                          │   │
│  │  - Manages groups of coroutines with shared cancellation │   │
│  │  - Explicit CancellationToken support                    │   │
│  │  - IAsyncDisposable cleanup                              │   │
│  │  - RunAsync / RunAllAsync / RunWithTimeoutAsync          │   │
│  └──────────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────────┘
```

## Implementation Details

### 1. Coroutine<TYield, TResume> (Async)

**Pattern**: Producer/Consumer Channel

```
┌──────────────────────────────────────────────────────────────────┐
│  Coroutine<TYield, TResume>                                      │
│                                                                  │
│  Internal State:                                                 │
│  - Channel<TYield>  (capacity: 1, bounded)                       │
│  - Channel<TResume> (capacity: 1, bounded)                       │
│  - Task?            (async task tracking)                        │
│  - TaskStatus?      (task status)                                │
│                                                                  │
│  State Machine:                                                  │
│  ┌─────────────┐  YieldAsync()  ┌─────────────┐                  │
│  │  Created    │───────────────▶│  Suspended  │                  │
│  └─────────────┘                └──────┬──────┘                  │
│         │                              │                         │
│         │ ResumeAsync()                │ ResumeAsync()           │
│         │ ┌─────────────┐              │ ┌─────────────┐         │
│         │ │  Running    │───────────────▶│  Running    │         │
│         │ └─────────────┘                └──────┬──────┘         │
│         │                                       │                │
│         │                                       │ ResumeAsync()  │
│         │                                       │ ┌─────────────┐│
│         │                                        ▶│  Completed  ││
│         │                                         └─────────────┘│
│         │                                                        │
│         ▼                                                        │
│  ┌─────────────┐                                                 │
│  │  Terminated │ (channel closed, ready to consume)              │
│  └─────────────┘                                                 │
└──────────────────────────────────────────────────────────────────┘
```

**Flow**:
1. `YieldAsync(value)` → Writes to bounded channel, awaits resume
2. `ResumeAsync(args)` → Writes args to channel, awaits yield completion
3. Channels are bounded (default capacity 1) for backpressure
4. Task state tracked via `Task?` and `TaskStatus?`
5. **No IAsyncEnumerable** - direct channel communication

### 2. Coenumerator<TYield, TResume> (Sync)

**Pattern**: Generator Wrap

```
┌─────────────────────────────────────────────────────────────────┐
│  Coenumerator<TYield, TResume>                                  │
│                                                                 │
│  Internal State:                                                │
│  - Func<Context, IEnumerator>   (user coroutine body)           │
│  - IEnumerator?                 (built enumerator)              │
│  - TResume?                     (resume args)                   │
│  - TYield?                      (yielded value)                 │
│                                                                 │
│  State Machine:                                                 │
│  ┌─────────────┐  Resume()  ┌─────────────┐                     │
│  │  Created    │───────────▶│  Running    │                     │
│  └─────────────┘            └──────┬──────┘                     │
│         │                          │                            │
│         │ Resume()                 │ Resume()                   │
│         │ ┌─────────────┐          │ ┌─────────────┐            │
│         │ │  Completed  │───────────▶│  Completed  │            │
│         │ └─────────────┘            └─────────────┘            │
│         │                                                       │
│         ▼                                                       │
│  ┌─────────────┐                                                │
│  │  Terminated │ (enumerator exhausted)                         │
│  └─────────────┘                                                │
└─────────────────────────────────────────────────────────────────┘
```

**Flow**:
1. `Resume(args)` → Builds `IEnumerator`, moves to next state
2. `yield return value` → Suspends coroutine, returns to caller
3. `MoveNext()` → Returns false when enumeration complete
4. Null guard prevents accessing `enumerator.Current` after `MoveNext()` returns false

### 3. CoroutineScope<TYield, TResume> (Structured Concurrency)

**Pattern**: Task.WhenAll Group with Explicit Cancellation

```
┌─────────────────────────────────────────────────────────────────┐
│  CoroutineScope<TYield, TResume>                                │
│                                                                 │
│  Internal State:                                                │
│  - CancellationTokenSource?      (shared cancellation)          │
│  - List<IResumable<...>>?        (coroutine registry)           │
│  - List<Task>?                   (activation tasks)             │
│                                                                 │
│  Lifecycle:                                                     │
│  1. Create()              → Initialize with default CTS         │
│  2. RunAsync(body, args)  → Add coroutine, activate             │
│  3. RunAllAsync(bodies)   → Add multiple coroutines, activate   │
│  4. CancelAll()           → Cancel shared CTS                   │
│  5. DisposeAsync()        → Cancel CTS, dispose all coroutines  │
│                                                                 │
│  Activation Flow:                                               │
│  ┌──────────────────────────────────────────────────────────┐   │
│  │  Coroutine 1  Coroutine 2  Coroutine N                   │   │
│  │       │            │            │                        │   │
│  │       ▼            ▼            ▼                        │   │
│  │    RunAsync()    RunAsync()    RunAsync()                │   │
│  │       │            │            │                        │   │
│  │       └────────────┴────────────┘                        │   │
│  │                   │                                      │   │
│  │                   ▼                                      │   │
│  │            All coroutines run with shared Cancellation   │   │
│  └──────────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────────┘
```

**Key Features**:
- **Explicit Cancellation**: `CancellationToken` shared across all coroutines in scope
- **Structured Concurrency**: All coroutines share lifecycle and cancellation
- **Concurrent Activation**: `Task.WhenAll` starts all coroutines simultaneously
- **Automatic Cleanup**: `IAsyncDisposable` disposes all coroutines on scope disposal
- **Error Isolation**: Failed coroutines don't crash the entire scope

**Code Example**:
```csharp
var scope = CoroutineScope.Create();

// Run a single coroutine with scope's cancellation
await scope.RunAsync<Unit, Unit>(async (coroutine, args) =>
{
    await coroutine.YieldAsync(Unit.Value);
    return Unit.Value;
});

// Run multiple coroutines concurrently
await scope.RunAllAsync<Unit, Unit>(
    new[] {
        coro1 => coro1.YieldAsync("value 1"),
        coro2 => coro2.YieldAsync("value 2"),
        coro3 => coro3.YieldAsync("value 3")
    });

// Run with timeout
var result = await scope.RunWithTimeoutAsync<Unit, Unit>(
    async (coroutine, args) => {
        await coroutine.YieldAsync(Unit.Value);
        await Task.Delay(100);
        return Unit.Value;
    },
    TimeSpan.FromMilliseconds(50));
```

## Error Handling

All coroutines use `Funcky.Result<T>` for error handling:

```csharp
// Async coroutine
public Task<Result<TYield>> ResumeAsync(TResume? args = default)
{
    var result = TryResume();
    return Task.FromResult(result);
}

// Error variants
Result<T>.Success(T value)
Result<T>.Error(Exception exception)
```

## Memory Model

### Coroutine<TYield, TResume>
- **Channels**: Two bounded channels (default capacity 1)
- **State**: Immutable after creation (except channel consumption)
- **GC Pressure**: Low - channels handle state, no delegates stored

### Coenumerator<TYield, TResume>
- **Delegates**: Stored `Func<Context, IEnumerator>` for body
- **Enumerator**: Stored `IEnumerator?` during execution
- **GC Pressure**: Medium - delegate and enumerator held until completion

### CoroutineScope<TYield, TResume>
- **Channels**: Single optional CancellationSource
- **State**: List of coroutines and activation tasks
- **GC Pressure**: Low - coroutines disposed on scope completion

## Thread Safety

- **Coenumerator**: Not thread-safe (mutable state)
- **Coroutine**: Thread-safe (channels are lock-free)
- **CoroutineScope**: Thread-safe for AddAsync, activation is concurrent

## Performance Considerations

| Feature | Coenumerator | Coroutine | CoroutineScope |
|---------|--------------|-----------|----------------|
| **Activation** | Synchronous | Asynchronous | Concurrent |
| **Memory** | Medium | Low | Low |
| **Backpressure** | None | Bounded channels | Unbounded |
| **Error Handling** | Result<T> | Result<T> | Result<T> |
| **Use Case** | Simple sync flow | Async I/O | Parallel tasks |
| **Cancellation** | Manual | Explicit | Shared |

## Future Extensions

1. **Channel Configuration**: Make channel capacity configurable
2. **Cancellation Support**: Add CancellationToken to Coroutine (currently implicit)
3. **Coroutine Chaining**: Support coroutine composition
4. **Debugging**: Add state visualization for debugging
5. **Testing**: Add async test helpers for coroutines
