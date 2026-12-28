# Coro.NET Codebase Analysis

## Overview
A C# coroutine library targeting .NET 11.0 with two primary implementations: synchronous `Coenumerator` and async `Coroutine`. Both provide resumable, cooperative multitasking capabilities.

## Architecture

### Core Components

#### `Coenumerator` (Non-generic)
- Implements `IEnumerable` for synchronous resume capability
- Uses a single `object?` value for yield/resume data
- `Resume()` returns `(bool status, object? value)`
- Context: `Coenumerator.Context` with typed `GetValue<T>()` helper

#### `Coenumerator<TYield, TResume>` (Generic)
- Implements `IEnumerable<TYield>`
- Typed yield and resume parameters
- `Resume(TResume?)` returns `(bool status, TYield?)`
- Context: `Coenumerator<TYield, TResume>.Context` with typed `Value`

#### `Coroutine<TYield, TResume>` (Async)
- Implements `IYielder<TYield, TResume>` and `IResumable<TYield, TResume>`
- Uses `System.Threading.Channels` for async communication
- `YieldAsync(TYield)` suspends and awaits resume
- `ResumeAsync(TResume?)` returns `Task<Result<TYield>>`
- Bounded channels (capacity 1) for flow control

### Interfaces

#### `IYielder<TYield, TResume>`
```csharp
Task<TResume?> YieldAsync(TYield value);
```

#### `IResumable<TYield, TResume>`
```csharp
TaskStatus? Status { get; }
Task<Result<TYield>> ResumeAsync(TResume? value = default);
```

## Design Patterns

1. **Generator-based Coroutines**: `Coenumerator` wraps `yield return` patterns
2. **Channel-based Async**: `Coroutine` uses producer/consumer channels
3. **Result Monad**: Uses `Funcky.Result<T>` for error handling

## Project Structure

```
Coro.NET/
├── Coenumerator.cs           # Non-generic sync coroutine
├── Coenumerator.Generic.cs   # Generic sync coroutine
├── Coroutine.cs              # Async coroutine with channels
├── IResumable.cs             # Async resume interface
├── IYielder.cs               # Async yield interface
└── Program.cs                # Demo entry point

Coro.NET.Tests/
├── CoenumeratorTests.cs      # Sync tests
├── CoroutineTests.cs         # Async tests
├── GenericCoenumeratorTests.cs # Generic sync tests
└── Coro.NET.Tests.csproj

Project Files:
├── Coro.NET.slnx             # Solution file
├── global.json               # SDK resolver (.NET 11)
├── .gitattributes
└── .gitignore
```

## Build Configuration

- **Framework**: `net11.0` (preview/.NET 11)
- **Nullable Context**: `enable`
- **Implicit Usings**: `enable`
- **Dependencies**:
  - `Funcky` 4.1.0 (monads, functional utilities)
  - `Funcky.Analyzers` 3.1.0
- **Test Framework**: xUnit v3 with Microsoft Testing Platform

## Test Coverage: 18 Tests, All Passing

### Coenumerator Tests (6 tests)
- `Greets()` - Basic initialization
- `Counts()` - Multiple resume calls
- `FirstResumePassesArgs()` - Argument passing
- `ResumeReturnsYieldedValue()` - Yield return
- `YieldReturnsResumeArgs()` - Resume args received
- `ResumeGetsFinalReturn()` - Final return value

### Coroutine Tests (6 tests)
- Identical coverage pattern with async/await

### Generic Coenumerator Tests (6 tests)
- Same coverage for generic variants

## Potential Issues

### 1. Null Reference Risk in `Coenumerator.Generic.cs`
```csharp
// Line 48: enumerator.Current accessed without null check
public (bool, TYield?) Resume(TResume? args = default)
{
    this.Args.Value = args;
    var enumerator = this.GetBuiltEnumerator();
    var status = enumerator.MoveNext();
    return (status, enumerator.Current);  // ⚠️ DANGEROUS
}
```
**Issue**: When `MoveNext()` returns `false`, `enumerator.Current` may be undefined or throw.

**Fix**:
```csharp
return (status, status ? enumerator.Current : default);
```

### 2. Channel Capacity Hardcoded
```csharp
// Coroutine.cs: Channels created with fixed capacity of 1
Channel.CreateBounded<TYield>(1),
Channel.CreateBounded<TResume?>(1),
```
**Issue**: Fixed capacity of 1 may cause `OperationCanceledException` for coroutines with multiple yields.

**Impact**: Test `Counts()` passes because it handles `ChannelClosedException`, but production code may behave unexpectedly.

**Recommendation**: Consider configurable capacity or unbounded channels for long-running coroutines.

### 3. Test Project Configuration Issue
```xml
<!-- Coro.NET.Tests.csproj -->
<OutputType>Exe</OutputType>
```
**Issue**: Test project shouldn't have `Exe` output type.

**Fix**: Remove `OutputType` or set to `Library`.

### 4. Missing Error Handling in Coroutine Tests
```csharp
// CoroutineTests.cs line 40-42
result.Switch(
    ex => Assert.Fail(),
    _ => Assert.Equal("co 1", output));
```
**Observation**: Tests expect `Result.Error` on first resume when coroutine hasn't started, but this masks the actual channel closed semantics.

### 5. No Documentation
- Missing `README.md`
- Missing `LICENSE`
- Missing `CONTRIBUTING.md`
- No XML documentation comments on public APIs

### 6. .NET 11 Preview
Targeting `.NET 11.0` which is a preview/unsupported framework. Consider:
- Targeting LTS version (`.NET 8.0` or `.NET 9.0` when available)
- Or explicitly documenting this is a preview feature

### 7. Memory Leak Potential in `Coenumerator`
```csharp
private readonly Func<Context, IEnumerator> body;
private IEnumerator? enumerator;
```
**Issue**: `body` delegate and `enumerator` reference held indefinitely.

**Recommendation**: Consider implementing `IDisposable` to allow cleanup.

### 8. No Thread Safety Guarantees
- `Coenumerator` is not thread-safe (mutable `Args` and `enumerator`)
- `Coroutine` uses channels which are thread-safe, but no documentation of guarantees

## Recommendations

### Immediate Fixes
1. **Fix `Coenumerator<TYield, TResume>.Resume()`** - Add null check before accessing `enumerator.Current`
2. **Remove `OutputType=Exe` from test project**
3. **Add null check in `Coenumerator.Resume()`** for consistency

### Documentation
4. **Create README.md** with:
   - Installation instructions
   - Quick start examples
   - API documentation links
   - License information

5. **Add XML documentation** to all public APIs

6. **Create LICENSE file** (MIT recommended for open source)

### Architecture Improvements
7. **Consider configurable channel capacity** for `Coroutine`
8. **Implement `IDisposable`** on `Coenumerator` for cleanup
9. **Add thread safety documentation** or `ConcurrentDictionary`/`lock` where needed
10. **Consider adding async/await support** to `Coenumerator` or vice versa

### Testing Improvements
11. **Add stress tests** for channel capacity limits
12. **Add integration tests** for coroutine chaining
13. **Improve error test cases** to verify channel closed semantics

## Git History

Latest commits:
- `a71dae2` Get funcky
- `54e0354` Make final return optional
- `26098d8` Use interfaces

Branch: `master` → `origin/master` (up to date)
Status: Clean working tree

## Context File Purpose

This `CONTEXT.md` serves as:
- Quick reference for code structure
- Known issues tracker
- Design decisions documentation
- Future enhancement roadmap
- Onboarding guide for new contributors
