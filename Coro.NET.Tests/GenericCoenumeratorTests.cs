namespace Coro.NET.Tests
{
    public class GenericCoenumeratorTests
    {
        [Fact]
        public void Greets()
        {
            string output = "";

            IEnumerator<object> Greet(Coenumerator<object, object>.Context context)
            {
                output = "hi";
                yield break;
            }

            var co = Coenumerator<object, object>.Create(Greet);
            Assert.NotNull(co);

            var enumerator = co.GetEnumerator();
            Assert.NotNull(enumerator);

            var (status, _) = co.Resume();
            Assert.Equal("hi", output);
            Assert.False(status);
        }

        [Fact]
        public void Counts()
        {
            string output = "";

            IEnumerator<object?> Count(Coenumerator<object?, object>.Context context)
            {
                for (int i = 1; i <= 10; i++)
                {
                    output = $"co {i}";
                    yield return null;
                }
            }

            var co = Coenumerator<object?, object>.Create(Count);

            var (status, _) = co.Resume();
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

            (status, _) = co.Resume();
            Assert.False(status);
        }

        [Fact]
        public void FirstResumePassesArgs()
        {
            string output = "";

            IEnumerator<object> PassArgs(Coenumerator<object, ValueTuple<int, int, int>>.Context context)
            {
                var (a, b, c) = context.Value;
                output = $"co {a} {b} {c}";
                yield break;
            }

            var co = Coenumerator<object, ValueTuple<int, int, int>>.Create(PassArgs);

            var status = co.Resume((1, 2, 3));
            Assert.Equal("co 1 2 3", output);
        }

        [Fact]
        public void ResumeReturnsYieldedValue()
        {
            static IEnumerator<ValueTuple<int, int>> ReturnYielded(Coenumerator<ValueTuple<int, int>, ValueTuple<int, int>>.Context context)
            {
                var (a, b) = context.Value;
                yield return (a + b, a - b);
            }

            var co = Coenumerator<ValueTuple<int, int>, ValueTuple<int, int>>.Create(ReturnYielded);

            var (status, yieldedValue) = co.Resume((20, 10));
            Assert.True(status);
            Assert.Equal((30, 10), yieldedValue);
        }

        [Fact]
        public void YieldReturnsResumeArgs()
        {
            string output = "";

            IEnumerator<object?> ReturnResumed(Coenumerator<object?, ValueTuple<int, int>>.Context context)
            {
                yield return null;
                var (a, b) = context.Value;
                output = $"co {a} {b}";
                yield break;
            }

            var co = Coenumerator<object?, ValueTuple<int, int>>.Create(ReturnResumed);

            co.Resume();
            co.Resume((4, 5));
            Assert.Equal("co 4 5", output);
        }

        [Fact]
        public void ResumeGetsFinalReturn()
        {
            static IEnumerator<ValueTuple<int, int>> ReturnFinal(Coenumerator<ValueTuple<int, int>, object>.Context context)
            {
                yield return (6, 7);
            }

            var co = Coenumerator<ValueTuple<int, int>, object>.Create(ReturnFinal);

            var (status, finalValue) = co.Resume();
            Assert.True(status);
            Assert.Equal((6, 7), finalValue);
        }
    }
}
