using System.Collections;

namespace Coro.NET;

public class Coenumerator : IEnumerable
{
    private readonly Func<IEnumerator> body;

    private Coenumerator(Func<IEnumerator> body)
    {
        this.body = body;
    }

    public static Coenumerator Create(Func<IEnumerator> body) => new(body);

    public IEnumerator GetEnumerator()
    {
        return body.Invoke();
    }
}
