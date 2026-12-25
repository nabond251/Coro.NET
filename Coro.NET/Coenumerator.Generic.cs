using System.Collections;

namespace Coro.NET;

public class Coenumerator<TYield, TResume> : IEnumerable
{
    private readonly Func<Context, IEnumerator> body;
    private IEnumerator? enumerator;

    public Context Args { get; }

    private Coenumerator(
        Context args,
        Func<Context, IEnumerator> body)
    {
        this.Args = args;
        this.body = body;
    }

    public static Coenumerator<TYield, TResume> Create(
        Func<Context, IEnumerator> body)
    {
        return new(new Context(), body);
    }

    public IEnumerator GetEnumerator()
    {
        this.enumerator = null;
        return this.GetBuiltEnumerator();
    }

    private IEnumerator GetBuiltEnumerator()
    {
        this.enumerator ??= this.body.Invoke(this.Args);
        return this.enumerator;
    }

    public (bool, object?) Resume(object? args = null)
    {
        this.Args.Value = args;
        var status = this.GetBuiltEnumerator().MoveNext();
        return (status, this.enumerator?.Current);
    }

    public class Context
    {
        public object? Value { get; set; }

        public T GetValue<T>()
        {
            if (this.Value is not T value)
            {
                throw new InvalidCastException(
                    $"Cannot cast {this.Value?.GetType()} to {typeof(T)}");
            }

            return value;
        }
    }
}
