// <copyright file="Error.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

using System.Diagnostics.CodeAnalysis;

namespace Coro.NET;

/// <summary>
/// Error case of <see cref="Result{T}"/> — carries the fault.
/// </summary>
/// <param name="Exception">The exception that faulted the coroutine.</param>
[SuppressMessage("Microsoft.Naming", "CA1716", Justification = "F# discriminated unions conventionally name the failure case Error; kept for cross-language familiarity.")]
public record class Error(Exception Exception);
