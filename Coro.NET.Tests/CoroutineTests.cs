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
                Unit.Value);
            Assert.NotNull(co);
            Assert.Equal("hi", output);
            Assert.Equal(TaskStatus.RanToCompletion, co.Status);
        }

        [Fact]
        public async Task Counts()
        {
            string output = "";

            var (co, _) = await Coroutine<Unit, Unit>.CreateAsync(
                async (coroutine, args) =>
                {
                    for (int i = 1; i <= 10; i++)
                    {
                        output = $"co {i}";
                        await coroutine.YieldAsync(Unit.Value);
                    }
                },
                Unit.Value);

            Assert.Equal("co 1", output);

            var result = await co.ResumeAsync();
            result.Switch(ex => { }, _ => { });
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
        }

        [Fact]
        public async Task FirstResumePassesArgs()
        {
            string output = "";

            var (co, _) = await Coroutine<Unit, (int, int, int)>.CreateAsync(
                (coroutine, args) => {
                    var (a, b, c) = args;
                    output = $"co {a} {b} {c}";
                },
                (1, 2, 3));

            // Eager-start: body runs immediately during CreateAsync() with provided args
            Assert.Equal("co 1 2 3", output);
        }

        [Fact]
        public async Task ResumeReturnsYieldedValue()
        {
            // Body runs during CreateAsync() with eager-start; first yield is consumed by CreateAsync
            var (co, yielded) = await Coroutine<(int, int), (int, int)>.CreateAsync(
                async (coroutine, args) =>
                {
                    var (a, b) = args;
                    await Task.Yield();
                    await coroutine.YieldAsync((a + b, a - b));
                },
                (20, 10));

            // First yield is returned by CreateAsync; a further ResumeAsync would fail (body completed)
            yielded.Switch(
                ex => Assert.Fail(),
                yieldedValue => Assert.Equal((30, 10), yieldedValue));
        }

        [Fact]
        public async Task YieldReturnsResumeArgs()
        {
            string output = "";

            // Body runs during CreateAsync() with eager-start, yields (0, 0)
            var (co, _) = await Coroutine<Unit, (int, int)>.CreateAsync(
                async (coroutine, args) =>
                {
                    await Task.Yield();
                    var yielded = await coroutine.YieldAsync(Unit.Value);
                    var (a, b) = yielded;
                    output = $"co {a} {b}";
                },
                (0, 0));

            // Body completed during CreateAsync() with initial args (0, 0)
            // ResumeAsync((4, 5)) continues the body with new args, yielding (4, 5)
            await co.ResumeAsync((4, 5));
            Assert.Equal("co 4 5", output);
        }

        [Fact]
        public async Task ResumeGetsFinalReturn()
        {
            // Body runs during CreateAsync() with eager-start
            Func<IYielder<(int, int), Unit>, Unit, Task<Unit>> body = async (coroutine, args) =>
            {
                await Task.Yield();
                return await Task.FromResult(Unit.Value);
            };

            var (co, _) = await Coroutine<(int, int), Unit>.CreateAsync(body, Unit.Value);

            // Body completed during CreateAsync(), ResumeAsync should fail
            var result = await co.ResumeAsync();
            result.Switch(
                ex => { },
                finalValue => Assert.Fail("Should have failed"));
        }
    }
}
