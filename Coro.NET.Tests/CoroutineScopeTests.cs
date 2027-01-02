// <copyright file="CoroutineScopeTests.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Tests;

/// <summary>
/// Tests for <see cref="CoroutineScope"/>: single and concurrent body execution,
/// child launch and registration, cancellation and close semantics, fault
/// propagation, and timeout behavior.
/// </summary>
public class CoroutineScopeTests
{
    /// <summary>
    /// <c>RunAsync</c> drives a single body to completion and surfaces its yielded
    /// value through the result.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task RunAsyncCompletesSuccessfully()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        var result = await scope.RunAsync<Unit, Unit>(static async (coroutine, args) =>
        {
            _ = await coroutine.YieldAsync(Unit.Value);
            return Unit.Value;
        });

        var success = result switch
        {
            Error => false,
            Ok<Unit> => true,
        };
        Assert.True(success);
    }

    /// <summary>
    /// A scope running a yielding body can be torn down with <c>CancelAllAsync</c>
    /// without faulting the driver.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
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

        Assert.True(scope.CancellationToken.IsCancellationRequested);
    }

    /// <summary>
    /// <c>RunWithTimeoutAsync</c> tolerates a body that outlasts its timeout,
    /// surfacing either a value or an error result without crashing.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task RunWithTimeoutAsyncDoesNotCrash()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        var bodyStarted = false;

        var result = await scope.RunWithTimeoutAsync<Unit, Unit>(
            async (coroutine, args) =>
            {
                bodyStarted = true;

                // Yield first, then block
                _ = await coroutine.YieldAsync(Unit.Value);
                await Task.Delay(100, TestContext.Current.CancellationToken);
                return Unit.Value;
            },
            TimeSpan.FromMilliseconds(50));

        // Just verify it doesn't crash - either success or timeout is fine
        switch (result)
        {
            case Error:
                break;
            case Ok<Unit>:
                break;
        }

        Assert.True(bodyStarted);
    }

    /// <summary>
    /// A launched child with a single yield runs to completion under the scope:
    /// Launch returns the handle and first yield, and the caller drives the
    /// handshake with ResumeAsync.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task LaunchChildRunsToCompletionSingleYield()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        var (coroutine, result) = await scope.Launch<Unit, Unit>(
            static async (coroutine, args) =>
            {
                _ = await coroutine.YieldAsync(Unit.Value);
                return Unit.Value;
            },
            Unit.Value,
            TestContext.Current.CancellationToken);

        switch (result)
        {
            case Error:
                Assert.Fail();
                break;
            case Ok<Unit>:
                break;
        }

        // Caller-driven handshake: each ResumeAsync unblocks one YieldAsync;
        // the loop ends when the body leaves the running states.
        while (coroutine.Status is TaskStatus.WaitingForActivation or TaskStatus.WaitingToRun or TaskStatus.Running)
        {
            _ = await coroutine.ResumeAsync();
        }

        Assert.Equal(TaskStatus.RanToCompletion, coroutine.Status);
    }

    /// <summary>
    /// A launched child with multiple yields is driven through each yield and
    /// completes.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task LaunchChildRunsToCompletionMultiYield()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        var yieldCount = 0;

        var (coroutine, _) = await scope.Launch<Unit, Unit>(
            async (coroutine, args) =>
            {
                _ = await coroutine.YieldAsync(Unit.Value);
                yieldCount++;
                _ = await coroutine.YieldAsync(Unit.Value);
                yieldCount++;
                return Unit.Value;
            },
            Unit.Value,
            TestContext.Current.CancellationToken);

        while (coroutine.Status is TaskStatus.WaitingForActivation or TaskStatus.WaitingToRun or TaskStatus.Running)
        {
            _ = await coroutine.ResumeAsync();
        }

        Assert.Equal(TaskStatus.RanToCompletion, coroutine.Status);
        Assert.Equal(2, yieldCount);
    }

    /// <summary>
    /// Launching a child registers its completion task in the scope's <c>Children</c> collection.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task LaunchRegistersChildInChildren()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        Assert.Empty(scope.Children);

        var (coroutine, _) = await scope.Launch<Unit, Unit>(
            static async (coroutine, args) =>
            {
                _ = await coroutine.YieldAsync(Unit.Value);
                return Unit.Value;
            },
            Unit.Value,
            TestContext.Current.CancellationToken);

        var onlyChild = Assert.Single(scope.Children);
        Assert.Same(coroutine.CompletionTask, onlyChild);
    }

    /// <summary>
    /// <c>CancelAllAsync</c> cancels a running child, which observes the
    /// cancellation at its next yield point and ends in the <c>Canceled</c> state.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task CancelAllCancelsChildAtNextYield()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        // Slow work between yields: the driver can't race past the delays, so the
        // cancel lands while the child is mid-work and is observed at its next
        // yield point (the only place Coroutine observes cancellation).
        var (coroutine, _) = await scope.Launch<Unit, Unit>(
            static async (coroutine, args) =>
            {
                for (var i = 0; i < 100; i++)
                {
                    await Task.Delay(50, TestContext.Current.CancellationToken);
                    _ = await coroutine.YieldAsync(Unit.Value);
                }

                return Unit.Value;
            },
            Unit.Value,
            TestContext.Current.CancellationToken);

        // The caller drives the handshake from a concurrent task so the cancel
        // can land while the body is still yielding.
        async Task DriveAsync()
        {
            while (coroutine.Status is TaskStatus.WaitingForActivation or TaskStatus.WaitingToRun or TaskStatus.Running)
            {
                _ = await coroutine.ResumeAsync();
            }
        }

        var driveTask = DriveAsync();

        await Task.Delay(50, TestContext.Current.CancellationToken); // let the child start working

        await scope.CancelAllAsync();

        var completed = await Task.WhenAny(driveTask, Task.Delay(5000, TestContext.Current.CancellationToken));
        Assert.Same(driveTask, completed);
        await driveTask;
        Assert.Equal(TaskStatus.Canceled, coroutine.Status);
    }

    /// <summary>
    /// <c>CloseAsync</c> cancels running children, joins them, and leaves the
    /// scope's <c>Children</c> empty.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task CloseAsyncCancelsRunningChildAndJoins()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        // No driver needed: the body is parked at its first YieldAsync resumes-read
        // by the time Launch returns, so CloseAsync's cancel is what ends it.
        var (coroutine, _) = await scope.Launch<Unit, Unit>(
            static async (coroutine, args) =>
            {
                for (var i = 0; i < 100; i++)
                {
                    await Task.Delay(50, TestContext.Current.CancellationToken);
                    _ = await coroutine.YieldAsync(Unit.Value);
                }

                return Unit.Value;
            },
            Unit.Value,
            TestContext.Current.CancellationToken);

        await Task.Delay(50, TestContext.Current.CancellationToken); // let the child start working

        await scope.CloseAsync();

        Assert.Equal(TaskStatus.Canceled, coroutine.Status);
        Assert.Empty(scope.Children);
    }

    /// <summary>
    /// A second <c>CloseAsync</c> call on a closed scope returns immediately
    /// without faulting.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task CloseAsyncSecondCallIsNoOp()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        await scope.CloseAsync();

        var secondClose = scope.CloseAsync(); // Should return immediately, no exception
        await secondClose;

        Assert.Equal(TaskStatus.RanToCompletion, secondClose.Status);
    }

    /// <summary>
    /// When a child faults, the scope cancels its siblings so they observe the
    /// cancellation.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task ChildFaultCancelsScopeSiblingsStop()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);
        var siblingWasCancelled = false;

        // Launch never throws for a faulted body: it returns (handle, Error) and
        // the fault observer cancels the scope, so the tuple is discarded here.
        _ = scope.Launch<Unit, Unit>(
            (coroutine, args) =>
            {
                throw new InvalidOperationException("boom");
            },
            Unit.Value,
            TestContext.Current.CancellationToken);

        _ = scope.Launch<Unit, Unit>(
            async (coroutine, args) =>
            {
                try
                {
                    // Loop with a short delay so the sibling is still alive when the
                    // fault propagates; the observer's scope cancel ends it at its
                    // next yield point.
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
            },
            Unit.Value,
            TestContext.Current.CancellationToken);

        // Wait for the fault observer to cancel the scope and the sibling to
        // observe the cancellation at its next yield point.
        await Task.Delay(500, TestContext.Current.CancellationToken);
        await Task.Delay(50, TestContext.Current.CancellationToken); // Let cancellation propagate

        Assert.True(siblingWasCancelled);
    }

    /// <summary>
    /// <c>CloseAsync</c> rethrows the first child fault rather than swallowing it.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task CloseAsyncRethrowsFirstFault()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        _ = scope.Launch<Unit, Unit>(
            (coroutine, args) =>
            {
                throw new InvalidOperationException("boom");
            },
            Unit.Value,
            TestContext.Current.CancellationToken);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(scope.CloseAsync);
    }

    /// <summary>
    /// Disposing the scope performs the same teardown as <c>CloseAsync</c>,
    /// leaving <c>Children</c> empty.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
    [Fact]
    public async Task DisposeAsyncCallsCloseAsync()
    {
        var scope = CoroutineScope.Create(TestContext.Current.CancellationToken);

        var (coroutine, _) = await scope.Launch<Unit, Unit>(
            static async (coroutine, args) =>
            {
                _ = await coroutine.YieldAsync(Unit.Value);
                return Unit.Value;
            },
            Unit.Value,
            TestContext.Current.CancellationToken);

        // Drive the body to completion, then tear the scope down.
        _ = await coroutine.ResumeAsync();
        await coroutine.CompletionTask;

        await scope.DisposeAsync();

        Assert.Empty(scope.Children);
    }

    /// <summary>
    /// <c>RunAsync</c> on a cancelled scope surfaces an
    /// <c>OperationCanceledException</c> error result.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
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

        switch (result)
        {
            case Error error:
                _ = Assert.IsType<OperationCanceledException>(error.Exception, exactMatch: false);
                break;
            case Ok<Unit>:
                Assert.Fail("expected an error result");
                break;
        }
    }

    /// <summary>
    /// <c>RunScopedAsync</c> on a cancelled scope surfaces an
    /// <c>OperationCanceledException</c> error result.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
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

        switch (result)
        {
            case Error error:
                _ = Assert.IsType<OperationCanceledException>(error.Exception, exactMatch: false);
                break;
            case Ok<Unit>:
                Assert.Fail("expected an error result");
                break;
        }
    }

    /// <summary>
    /// <c>RunAllAsync</c> drives multiple bodies concurrently; two 150 ms bodies
    /// finish well under their sequential total.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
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

        switch (result)
        {
            case Error:
                Assert.Fail();
                break;
            case Ok<List<Result<Unit>>>:
                Assert.True(sw.ElapsedMilliseconds < 250, $"sequential: {sw.ElapsedMilliseconds}ms");
                break;
        }
    }

    /// <summary>
    /// A body that parks beyond the timeout is cancelled, and
    /// <c>RunWithTimeoutAsync</c> surfaces an <c>OperationCanceledException</c>
    /// error result.
    /// </summary>
    /// <returns>A task that completes when the test method finishes.</returns>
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
        var error = result switch
        {
            Error e => e,
            Ok<Unit> => null,
        };
        Assert.NotNull(error);
        _ = Assert.IsType<OperationCanceledException>(error.Exception, exactMatch: false);
    }
}
