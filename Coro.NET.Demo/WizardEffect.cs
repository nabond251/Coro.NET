// <copyright file="WizardEffect.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Demo;

/// <summary>
/// The base type for effects yielded by the wizard coroutine.
/// </summary>
public abstract record WizardEffect;

/// <summary>
/// An effect that writes a line of text to the console.
/// </summary>
public sealed record WriteLine(string Text) : WizardEffect;

/// <summary>
/// An effect that reads a line of text from the console.
/// </summary>
public sealed record ReadLine : WizardEffect;

/// <summary>
/// An effect that requests available slots for a given date.
/// </summary>
public sealed record GetSlots(DateTimeOffset Date) : WizardEffect;

/// <summary>
/// An effect that posts a new reservation.
/// </summary>
public sealed record PostReservation(Reservation Reservation) : WizardEffect;