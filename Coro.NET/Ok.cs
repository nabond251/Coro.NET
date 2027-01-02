// <copyright file="Ok.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET;

/// <summary>
/// Success case of <see cref="Result{T}"/> — carries a yielded value.
/// </summary>
/// <typeparam name="T">The type of the yielded value.</typeparam>
/// <param name="Value">The yielded value.</param>
public record class Ok<T>(T Value);
