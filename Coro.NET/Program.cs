// <copyright file="Program.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

using Coro.NET;

var (_, yielded) = await Coroutine.CreateAsync<(int, int), (object?, object?)>(static (coroutine, args) =>
{
    return Task.FromResult((6, 7));
});
Console.WriteLine(yielded);
