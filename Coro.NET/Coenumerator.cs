using System.Collections;

namespace Coro.NET;

public class Coenumerator : IEnumerable
{
    public IEnumerator GetEnumerator()
    {
        Console.WriteLine("hi");
        yield return null;
    }
}
