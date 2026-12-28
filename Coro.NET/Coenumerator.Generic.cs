using System.Collections;

namespace Coro.NET;

public class Coenumerator<TYield, TResume> : IEnumerable<TYield>
{
    private readonly Func<IEnumerator<TYield>> body;
    private IEnumerator<TYield>? enumerator;

    public Coenumerator(Func<IEnumerator<TYield>> body)
    {
        this.body = body;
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
        this.enumerator ??= this.body();
        return this.enumerator;
    }

    /// <summary>
    /// Advances the enumerator to the next element.
    /// Returns true if the enumerator was successfully advanced, false if the enumerator has no more elements.
    /// </summary>
    /// <returns>A tuple of (status, value) where status indicates if MoveNext succeeded.</returns>
    public (bool status, TYield? value) MoveNext()
    {
        var enumerator = this.GetBuiltEnumerator();
        var status = enumerator.MoveNext();
        return (status, status ? enumerator.Current : default);
    }
}
