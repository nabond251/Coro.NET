// <copyright file="WizardReply.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Demo;

/// <summary>
/// The base type for replies to wizard effects.
/// </summary>
public abstract record WizardReply;

/// <summary>
/// A reply to a <see cref="ReadLine"/> effect, carrying the input line.
/// </summary>
public sealed record Line(string Value) : WizardReply;

/// <summary>
/// A reply to a <see cref="GetSlots"/> effect, carrying the available slots.
/// </summary>
public sealed record Slots(IReadOnlyList<Slot> Items) : WizardReply;

/// <summary>
/// A reply to a <see cref="WriteLine"/> or <see cref="PostReservation"/> effect.
/// </summary>
public sealed record Ack : WizardReply;