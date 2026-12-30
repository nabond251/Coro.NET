using Funcky;

namespace Coro.NET.Tests
{
    public class CoroutineTests
    {
        [Fact]
        public async Task Greets()
        {
            string output = "";

            var (co, _) = await Coroutine<Unit, Unit>.CreateAsync(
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

            var (co, result) = await Coroutine<Unit, Unit>.CreateAsync(
                async (coroutine, args) =>
                {
                    for (int i = 1; i <= 10; i++)
                    {
                        output = $"co {i}";
                        await coroutine.YieldAsync(Unit.Value);
                    }
                },
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal("co 1", output);

            result.Switch(
                ex => Assert.Fail(),
                _ => { });

            await co.ResumeAsync();
            Assert.Equal("co 2", output);
            await co.ResumeAsync();
            Assert.Equal("co 3", output);
            await co.ResumeAsync();
            Assert.Equal("co 4", output);
            await co.ResumeAsync();
            Assert.Equal("co 5", output);
            await co.ResumeAsync();
            Assert.Equal("co 6", output);
            await co.ResumeAsync();
            Assert.Equal("co 7", output);
            await co.ResumeAsync();
            Assert.Equal("co 8", output);
            await co.ResumeAsync();
            Assert.Equal("co 9", output);
            await co.ResumeAsync();
            Assert.Equal("co 10", output);
            output = "";
            await co.ResumeAsync();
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

            var (co, _) = await Coroutine<Unit, (int, int, int)>.CreateAsync(
                async (coroutine, args) =>
                {
                    var (a, b, c) = args;
                    output = $"co {a} {b} {c}";
                },
                (1, 2, 3),
                TestContext.Current.CancellationToken);

            Assert.Equal("co 1 2 3", output);
        }

        [Fact]
        public async Task ResumeReturnsYieldedValue()
        {
            var (co, result) = await Coroutine<(int, int), (int, int)>.CreateAsync(
                async (coroutine, args) =>
                {
                    var (a, b) = args;
                    await coroutine.YieldAsync((a + b, a - b));
                },
                (20, 10),
                TestContext.Current.CancellationToken);

            result.Switch(
                ex => Assert.Fail(),
                yieldedValue => Assert.Equal((30, 10), yieldedValue));
        }

        [Fact]
        public async Task YieldReturnsResumeArgs()
        {
            string output = "";

            var (co, _) = await Coroutine<Unit, (int, int)>.CreateAsync(
                async (coroutine, args) =>
                {
                    var yielded = await coroutine.YieldAsync(Unit.Value);
                    var (a, b) = yielded;
                    output = $"co {a} {b}";
                },
                cancellationToken: TestContext.Current.CancellationToken);

            await co.ResumeAsync((4, 5));
            Assert.Equal("co 4 5", output);
        }

        [Fact]
        public async Task ResumeGetsFinalReturn()
        {
            var (co, result) = await Coroutine<(int, int), Unit>.CreateAsync(
                (coroutine, args) =>
                {
                    return (6, 7);
                },
                cancellationToken: TestContext.Current.CancellationToken);

            result.Switch(
                ex => Assert.Fail(),
                finalValue => { });
        }

        [Fact]
        public async Task CancelToken_WakesParkedCoroutine()
        {
            using var cts = new CancellationTokenSource();
            var observedCancellation = new TaskCompletionSource<bool>();

            var (co, yielded) = await Coroutine<Unit, Unit>.CreateAsync(
                async (coroutine, args) =>
                {
                    try
                    {
                        await coroutine.YieldAsync(Unit.Value);
                    }
                    catch (OperationCanceledException)
                    {
                        observedCancellation.TrySetResult(true);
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
        public async Task CompletionTask_CompletesWhenBodyFinishes()
        {
            var (co, _) = await Coroutine<Unit, Unit>.CreateAsync(
                async (coroutine, args) =>
                {
                    await coroutine.YieldAsync(Unit.Value);
                },
                Unit.Value,
                TestContext.Current.CancellationToken);

            Assert.False(co.CompletionTask.IsCompleted);

            await co.ResumeAsync();
            await co.CompletionTask;

            Assert.Equal(TaskStatus.RanToCompletion, co.CompletionTask.Status);
        }

        [Fact]
        public async Task CompletionTask_FaultsWhenBodyThrows()
        {
            var (co, _) = await Coroutine<Unit, Unit>.CreateAsync(
                async (coroutine, args) =>
                {
                    throw new InvalidOperationException("boom");
                },
                Unit.Value,
                TestContext.Current.CancellationToken);

            await Assert.ThrowsAsync<InvalidOperationException>(() => co.CompletionTask);
        }

        [Fact]
        public async Task CreateAsync_TaskBodyFault_BeforeFirstYield_ReturnsRealException()
        {
            var (co, result) = await Coroutine<Unit, Unit>.CreateAsync(
                async (coroutine, args) =>
                {
                    await Task.Yield();
                    throw new InvalidOperationException("boom");
                },
                Unit.Value,
                TestContext.Current.CancellationToken);

            result.Switch(
                ex => Assert.Equal("boom", ex.Message),
                _ => Assert.Fail("expected an error result"));
        }

        [Fact]
        public async Task CreateAsync_ActionBodyFault_BeforeFirstYield_ReturnsRealException()
        {
            Action<IYielder<Unit, Unit>, Unit> body =
                (coroutine, args) => throw new InvalidOperationException("boom");
            var (co, result) = await Coroutine<Unit, Unit>.CreateAsync(
                body,
                cancellationToken: TestContext.Current.CancellationToken);

            result.Switch(
                ex => Assert.Equal("boom", ex.Message),
                _ => Assert.Fail("expected an error result"));
        }

        [Fact]
        public async Task CreateAsync_FuncBodyFault_ReturnsRealException()
        {
            Func<IYielder<Unit, Unit>, Unit, Unit> body =
                (coroutine, args) => throw new InvalidOperationException("boom");
            var createTask = Coroutine<Unit, Unit>.CreateAsync(
                body,
                cancellationToken: TestContext.Current.CancellationToken);

            var completed = await Task.WhenAny(createTask, Task.Delay(2000, TestContext.Current.CancellationToken));
            Assert.Same(createTask, completed);

            var (_, result) = await createTask;
            result.Switch(
                ex => Assert.Equal("boom", ex.Message),
                _ => Assert.Fail("expected an error result"));
        }

        [Fact]
        public async Task ResumeAsync_AfterCompletion_ReturnsError()
        {
            var (co, result) = await Coroutine<Unit, Unit>.CreateAsync(
                async (coroutine, args) =>
                {
                    await coroutine.YieldAsync(Unit.Value);
                },
                Unit.Value,
                TestContext.Current.CancellationToken);

            var resumed = await co.ResumeAsync(Unit.Value);
            resumed.Switch(
                ex => Assert.IsType<InvalidOperationException>(ex),
                _ => Assert.Fail("expected an error result"));
        }
    }
}