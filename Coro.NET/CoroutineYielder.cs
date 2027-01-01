// <copyright file="CoroutineYielder.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

using System.Threading.Channels;

namespace Coro.NET;

/// <summary>
/// Dedicated <see cref="IYielder{TYield, TResume}"/> implementation extracted
/// from <see cref="Coroutine{TYield, TResume}"/>: the body sees this, never the
/// coroutine instance.
/// </summary>
/// <typeparam name="TYield">The type of values yielded by the coroutine.</typeparam>
/// <typeparam name="TResume">The type of values resumed into the coroutine.</typeparam>
/// <param name="yields">Channel carrying values yielded by the body.</param>
/// <param name="resumes">Channel carrying resume values supplied by the driver.</param>
/// <param name="cancellationToken">Token that cancels pending yield operations.</param>
public sealed class CoroutineYielder<TYield, TResume>(
    Channel<TYield> yields,
    Channel<TResume?> resumes,
    CancellationToken cancellationToken) : IYielder<TYield, TResume>
    where TYield : notnull
    where TResume : notnull
{
    /// <summary>
    /// Yields a value to the coroutine's driver and waits for the next resume value.
    /// </summary>
    /// <param name="value">The value to yield to the driver.</param>
    /// <returns>The next resume value supplied by the driver.</returns>
    public async Task<TResume?> YieldAsync(TYield value)
    {
        await yields.Writer.WriteAsync(value, cancellationToken);
        _ = await resumes.Reader.WaitToReadAsync(cancellationToken);
        return await resumes.Reader.ReadAsync(cancellationToken);
    }
}
