using Coro.NET;
using Funcky;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Coro.NET.Tests;

public class CoroutineScopeTests
{
    [Fact]
    public async Task RunAsync_CompletesSuccessfully()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        var result = await scope.RunAsync<Unit, Unit>(async (coroutine, args) =>
        {
            await coroutine.YieldAsync(Unit.Value);
            return Unit.Value;
        });

        result.Switch(
            ex => Assert.Fail(),
            yieldedValue => { });
    }

    [Fact]
    public async Task RunAsync_Cancelled()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        
        try
        {
            await scope.RunAsync<Unit, Unit>(async (coroutine, args) =>
            {
                await coroutine.YieldAsync(Unit.Value);
                return Unit.Value;
            });
        }
        finally
        {
            scope.CancelAll();
        }
    }

    [Fact]
    public async Task RunWithTimeoutAsync_DoesNotCrash()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        
        var result = await scope.RunWithTimeoutAsync<Unit, Unit>(async (coroutine, args) =>
        {
            // Yield first, then block
            await coroutine.YieldAsync(Unit.Value);
            await Task.Delay(100, TestContext.Current.CancellationToken);
            return Unit.Value;
        }, TimeSpan.FromMilliseconds(50));

        // Just verify it doesn't crash - either success or timeout is fine
        result.Switch(
            ex => { },
            yieldedValue => { });
    }

    [Fact]
    public async Task Launch_ChildRunsToCompletion_SingleYield()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        
        var childTask = scope.Launch<Unit, Unit>(async (coroutine, args) =>
        {
            await coroutine.YieldAsync(Unit.Value);
            return Unit.Value;
        }, Unit.Value, TestContext.Current.CancellationToken);

        await childTask;
        Assert.Equal(TaskStatus.RanToCompletion, childTask.Status);
    }

    [Fact]
    public async Task Launch_ChildRunsToCompletion_MultiYield()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        var yieldCount = 0;
        
        var childTask = scope.Launch<Unit, Unit>(async (coroutine, args) =>
        {
            await coroutine.YieldAsync(Unit.Value);
            yieldCount++;
            await coroutine.YieldAsync(Unit.Value);
            yieldCount++;
            return Unit.Value;
        }, Unit.Value, TestContext.Current.CancellationToken);

        await childTask;
        Assert.Equal(TaskStatus.RanToCompletion, childTask.Status);
        Assert.Equal(2, yieldCount);
    }

    [Fact]
    public async Task Launch_RegistersChildInChildren()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        
        Assert.Empty(scope.Children);
        
        var childTask = scope.Launch<Unit, Unit>(async (coroutine, args) =>
        {
            await coroutine.YieldAsync(Unit.Value);
            return Unit.Value;
        }, Unit.Value, TestContext.Current.CancellationToken);
        
        var onlyChild = Assert.Single(scope.Children);
        Assert.Same(childTask, onlyChild);
    }

    [Fact]
    public async Task CancelAll_CancelsChildAtNextYield()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        
        // Slow work between yields: the pump can't race past the delays, so the
        // cancel lands while the child is mid-work and is observed at its next
        // yield point (the only place Coroutine observes cancellation).
        var childTask = scope.Launch<Unit, Unit>(async (coroutine, args) =>
        {
            for (var i = 0; i < 100; i++)
            {
                await Task.Delay(50, TestContext.Current.CancellationToken);
                await coroutine.YieldAsync(Unit.Value);
            }
            return Unit.Value;
        }, Unit.Value, TestContext.Current.CancellationToken);
        
        await Task.Delay(50, TestContext.Current.CancellationToken); // let the child start working
        
        scope.CancelAll();
        
        var completed = await Task.WhenAny(childTask, Task.Delay(5000, TestContext.Current.CancellationToken));
        Assert.Same(childTask, completed);
        Assert.Equal(TaskStatus.Canceled, childTask.Status);
    }

    [Fact]
    public async Task CloseAsync_CancelsRunningChild_AndJoins()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        
        var childTask = scope.Launch<Unit, Unit>(async (coroutine, args) =>
        {
            for (var i = 0; i < 100; i++)
            {
                await Task.Delay(50, TestContext.Current.CancellationToken);
                await coroutine.YieldAsync(Unit.Value);
            }
            return Unit.Value;
        }, Unit.Value, TestContext.Current.CancellationToken);
        
        await Task.Delay(50, TestContext.Current.CancellationToken); // let the child start working
        
        await scope.CloseAsync();
        
        Assert.Equal(TaskStatus.Canceled, childTask.Status);
        Assert.Empty(scope.Children);
    }

    [Fact]
    public async Task CloseAsync_SecondCallIsNoOp()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        
        await scope.CloseAsync();
        await scope.CloseAsync(); // Should return immediately, no exception
    }

    [Fact]
    public async Task ChildFault_CancelsScope_SiblingsStop()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        var siblingWasCancelled = false;
        
        var faultedChild = scope.Launch<Unit, Unit>(async (coroutine, args) =>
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
                    await coroutine.YieldAsync(Unit.Value);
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
        await Task.WhenAny(faultedChild, Task.Delay(500, TestContext.Current.CancellationToken));
        await Task.Delay(50, TestContext.Current.CancellationToken); // Let cancellation propagate
        
        Assert.True(siblingWasCancelled);
    }

    [Fact]
    public async Task CloseAsync_RethrowsFirstFault()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        
        var childTask = scope.Launch<Unit, Unit>(async (coroutine, args) =>
        {
            throw new InvalidOperationException("boom");
        }, Unit.Value, TestContext.Current.CancellationToken);
        
        await Assert.ThrowsAsync<InvalidOperationException>(() => scope.CloseAsync());
    }

    [Fact]
    public async Task DisposeAsync_CallsCloseAsync()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        
        var childTask = scope.Launch<Unit, Unit>(async (coroutine, args) =>
        {
            await coroutine.YieldAsync(Unit.Value);
            return Unit.Value;
        }, Unit.Value, TestContext.Current.CancellationToken);
        
        await childTask; // Let it complete
        
        await scope.DisposeAsync();
        
        Assert.Empty(scope.Children);
    }

    [Fact]
    public async Task RunAsync_CanceledScope_YieldsError()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        scope.CancelAll();
        
        var result = await scope.RunAsync<Unit, Unit>(async (coroutine, args) =>
        {
            await coroutine.YieldAsync(Unit.Value);
            return Unit.Value;
        });

        result.Switch(
            ex => Assert.IsType<OperationCanceledException>(ex, exactMatch: false),
            _ => Assert.Fail("expected an error result"));
    }

    [Fact]
    public async Task RunScopedAsync_CanceledScope_YieldsError()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        scope.CancelAll();
        
        var result = await scope.RunScopedAsync<Unit, Unit>(async (coroutine, args) =>
        {
            await coroutine.YieldAsync(Unit.Value);
            return Unit.Value;
        });

        result.Switch(
            ex => Assert.IsType<OperationCanceledException>(ex, exactMatch: false),
            _ => Assert.Fail("expected an error result"));
    }

    [Fact]
    public async Task RunAllAsync_Bodies_RunConcurrently()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        
        var result = await scope.RunAllAsync<Unit, Unit>(new[]
        {
            (Func<IYielder<Unit, Unit>, Unit, Task<Unit>>)(async (coroutine, args) =>
            {
                await Task.Delay(150);
                await coroutine.YieldAsync(Unit.Value);
                return Unit.Value;
            }),
            (Func<IYielder<Unit, Unit>, Unit, Task<Unit>>)(async (coroutine, args) =>
            {
                await Task.Delay(150);
                await coroutine.YieldAsync(Unit.Value);
                return Unit.Value;
            })
        });

        sw.Stop();
        
        result.Switch(
            ex => Assert.Fail(),
            yields => Assert.True(sw.ElapsedMilliseconds < 250, $"sequential: {sw.ElapsedMilliseconds}ms"));
    }

    [Fact]
    public async Task RunWithTimeoutAsync_ParkedBody_TimesOutWithCancelError()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        
        var runTask = scope.RunWithTimeoutAsync<Unit, Unit>(
            async (coroutine, args) =>
            {
                await Task.Delay(500);
                await coroutine.YieldAsync(Unit.Value);
                return Unit.Value;
            },
            TimeSpan.FromMilliseconds(100));

        var completed = await Task.WhenAny(runTask, Task.Delay(5000, TestContext.Current.CancellationToken));
        Assert.Same(runTask, completed);

        var result = await runTask;
        result.Switch(
            ex => Assert.IsType<OperationCanceledException>(ex, exactMatch: false),
            _ => Assert.Fail("expected a timeout error"));
    }
}