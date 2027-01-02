// <copyright file="Result.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET;

/// <summary>
/// Outcome of a coroutine handshake or resume: a yielded value, or a fault.
/// </summary>
/// <typeparam name="T">The type of the yielded value carried by the success case.</typeparam>
public readonly union Result<T>(Ok<T>, Error);
