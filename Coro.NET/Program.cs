// <copyright file="Program.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

using Coro.NET;

var (_, yielded) = await Coroutine<(int, int), (object?, object?)>.CreateAsync(static (coroutine, args) =>
{
    return Task.FromResult((6, 7));
});
Console.WriteLine(yielded);
