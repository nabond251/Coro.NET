namespace Coro.NET.Tests
{
    public class CoroutineTests
    {
        [Fact]
        public async Task Greets()
        {
            string output = "";

            var co = Coroutine.Create(async (coroutine, args) =>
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

            var co = Coroutine.Create(async (coroutine, args) =>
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

            var co = Coroutine.Create(async (coroutine, args) =>
            {
                Assert.NotNull(args);
                var (a, b, c) = ((int, int, int))args;
                output = $"co {a} {b} {c}";
                return null;
            });

            var (status, _) = await co.ResumeAsync((1, 2, 3));
            Assert.Equal("co 1 2 3", output);
        }

        [Fact]
        public async Task ResumeReturnsYieldedValue()
        {
            var co = Coroutine.Create(async (coroutine, args) =>
            {
                Assert.NotNull(args);
                var (a, b) = ((int, int))args;
                return (a + b, a - b);
            });

            var (status, yieldedValue) = await co.ResumeAsync((20, 10));
            Assert.True(status);
            Assert.Equal((30, 10), yieldedValue);
        }

        [Fact]
        public async Task YieldReturnsResumeArgs()
        {
            string output = "";

            var co = Coroutine.Create(async (coroutine, args) =>
            {
                var yielded = await coroutine.YieldAsync();
                Assert.NotNull(yielded);
                var (a, b) = ((int, int))yielded;
                output = $"co {a} {b}";
                return null;
            });

            await co.ResumeAsync();
            await co.ResumeAsync((4, 5));
            Assert.Equal("co 4 5", output);
        }

        [Fact]
        public async Task ResumeGetsFinalReturn()
        {
            var co = Coroutine.Create(async (coroutine, args) =>
            {
                return (6, 7);
            });

            var (status, finalValue) = await co.ResumeAsync();
            Assert.True(status);
            Assert.Equal((6, 7), finalValue);
        }
    }
}
