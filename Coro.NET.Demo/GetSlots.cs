// <copyright file="GetSlots.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Demo;

/// <summary>
/// An effect that retrieves the seating slots available for a date.
/// </summary>
/// <param name="Date">The date to check for available slots.</param>
public sealed record GetSlots(DateTimeOffset Date);