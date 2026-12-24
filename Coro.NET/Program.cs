using Coro.NET;
using System.Collections;

static IEnumerator Greeting()
{
    Console.WriteLine("hi");
    yield return null;
}

var co = Coenumerator.Create(Greeting).GetEnumerator();

Console.WriteLine(co);
Console.WriteLine(co.Current);

var status = co.MoveNext();
Console.WriteLine(status);
Console.WriteLine(co.Current);

status = co.MoveNext();
Console.WriteLine(status);
Console.WriteLine(co.Current);
