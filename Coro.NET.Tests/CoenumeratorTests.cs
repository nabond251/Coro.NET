using System.Collections;

namespace Coro.NET.Tests
{
    public class CoenumeratorTests
    {
        [Fact]
        public void Greets()
        {
            string output = "";

            IEnumerator Greet(Coenumerator.Context context)
            {
                output = "hi";
                yield break;
            }

            var co = Coenumerator.Create(Greet);
            Assert.NotNull(co);

            var enumerator = co.GetEnumerator();
            Assert.NotNull(enumerator);

            var status = co.Resume();
            Assert.Equal("hi", output);
            Assert.False(status);
        }

        [Fact]
        public void Counts()
        {
            string output = "";

            IEnumerator Count(Coenumerator.Context context)
            {
                for (int i = 1; i <= 10; i++)
                {
                    output = $"co {i}";
                    yield return null;
                }
            }

            var co = Coenumerator.Create(Count);

            var status = co.Resume();
            Assert.Equal("co 1", output);

            Assert.True(status);

            co.Resume();
            Assert.Equal("co 2", output);
            co.Resume();
            Assert.Equal("co 3", output);
            co.Resume();
            Assert.Equal("co 4", output);
            co.Resume();
            Assert.Equal("co 5", output);
            co.Resume();
            Assert.Equal("co 6", output);
            co.Resume();
            Assert.Equal("co 7", output);
            co.Resume();
            Assert.Equal("co 8", output);
            co.Resume();
            Assert.Equal("co 9", output);
            co.Resume();
            Assert.Equal("co 10", output);
            output = "";
            co.Resume();
            Assert.Equal("", output);

            status = co.Resume();
            Assert.False(status);
        }

        [Fact]
        public void FirstResumePassesArgs()
        {
            string output = "";

            IEnumerator PassArgs(Coenumerator.Context context)
            {
                var (a, b, c) = (ValueTuple<int, int, int>)(context.Value ??
                    throw new ArgumentException("Invalid arguments"));
                output = $"co {a} {b} {c}";
                yield break;
            }

            var co = Coenumerator.Create(PassArgs);

            var status = co.Resume((1, 2, 3));
            Assert.Equal("co 1 2 3", output);
        }

        [Fact]
        public void ResumeReturnsYieldedValue()
        {
            static IEnumerator ReturnYielded(Coenumerator.Context context)
            {
                var (a, b) = (ValueTuple<int, int>)(context.Value ??
                    throw new ArgumentException("Invalid arguments"));
                yield return (a + b, a - b);
            }

            var co = Coenumerator.Create(ReturnYielded);
            var enumerator = co.GetEnumerator();

            var status = co.Resume((20, 10));
            var yieldedValue = enumerator.Current;
            Assert.True(status);
            Assert.Equal((30, 10), yieldedValue);
        }

        [Fact]
        public void YieldReturnsResumeArgs()
        {
            string output = "";

            IEnumerator ReturnResumed(Coenumerator.Context context)
            {
                yield return null;
                var (a, b) = (ValueTuple<int, int>)(context.Value ??
                    throw new ArgumentException("Invalid arguments"));
                output = $"co {a} {b}";
                yield break;
            }

            var co = Coenumerator.Create(ReturnResumed);

            co.Resume();
            co.Resume((4, 5));
            Assert.Equal("co 4 5", output);
        }

        [Fact]
        public void ResumeGetsFinalReturn()
        {
            static IEnumerator ReturnFinal(Coenumerator.Context context)
            {
                yield return (6, 7);
            }

            var co = Coenumerator.Create(ReturnFinal);
            var enumerator = co.GetEnumerator();

            var status = co.Resume();
            Assert.True(status);
            Assert.Equal((6, 7), enumerator.Current);
        }
    }
}
