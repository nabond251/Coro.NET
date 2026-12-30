// <copyright file="CoroutineTests.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

using Funcky;

namespace Coro.NET.Tests;

public class CoroutineTests
{
    [Fact]
    public async Task Greets()
    {
        string output = "";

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

    [Fact]
    public async Task Counts()
    {
        string output = "";

        var (co, result) = await Coroutine.CreateAsync<Unit, Unit>(
            async (coroutine, args) =>
            {
                for (int i = 1; i <= 10; i++)
                {
                    output = $"co {i}";
                    _ = await coroutine.YieldAsync(Unit.Value);
                }
            },
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("co 1", output);

        result.Switch(
            ex => Assert.Fail(),
            _ => { });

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
        output = "";
        _ = await co.ResumeAsync();
        Assert.Equal("", output);

        result = await co.ResumeAsync();
        result.Switch(
            ex => { },
            _ => Assert.Fail());
    }

    [Fact]
    public async Task FirstResumePassesArgs()
    {
        string output = "";

        var (co, _) = await Coroutine.CreateAsync<Unit, (int, int, int)>(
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

    [Fact]
    public async Task ResumeReturnsYieldedValue()
    {
        var (co, result) = await Coroutine.CreateAsync<(int, int), (int, int)>(
            static async (coroutine, args) =>
            {
                var (a, b) = args;
                _ = await coroutine.YieldAsync((a + b, a - b));
            },
            (20, 10),
            TestContext.Current.CancellationToken);

        result.Switch(
            static ex => Assert.Fail(),
            static yieldedValue => Assert.Equal((30, 10), yieldedValue));
    }

    [Fact]
    public async Task YieldReturnsResumeArgs()
    {
        string output = "";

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

    [Fact]
    public async Task ResumeGetsFinalReturn()
    {
        var (co, result) = await Coroutine.CreateAsync<(int, int), Unit>(
            static (coroutine, args) =>
            {
                return (6, 7);
            },
            cancellationToken: TestContext.Current.CancellationToken);

        result.Switch(
            static ex => Assert.Fail(),
            static finalValue => { });
    }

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

        yielded.Switch(
            ex => Assert.Fail(),
            _ => { });

        cts.Cancel();

        var completed = await Task.WhenAny(observedCancellation.Task, Task.Delay(2000, TestContext.Current.CancellationToken));
        Assert.Same(observedCancellation.Task, completed);
        Assert.Equal(TaskStatus.Canceled, co.Status);
    }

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

    [Fact]
    public async Task CreateAsyncTaskBodyFaultBeforeFirstYieldReturnsRealException()
    {
        var (co, result) = await Coroutine.CreateAsync<Unit, Unit>(
            static async (coroutine, args) =>
            {
                await Task.Yield();
                throw new InvalidOperationException("boom");
            },
            Unit.Value,
            TestContext.Current.CancellationToken);

        result.Switch(
            static ex => Assert.Equal("boom", ex.Message),
            static _ => Assert.Fail("expected an error result"));
    }

    [Fact]
    public async Task CreateAsyncActionBodyFaultBeforeFirstYieldReturnsRealException()
    {
        Action<IYielder<Unit, Unit>, Unit> body =
            static (coroutine, args) => throw new InvalidOperationException("boom");
        var (co, result) = await Coroutine.CreateAsync(
            body,
            cancellationToken: TestContext.Current.CancellationToken);

        result.Switch(
            static ex => Assert.Equal("boom", ex.Message),
            static _ => Assert.Fail("expected an error result"));
    }

    [Fact]
    public async Task CreateAsyncFuncBodyFaultReturnsRealException()
    {
        Func<IYielder<Unit, Unit>, Unit, Unit> body =
            static (coroutine, args) => throw new InvalidOperationException("boom");
        var createTask = Coroutine.CreateAsync(
            body,
            cancellationToken: TestContext.Current.CancellationToken);

        var completed = await Task.WhenAny(createTask, Task.Delay(2000, TestContext.Current.CancellationToken));
        Assert.Same(createTask, completed);

        var (_, result) = await createTask;
        result.Switch(
            static ex => Assert.Equal("boom", ex.Message),
            static _ => Assert.Fail("expected an error result"));
    }

    [Fact]
    public async Task ResumeAsyncAfterCompletionReturnsError()
    {
        var (co, result) = await Coroutine.CreateAsync<Unit, Unit>(
            static async (coroutine, args) =>
            {
                _ = await coroutine.YieldAsync(Unit.Value);
            },
            Unit.Value,
            TestContext.Current.CancellationToken);

        var resumed = await co.ResumeAsync(Unit.Value);
        resumed.Switch(
            static ex => Assert.IsType<InvalidOperationException>(ex),
            static _ => Assert.Fail("expected an error result"));
    }
}
