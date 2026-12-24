using System.Collections;

namespace Coro.NET;

public class Coenumerator : IEnumerable
{
    private readonly Func<Coenumerator, IEnumerator> body;
    private readonly IEnumerator enumerator;
    public int v1;
    public int v2;
    public int v3;

    private Coenumerator(Func<Coenumerator, IEnumerator> body)
    {
        this.body = body;
        this.enumerator = this.GetEnumerator();
    }

    public static Coenumerator Create(Func<Coenumerator, IEnumerator> body) => new(body);

    public IEnumerator GetEnumerator()
    {
        return this.body.Invoke(this);
    }

    public bool Resume(int v1, int v2, int v3)
    {
        this.v1 = v1;
        this.v2 = v2;
        this.v3 = v3;
        return this.enumerator.MoveNext();
    }
}
