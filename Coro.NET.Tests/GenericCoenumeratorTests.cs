namespace Coro.NET.Tests
{
    public class GenericCoenumeratorTests
    {
        [Fact]
        public void Greets()
        {
            string output = "";

            IEnumerator<object> Greet()
            {
                output = "hi";
                yield break;
            }

            var co = new Coenumerator<object, object>(new Func<IEnumerator<object>>(() => Greet()));
            Assert.NotNull(co);

            var (status, _) = co.MoveNext();
            Assert.Equal("hi", output);
            Assert.False(status);
        }

        [Fact]
        public void Counts()
        {
            string output = "";

            IEnumerator<object?> Count()
            {
                for (int i = 1; i <= 10; i++)
                {
                    output = $"co {i}";
                    yield return null;
                }
            }

            var co = new Coenumerator<object?, object?>(new Func<IEnumerator<object?>>(() => Count()));

            var (status, _) = co.MoveNext();
            Assert.Equal("co 1", output);

            Assert.True(status);

            co.MoveNext();
            Assert.Equal("co 2", output);
            co.MoveNext();
            Assert.Equal("co 3", output);
            co.MoveNext();
            Assert.Equal("co 4", output);
            co.MoveNext();
            Assert.Equal("co 5", output);
            co.MoveNext();
            Assert.Equal("co 6", output);
            co.MoveNext();
            Assert.Equal("co 7", output);
            co.MoveNext();
            Assert.Equal("co 8", output);
            co.MoveNext();
            Assert.Equal("co 9", output);
            co.MoveNext();
            Assert.Equal("co 10", output);
            output = "";
            co.MoveNext();
            Assert.Equal("", output);

            var (status2, _) = co.MoveNext();
            Assert.False(status2);
        }
    }
}
