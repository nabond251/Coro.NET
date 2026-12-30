// <copyright file="IResumable.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

using Funcky.Monads;

namespace Coro.NET;

/// <summary>
/// Defines the resume side of a coroutine: the driver resumes the body and
/// observes its completion.
/// </summary>
/// <typeparam name="TYield">The type of values yielded by the coroutine.</typeparam>
/// <typeparam name="TResume">The type of values resumed into the coroutine.</typeparam>
public interface IResumable<TYield, TResume>
    where TYield : notnull
{
    /// <summary>
    /// Gets the current status of the coroutine's underlying task.
    /// </summary>
    TaskStatus Status { get; }

    /// <summary>
    /// Gets the task that observes the coroutine body: completes when the body
    /// finishes, faults with the body's exception if it throws, or cancels if its
    /// cancellation token fires.
    /// </summary>
    Task CompletionTask { get; }

    /// <summary>
    /// Resumes the coroutine with a value and waits for the next yielded value.
    /// </summary>
    /// <param name="value">The resume value passed into the coroutine body.</param>
    /// <returns>The next yielded value, or an error if the coroutine completed.</returns>
    Task<Result<TYield>> ResumeAsync(TResume? value = default);
}
