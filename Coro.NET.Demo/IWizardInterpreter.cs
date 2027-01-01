// <copyright file="IWizardInterpreter.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Demo;

/// <summary>
/// Interprets wizard effects and returns replies.
/// </summary>
public interface IWizardInterpreter
{
    /// <summary>
    /// Interprets the given effect asynchronously and returns a reply.
    /// </summary>
    /// <param name="effect">The effect to interpret.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The reply to the effect.</returns>
    Task<WizardReply> InterpretAsync(WizardEffect effect, CancellationToken cancellationToken);
}
