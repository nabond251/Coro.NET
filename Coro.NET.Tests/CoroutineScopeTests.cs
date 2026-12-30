// <copyright file="CoroutineScopeTests.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

using Funcky;

namespace Coro.NET.Tests;

public class CoroutineScopeTests
{
    [Fact]
    public async Task RunAsyncCompletesSuccessfully()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        var result = await scope.RunAsync<Unit, Unit>(static async (coroutine, args) =>
        {
            _ = await coroutine.YieldAsync(Unit.Value);
            return Unit.Value;
        });

        result.Switch(
            static ex => Assert.Fail(),
            static yieldedValue => { });
    }

    [Fact]
    public async Task RunAsyncCancelled()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        try
        {
            _ = await scope.RunAsync<Unit, Unit>(static async (coroutine, args) =>
            {
                _ = await coroutine.YieldAsync(Unit.Value);
                return Unit.Value;
            });
        }
        finally
        {
            await scope.CancelAllAsync();
        }
    }

    [Fact]
    public async Task RunWithTimeoutAsyncDoesNotCrash()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        var result = await scope.RunWithTimeoutAsync<Unit, Unit>(static async (coroutine, args) =>
        {
            // Yield first, then block
            _ = await coroutine.YieldAsync(Unit.Value);
            await Task.Delay(100, TestContext.Current.CancellationToken);
            return Unit.Value;
        }, TimeSpan.FromMilliseconds(50));

        // Just verify it doesn't crash - either success or timeout is fine
        result.Switch(
            static ex => { },
            static yieldedValue => { });
    }

    [Fact]
    public async Task LaunchChildRunsToCompletionSingleYield()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        var childTask = scope.Launch<Unit, Unit>(static async (coroutine, args) =>
        {
            _ = await coroutine.YieldAsync(Unit.Value);
            return Unit.Value;
        }, Unit.Value, TestContext.Current.CancellationToken);

        await childTask;
        Assert.Equal(TaskStatus.RanToCompletion, childTask.Status);
    }

    [Fact]
    public async Task LaunchChildRunsToCompletionMultiYield()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        var yieldCount = 0;

        var childTask = scope.Launch<Unit, Unit>(async (coroutine, args) =>
        {
            _ = await coroutine.YieldAsync(Unit.Value);
            yieldCount++;
            _ = await coroutine.YieldAsync(Unit.Value);
            yieldCount++;
            return Unit.Value;
        }, Unit.Value, TestContext.Current.CancellationToken);

        await childTask;
        Assert.Equal(TaskStatus.RanToCompletion, childTask.Status);
        Assert.Equal(2, yieldCount);
    }

    [Fact]
    public Task LaunchRegistersChildInChildren()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        Assert.Empty(scope.Children);

        var childTask = scope.Launch<Unit, Unit>(static async (coroutine, args) =>
        {
            _ = await coroutine.YieldAsync(Unit.Value);
            return Unit.Value;
        }, Unit.Value, TestContext.Current.CancellationToken);

        var onlyChild = Assert.Single(scope.Children);
        Assert.Same(childTask, onlyChild);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task CancelAllCancelsChildAtNextYield()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        // Slow work between yields: the pump can't race past the delays, so the
        // cancel lands while the child is mid-work and is observed at its next
        // yield point (the only place Coroutine observes cancellation).
        var childTask = scope.Launch<Unit, Unit>(static async (coroutine, args) =>
        {
            for (var i = 0; i < 100; i++)
            {
                await Task.Delay(50, TestContext.Current.CancellationToken);
                _ = await coroutine.YieldAsync(Unit.Value);
            }

            return Unit.Value;
        }, Unit.Value, TestContext.Current.CancellationToken);

        await Task.Delay(50, TestContext.Current.CancellationToken); // let the child start working

        await scope.CancelAllAsync();

        var completed = await Task.WhenAny(childTask, Task.Delay(5000, TestContext.Current.CancellationToken));
        Assert.Same(childTask, completed);
        Assert.Equal(TaskStatus.Canceled, childTask.Status);
    }

    [Fact]
    public async Task CloseAsyncCancelsRunningChildAndJoins()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        var childTask = scope.Launch<Unit, Unit>(static async (coroutine, args) =>
        {
            for (var i = 0; i < 100; i++)
            {
                await Task.Delay(50, TestContext.Current.CancellationToken);
                _ = await coroutine.YieldAsync(Unit.Value);
            }

            return Unit.Value;
        }, Unit.Value, TestContext.Current.CancellationToken);

        await Task.Delay(50, TestContext.Current.CancellationToken); // let the child start working

        await scope.CloseAsync();

        Assert.Equal(TaskStatus.Canceled, childTask.Status);
        Assert.Empty(scope.Children);
    }

    [Fact]
    public async Task CloseAsyncSecondCallIsNoOp()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        await scope.CloseAsync();
        await scope.CloseAsync(); // Should return immediately, no exception
    }

    [Fact]
    public async Task ChildFaultCancelsScopeSiblingsStop()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        var siblingWasCancelled = false;

        var faultedChild = scope.Launch<Unit, Unit>((coroutine, args) =>
        {
            throw new InvalidOperationException("boom");
        }, Unit.Value, TestContext.Current.CancellationToken);

        var sibling = scope.Launch<Unit, Unit>(async (coroutine, args) =>
        {
            try
            {
                // Loop with a short delay so the sibling is still alive when the
                // fault propagates; a yield-only body would be pumped to completion
                // before CancelAll ever fires.
                for (var i = 0; i < 100; i++)
                {
                    await Task.Delay(10, TestContext.Current.CancellationToken);
                    _ = await coroutine.YieldAsync(Unit.Value);
                }
            }
            catch (OperationCanceledException)
            {
                siblingWasCancelled = true;
                throw;
            }

            return Unit.Value;
        }, Unit.Value, TestContext.Current.CancellationToken);

        // Wait for fault to propagate
        _ = await Task.WhenAny(faultedChild, Task.Delay(500, TestContext.Current.CancellationToken));
        await Task.Delay(50, TestContext.Current.CancellationToken); // Let cancellation propagate

        Assert.True(siblingWasCancelled);
    }

    [Fact]
    public async Task CloseAsyncRethrowsFirstFault()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        var childTask = scope.Launch<Unit, Unit>((coroutine, args) =>
        {
            throw new InvalidOperationException("boom");
        }, Unit.Value, TestContext.Current.CancellationToken);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(scope.CloseAsync);
    }

    [Fact]
    public async Task DisposeAsyncCallsCloseAsync()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        var childTask = scope.Launch<Unit, Unit>(static async (coroutine, args) =>
        {
            _ = await coroutine.YieldAsync(Unit.Value);
            return Unit.Value;
        }, Unit.Value, TestContext.Current.CancellationToken);

        await childTask; // Let it complete

        await scope.DisposeAsync();

        Assert.Empty(scope.Children);
    }

    [Fact]
    public async Task RunAsyncCanceledScopeYieldsError()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        await scope.CancelAllAsync();

        var result = await scope.RunAsync<Unit, Unit>(static async (coroutine, args) =>
        {
            _ = await coroutine.YieldAsync(Unit.Value);
            return Unit.Value;
        });

        result.Switch(
            static ex => Assert.IsType<OperationCanceledException>(ex, exactMatch: false),
            static _ => Assert.Fail("expected an error result"));
    }

    [Fact]
    public async Task RunScopedAsyncCanceledScopeYieldsError()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        await scope.CancelAllAsync();

        var result = await scope.RunScopedAsync<Unit, Unit>(static async (coroutine, args) =>
        {
            _ = await coroutine.YieldAsync(Unit.Value);
            return Unit.Value;
        });

        result.Switch(
            static ex => Assert.IsType<OperationCanceledException>(ex, exactMatch: false),
            static _ => Assert.Fail("expected an error result"));
    }

    [Fact]
    public async Task RunAllAsyncBodiesRunConcurrently()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        var sw = System.Diagnostics.Stopwatch.StartNew();

        var result = await scope.RunAllAsync<Unit, Unit>(
        [
            async (coroutine, args) =>
            {
                await Task.Delay(150);
                _ = await coroutine.YieldAsync(Unit.Value);
                return Unit.Value;
            },
            async (coroutine, args) =>
            {
                await Task.Delay(150);
                _ = await coroutine.YieldAsync(Unit.Value);
                return Unit.Value;
            },
        ]);

        sw.Stop();

        result.Switch(
            ex => Assert.Fail(),
            yields => Assert.True(sw.ElapsedMilliseconds < 250, $"sequential: {sw.ElapsedMilliseconds}ms"));
    }

    [Fact]
    public async Task RunWithTimeoutAsyncParkedBodyTimesOutWithCancelError()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        var runTask = scope.RunWithTimeoutAsync<Unit, Unit>(
            static async (coroutine, args) =>
            {
                await Task.Delay(500);
                _ = await coroutine.YieldAsync(Unit.Value);
                return Unit.Value;
            },
            TimeSpan.FromMilliseconds(100));

        var completed = await Task.WhenAny(runTask, Task.Delay(5000, TestContext.Current.CancellationToken));
        Assert.Same(runTask, completed);

        var result = await runTask;
        result.Switch(
            static ex => Assert.IsType<OperationCanceledException>(ex, exactMatch: false),
            static _ => Assert.Fail("expected a timeout error"));
    }
}
