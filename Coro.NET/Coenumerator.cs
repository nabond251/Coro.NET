using System.Collections;

namespace Coro.NET;

public class Coenumerator<TArgs> : IEnumerable
{
    private readonly Func<Context, IEnumerator> body;
    private readonly IEnumerator enumerator;

    public Context Args { get; }

    private Coenumerator(
        Context args,
        Func<Context, IEnumerator> body)
    {
        this.Args = args;
        this.body = body;
        this.enumerator = this.GetEnumerator();
    }

    public static Coenumerator<TArgs> Create(
        Func<Context, IEnumerator> body)
    {
        return new(new Context(), body);
    }

    public IEnumerator GetEnumerator()
    {
        return this.body.Invoke(this.Args);
    }

    public bool Resume(TArgs args)
    {
        this.Args.Value = args;
        return this.enumerator.MoveNext();
    }

    public class Context
    {
        public TArgs Value { get; set; } = default!;
    }
}
