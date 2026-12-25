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

            var status = co.Resume(null!);
            Assert.Equal("hi", output);
            Assert.False(status);
        }
    }
}
