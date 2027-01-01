// <copyright file="Slots.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Demo;

/// <summary>
/// A reply that carries the seating slots available for a date.
/// </summary>
/// <param name="Items">The available slots.</param>
public sealed record Slots(IReadOnlyList<Slot> Items);