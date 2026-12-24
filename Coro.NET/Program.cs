using Coro.NET;

var co = new Coenumerator().GetEnumerator();
Console.WriteLine(co);
Console.WriteLine(co.Current);

var status = co.MoveNext();
Console.WriteLine(status);
Console.WriteLine(co.Current);

status = co.MoveNext();
Console.WriteLine(status);
Console.WriteLine(co.Current);
