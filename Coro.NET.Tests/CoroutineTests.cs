using Funcky;

namespace Coro.NET.Tests
{
    public class CoroutineTests
    {
        [Fact]
        public async Task Greets()
        {
            string output = "";

            var co = Coroutine<Unit, Unit>.Create(async (coroutine, args) =>
            {
                output = "hi";
            });
            Assert.NotNull(co);
            Assert.Null(co.Status);

            await co.ResumeAsync();
            Assert.Equal("hi", output);
            Assert.Equal(TaskStatus.RanToCompletion, co.Status);
        }

        [Fact]
        public async Task Counts()
        {
            string output = "";

            var co = Coroutine<Unit, Unit>.Create(async (coroutine, args) =>
            {
                for (int i = 1; i <= 10; i++)
                {
                    output = $"co {i}";
                    await coroutine.YieldAsync(Unit.Value);
                }
            });

            var result = await co.ResumeAsync();

            result.Switch(
                ex => Assert.Fail(),
                _ => Assert.Equal("co 1", output));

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

            var co = Coroutine<Unit, (int, int, int)>.Create(async (coroutine, args) =>
            {
                var (a, b, c) = args;
                output = $"co {a} {b} {c}";
            });

            var result = await co.ResumeAsync((1, 2, 3));
            Assert.Equal("co 1 2 3", output);
        }

        [Fact]
        public async Task ResumeReturnsYieldedValue()
        {
            var co = Coroutine<(int, int), (int, int)>.Create(async (coroutine, args) =>
            {
                var (a, b) = args;
                await coroutine.YieldAsync((a + b, a - b));
            });

            var result = await co.ResumeAsync((20, 10));
            result.Switch(
                ex => Assert.Fail(),
                yieldedValue => Assert.Equal((30, 10), yieldedValue));
        }

        [Fact]
        public async Task YieldReturnsResumeArgs()
        {
            string output = "";

            var co = Coroutine<Unit, (int, int)>.Create(async (coroutine, args) =>
            {
                var yielded = await coroutine.YieldAsync(Unit.Value);
                var (a, b) = yielded;
                output = $"co {a} {b}";
            });

            await co.ResumeAsync();
            await co.ResumeAsync((4, 5));
            Assert.Equal("co 4 5", output);
        }

        [Fact]
        public async Task ResumeGetsFinalReturn()
        {
            var co = Coroutine<(int, int), Unit>.Create(async (coroutine, args) =>
            {
                return (6, 7);
            });

            var result = await co.ResumeAsync();
            result.Switch(
                ex => Assert.Fail(),
                finalValue => { });
        }
    }
}
