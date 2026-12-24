using System.Collections;

namespace Coro.NET;

public class Coenumerator<T1, T2, T3> : IEnumerable
{
    private readonly Func<Args<T1, T2, T3>, IEnumerator> body;
    private readonly IEnumerator enumerator;

    public Args<T1, T2, T3> Args { get; }

    private Coenumerator(
        Args<T1, T2, T3> args,
        Func<Args<T1, T2, T3>, IEnumerator> body)
    {
        this.Args = args;
        this.body = body;
        this.enumerator = this.GetEnumerator();
    }

    public static Coenumerator<T1, T2, T3> Create(
        Func<Args<T1, T2, T3>, IEnumerator> body)
    {
        return new(new Args<T1, T2, T3>
        {
            Item1 = default!,
            Item2 = default!,
            Item3 = default!,
        }, body);
    }

    public IEnumerator GetEnumerator()
    {
        return this.body.Invoke(this.Args);
    }

    public bool Resume(T1 v1, T2 v2, T3 v3)
    {
        this.Args.Item1 = v1;
        this.Args.Item2 = v2;
        this.Args.Item3 = v3;

        return this.enumerator.MoveNext();
    }
}

public class Args<T1, T2, T3>
{
    public required T1 Item1 { get; set; }
    public required T2 Item2 { get; set; }
    public required T3 Item3 { get; set; }
}
