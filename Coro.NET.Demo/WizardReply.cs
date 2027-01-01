// <copyright file="WizardReply.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Demo;

/// <summary>
/// The replies a wizard interpreter gives back to the wizard coroutines.
/// </summary>
public readonly union WizardReply(Line, Slots, Ack);