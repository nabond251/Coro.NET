// <copyright file="PostReservation.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Demo;

/// <summary>
/// An effect that posts a new reservation.
/// </summary>
/// <param name="Reservation">The reservation to post.</param>
public sealed record PostReservation(Reservation Reservation);