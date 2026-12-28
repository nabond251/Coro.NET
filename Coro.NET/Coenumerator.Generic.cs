using System.Collections;

namespace Coro.NET;

public class Coenumerator<TYield, TResume> : IEnumerable<TYield>
{
    private readonly Func<Context, IEnumerator<TYield>> body;
    private IEnumerator<TYield>? enumerator;

    public Context Args { get; }

    private Coenumerator(
        Context args,
        Func<Context, IEnumerator<TYield>> body)
    {
        this.Args = args;
        this.body = body;
    }

    public static Coenumerator<TYield, TResume> Create(
        Func<Context, IEnumerator<TYield>> body)
    {
        return new(new Context(), body);
    }

    public IEnumerator<TYield> GetEnumerator()
    {
        this.enumerator = null;
        return this.GetBuiltEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return this.GetEnumerator();
    }

    private IEnumerator<TYield> GetBuiltEnumerator()
    {
        this.enumerator ??= this.body.Invoke(this.Args);
        return this.enumerator;
    }

    public (bool, TYield?) Resume(TResume? args = default)
    {
        this.Args.Value = args;
        var enumerator = this.GetBuiltEnumerator();
        var status = enumerator.MoveNext();
        return (status, status ? enumerator.Current : default);
    }

    public class Context
    {
        public TResume? Value { get; set; }
    }
}
