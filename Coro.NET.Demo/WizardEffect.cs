// <copyright file="WizardEffect.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Demo;

/// <summary>
/// The effects the wizard coroutines request from a wizard interpreter.
/// </summary>
public readonly union WizardEffect(WriteLine, ReadLine, GetSlots, PostReservation);