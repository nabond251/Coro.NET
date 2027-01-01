// <copyright file="Reservation.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Demo;

/// <summary>
/// A customer reservation for a dining slot.
/// </summary>
public sealed record Reservation
{
    /// <summary>
    /// Gets or initializes the date and time of the reservation.
    /// </summary>
    public DateTimeOffset Date { get; init; }

    /// <summary>
    /// Gets or initializes the name of the person making the reservation.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Gets or initializes the email address for the reservation.
    /// </summary>
    public string? Email { get; init; }

    /// <summary>
    /// Gets or initializes the number of diners.
    /// </summary>
    public int Quantity { get; init; }
}
