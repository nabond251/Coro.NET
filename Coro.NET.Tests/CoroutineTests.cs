// <copyright file="CoroutineTests.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Tests;

/// <summary>
/// Tests for the <see cref="Coroutine"/> algebra: resume protocol, cancellation wakeups,
/// completion task states, and the pre-first-yield fault unwrapping of
/// <c>Coroutine.CreateAsync</c> overloads.
/// </summary>
public class CoroutineTests
{
    /// <summary>
    /// A synchronous Action body runs to completion during CreateAsync, and the
    /// coroutine reports RanToCompletion.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task Greets()
    {
        var output = string.Empty;

        var (co, _) = await Coroutine.CreateAsync<Unit, Unit>(
            (coroutine, args) =>
            {
                output = "hi";
            },
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(co);
        Assert.Equal("hi", output);
        Assert.Equal(TaskStatus.RanToCompletion, co.Status);
    }

    /// <summary>
    /// A coroutine that yields once per loop iteration advances one step per resume;
    /// once the body has completed, a further resume surfaces an error result.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task Counts()
    {
        var output = string.Empty;

        var (co, result) = await Coroutine.CreateAsync<Unit, Unit>(
            async (coroutine, args) =>
            {
                for (var i = 1; i <= 10; i++)
                {
                    output = $"co {i}";
                    _ = await coroutine.YieldAsync(Unit.Value);
                }
            },
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("co 1", output);

        switch (result)
        {
            case Error:
                Assert.Fail();
                break;
            case Ok<Unit>:
                break;
        }

        _ = await co.ResumeAsync();
        Assert.Equal("co 2", output);
        _ = await co.ResumeAsync();
        Assert.Equal("co 3", output);
        _ = await co.ResumeAsync();
        Assert.Equal("co 4", output);
        _ = await co.ResumeAsync();
        Assert.Equal("co 5", output);
        _ = await co.ResumeAsync();
        Assert.Equal("co 6", output);
        _ = await co.ResumeAsync();
        Assert.Equal("co 7", output);
        _ = await co.ResumeAsync();
        Assert.Equal("co 8", output);
        _ = await co.ResumeAsync();
        Assert.Equal("co 9", output);
        _ = await co.ResumeAsync();
        Assert.Equal("co 10", output);
        output = string.Empty;
        _ = await co.ResumeAsync();
        Assert.Equal(string.Empty, output);

        result = await co.ResumeAsync();
        switch (result)
        {
            case Error:
                break;
            case Ok<Unit>:
                Assert.Fail();
                break;
        }
    }

    /// <summary>
    /// The initial arguments supplied to <c>CreateAsync</c> reach the body unchanged.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task FirstResumePassesArgs()
    {
        var output = string.Empty;

        var (_, _) = await Coroutine.CreateAsync<Unit, (int, int, int)>(
            (coroutine, args) =>
            {
                var (a, b, c) = args;
                output = $"co {a} {b} {c}";
                return Task.CompletedTask;
            },
            (1, 2, 3),
            TestContext.Current.CancellationToken);

        Assert.Equal("co 1 2 3", output);
    }

    /// <summary>
    /// The create result carries the value produced by the body's first yield.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task ResumeReturnsYieldedValue()
    {
        var (_, result) = await Coroutine.CreateAsync<(int, int), (int, int)>(
            static async (coroutine, args) =>
            {
                var (a, b) = args;
                _ = await coroutine.YieldAsync((a + b, a - b));
            },
            (20, 10),
            TestContext.Current.CancellationToken);

        switch (result)
        {
            case Error:
                Assert.Fail();
                break;
            case Ok<(int, int)>(var yieldedValue):
                Assert.Equal((30, 10), yieldedValue);
                break;
        }
    }

    /// <summary>
    /// The value supplied to <c>ResumeAsync</c> is what the body's awaiting
    /// yield expression receives.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task YieldReturnsResumeArgs()
    {
        var output = string.Empty;

        var (co, _) = await Coroutine.CreateAsync<Unit, (int, int)>(
            async (coroutine, args) =>
            {
                var yielded = await coroutine.YieldAsync(Unit.Value);
                var (a, b) = yielded;
                output = $"co {a} {b}";
            },
            cancellationToken: TestContext.Current.CancellationToken);

        _ = await co.ResumeAsync((4, 5));
        Assert.Equal("co 4 5", output);
    }

    /// <summary>
    /// A body that returns a value without yielding delivers it through the
    /// create result without error.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task ResumeGetsFinalReturn()
    {
        var (_, result) = await Coroutine.CreateAsync<(int, int), Unit>(
            static (coroutine, args) =>
            {
                return (6, 7);
            },
            cancellationToken: TestContext.Current.CancellationToken);

        switch (result)
        {
            case Error:
                Assert.Fail();
                break;
            case Ok<(int, int)>:
                break;
        }
    }

    /// <summary>
    /// A body that asynchronously produces a final value without yielding
    /// delivers it through the create result without error.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task ResumeGetsAsyncFinalReturn()
    {
        var (_, result) = await Coroutine.CreateAsync<(int, int), Unit>(
            static async (coroutine, args) =>
            {
                await Task.Yield();
                return (6, 7);
            },
            cancellationToken: TestContext.Current.CancellationToken);

        switch (result)
        {
            case Error:
                Assert.Fail();
                break;
            case Ok<(int, int)>(var finalValue):
                Assert.Equal((6, 7), finalValue);
                break;
        }
    }

    /// <summary>
    /// Cancelling the token unblocks a coroutine parked in <c>Yield</c>, which
    /// observes the cancellation and transitions to the <c>Canceled</c> state.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task CancelTokenWakesParkedCoroutine()
    {
        using var cts = new CancellationTokenSource();
        var observedCancellation = new TaskCompletionSource<bool>();

        var (co, yielded) = await Coroutine.CreateAsync<Unit, Unit>(
            async (coroutine, args) =>
            {
                try
                {
                    _ = await coroutine.YieldAsync(Unit.Value);
                }
                catch (OperationCanceledException)
                {
                    _ = observedCancellation.TrySetResult(true);
                    throw;
                }
            },
            Unit.Value,
            cts.Token);

        switch (yielded)
        {
            case Error:
                Assert.Fail();
                break;
            case Ok<Unit>:
                break;
        }

        await cts.CancelAsync();

        var completed = await Task.WhenAny(observedCancellation.Task, Task.Delay(2000, TestContext.Current.CancellationToken));
        Assert.Same(observedCancellation.Task, completed);

        // The body's rethrow reaches CompletionTask one scheduling hop after the
        // catch block signals — wait for that transition so the status assertion
        // is deterministic instead of racing the wrapper's continuation.
        var transitioned = await Task.WhenAny(co.CompletionTask, Task.Delay(2000, TestContext.Current.CancellationToken));
        Assert.Same(co.CompletionTask, transitioned);
        Assert.Equal(TaskStatus.Canceled, co.Status);
    }

    /// <summary>
    /// <c>CompletionTask</c> stays pending while the coroutine is parked at a
    /// yield and reaches <c>RanToCompletion</c> once the body is driven to completion.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task CompletionTaskCompletesWhenBodyFinishes()
    {
        var (co, _) = await Coroutine.CreateAsync<Unit, Unit>(
            static async (coroutine, args) =>
            {
                _ = await coroutine.YieldAsync(Unit.Value);
            },
            Unit.Value,
            TestContext.Current.CancellationToken);

        Assert.False(co.CompletionTask.IsCompleted);

        _ = await co.ResumeAsync();
        await co.CompletionTask;

        Assert.Equal(TaskStatus.RanToCompletion, co.CompletionTask.Status);
    }

    /// <summary>
    /// A body that throws before the first yield faults <c>CompletionTask</c>
    /// with the original exception.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task CompletionTaskFaultsWhenBodyThrows()
    {
        var (co, _) = await Coroutine.CreateAsync(
            (Action<IYielder<Unit, Unit>, Unit>)((coroutine, args) =>
            {
                throw new InvalidOperationException("boom");
            }),
            Unit.Value,
            TestContext.Current.CancellationToken);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => co.CompletionTask);
    }

    /// <summary>
    /// A <c>Task</c> body that faults before the coroutine's first yield surfaces
    /// the real exception through the create result instead of wrapping it.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task CreateAsyncTaskBodyFaultBeforeFirstYieldReturnsRealException()
    {
        var (_, result) = await Coroutine.CreateAsync<Unit, Unit>(
            static async (coroutine, args) =>
            {
                await Task.Yield();
                throw new InvalidOperationException("boom");
            },
            Unit.Value,
            TestContext.Current.CancellationToken);

        switch (result)
        {
            case Error error:
                Assert.Equal("boom", error.Exception.Message);
                break;
            case Ok<Unit>:
                Assert.Fail("expected an error result");
                break;
        }
    }

    /// <summary>
    /// An <c>Action</c> body that faults synchronously surfaces the real exception
    /// through the create result instead of wrapping it.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task CreateAsyncActionBodyFaultBeforeFirstYieldReturnsRealException()
    {
        static void Body(IYielder<Unit, Unit> coroutine, Unit args)
        {
            throw new InvalidOperationException("boom");
        }

        var (_, result) = await Coroutine.CreateAsync(
            (Action<IYielder<Unit, Unit>, Unit>)Body,
            cancellationToken: TestContext.Current.CancellationToken);

        switch (result)
        {
            case Error error:
                Assert.Equal("boom", error.Exception.Message);
                break;
            case Ok<Unit>:
                Assert.Fail("expected an error result");
                break;
        }
    }

    /// <summary>
    /// A <c>Func</c> body that faults synchronously surfaces the real exception on
    /// the create task's result.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task CreateAsyncFuncBodyFaultReturnsRealException()
    {
        static Unit Body(IYielder<Unit, Unit> coroutine, Unit args)
        {
            throw new InvalidOperationException("boom");
        }

        var createTask = Coroutine.CreateAsync(
            (Func<IYielder<Unit, Unit>, Unit, Unit>)Body,
            cancellationToken: TestContext.Current.CancellationToken);

        var completed = await Task.WhenAny(createTask, Task.Delay(2000, TestContext.Current.CancellationToken));
        Assert.Same(createTask, completed);

        var (_, result) = await createTask;
        switch (result)
        {
            case Error error:
                Assert.Equal("boom", error.Exception.Message);
                break;
            case Ok<Unit>:
                Assert.Fail("expected an error result");
                break;
        }
    }

    /// <summary>
    /// Resuming a coroutine that completes during the resume surfaces an error
    /// result rather than faulting the driver.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task ResumeAsyncAfterCompletionReturnsError()
    {
        var (co, _) = await Coroutine.CreateAsync<Unit, Unit>(
            static async (coroutine, args) =>
            {
                _ = await coroutine.YieldAsync(Unit.Value);
            },
            Unit.Value,
            TestContext.Current.CancellationToken);

        var resumed = await co.ResumeAsync(Unit.Value);
        switch (resumed)
        {
            case Error error:
                _ = Assert.IsType<InvalidOperationException>(error.Exception);
                break;
            case Ok<Unit>:
                Assert.Fail("expected an error result");
                break;
        }
    }
}
