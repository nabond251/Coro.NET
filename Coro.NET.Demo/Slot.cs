// <copyright file="Slot.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Demo;

/// <summary>
/// A reservation time slot offered by the API.
/// </summary>
public sealed record Slot
{
    /// <summary>
    /// Gets or initializes the date and time of the slot.
    /// </summary>
    public DateTimeOffset SlotDate { get; init; }

    /// <summary>
    /// Gets or initializes the number of seats remaining in the slot.
    /// </summary>
    public int SeatsLeft { get; init; }
}
