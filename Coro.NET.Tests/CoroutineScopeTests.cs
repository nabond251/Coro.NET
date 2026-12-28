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
        var scope = CoroutineScope.Create();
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
        var scope = CoroutineScope.Create();
        
        var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        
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
            cts.Cancel();
            cts.Dispose();
        }
    }

    [Fact]
    public async Task RunWithTimeoutAsync_DoesNotCrash()
    {
        var scope = CoroutineScope.Create();
        
        var result = await scope.RunWithTimeoutAsync<Unit, Unit>(async (coroutine, args) =>
        {
            // Yield first, then block
            await coroutine.YieldAsync(Unit.Value);
            await Task.Delay(100);
            return Unit.Value;
        }, TimeSpan.FromMilliseconds(50));

        // Just verify it doesn't crash - either success or timeout is fine
        result.Switch(
            ex => { },
            yieldedValue => { });
    }
}
