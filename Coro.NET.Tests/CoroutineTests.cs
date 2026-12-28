namespace Coro.NET.Tests
{
    public class CoroutineTests
    {
        [Fact]
        public async Task Greets()
        {
            string output = "";

            var co = Coroutine<object?, object?>.Create(async (coroutine, args) =>
            {
                output = "hi";
                return null;
            });
            Assert.NotNull(co);
            Assert.Null(co.Status);

            var (status, _) = await co.ResumeAsync();
            Assert.Equal("hi", output);
            Assert.Equal(TaskStatus.RanToCompletion, co.Status);
        }

        [Fact]
        public async Task Counts()
        {
            string output = "";

            var co = Coroutine<object?, object?>.Create(async (coroutine, args) =>
            {
                for (int i = 1; i <= 10; i++)
                {
                    output = $"co {i}";
                    await coroutine.YieldAsync();
                }
                return null;
            });

            var (status, _) = await co.ResumeAsync();
            Assert.Equal("co 1", output);

            Assert.True(status);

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

            (status, _) = await co.ResumeAsync();
            Assert.False(status);
        }

        [Fact]
        public async Task FirstResumePassesArgs()
        {
            string output = "";

            var co = Coroutine<object?, (int, int, int)>.Create(async (coroutine, args) =>
            {
                var (a, b, c) = args;
                output = $"co {a} {b} {c}";
                return null;
            });

            var (status, _) = await co.ResumeAsync((1, 2, 3));
            Assert.Equal("co 1 2 3", output);
        }

        [Fact]
        public async Task ResumeReturnsYieldedValue()
        {
            var co = Coroutine<(int, int), (int, int)>.Create(async (coroutine, args) =>
            {
                var (a, b) = args;
                await coroutine.YieldAsync((a + b, a - b));
                return default;
            });

            var (status, yieldedValue) = await co.ResumeAsync((20, 10));
            Assert.True(status);
            Assert.Equal((30, 10), yieldedValue);
        }

        [Fact]
        public async Task YieldReturnsResumeArgs()
        {
            string output = "";

            var co = Coroutine<(int, int), (int, int)>.Create(async (coroutine, args) =>
            {
                var yielded = await coroutine.YieldAsync();
                var (a, b) = yielded;
                output = $"co {a} {b}";
                return default;
            });

            await co.ResumeAsync();
            await co.ResumeAsync((4, 5));
            Assert.Equal("co 4 5", output);
        }

        [Fact]
        public async Task ResumeGetsFinalReturn()
        {
            var co = Coroutine<(int, int), object>.Create(async (coroutine, args) =>
            {
                return (6, 7);
            });

            var (status, finalValue) = await co.ResumeAsync();
            Assert.True(status);
            Assert.Equal((6, 7), finalValue);
        }
    }
}
