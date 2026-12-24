using Coro.NET;
using System.Collections;

static IEnumerator Count()
{
    for (int i = 1; i <= 10; i++)
    {
        Console.WriteLine($"co {i}");
        yield return null;
    }
}

var co = Coenumerator.Create(Count).GetEnumerator();

var status = co.MoveNext();
Console.WriteLine(status);

status = co.MoveNext();
status = co.MoveNext();
status = co.MoveNext();
status = co.MoveNext();
status = co.MoveNext();
status = co.MoveNext();
status = co.MoveNext();
status = co.MoveNext();
status = co.MoveNext();
status = co.MoveNext();
Console.WriteLine(status);
