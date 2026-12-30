// <copyright file="IYielder.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET;

/// <summary>
/// Defines the yield side of a coroutine: the body yields values to its
/// driver and awaits the next resume value.
/// </summary>
/// <typeparam name="TYield">The type of values yielded by the coroutine.</typeparam>
/// <typeparam name="TResume">The type of values resumed into the coroutine.</typeparam>
public interface IYielder<TYield, TResume>
{
    /// <summary>
    /// Yields a value to the coroutine's driver and waits for the next resume value.
    /// </summary>
    /// <param name="value">The value to yield to the driver.</param>
    /// <returns>The next resume value supplied by the driver.</returns>
    Task<TResume?> YieldAsync(TYield value);
}
