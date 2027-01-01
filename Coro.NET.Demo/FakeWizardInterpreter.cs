// <copyright file="FakeWizardInterpreter.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Demo;

/// <summary>
/// A fake interpreter that records effects and replies based on a script.
/// </summary>
public sealed class FakeWizardInterpreter : IWizardInterpreter
{
    private readonly Queue<WizardReply> replies;
    private readonly List<WizardEffect> effects = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="FakeWizardInterpreter"/> class.
    /// </summary>
    /// <param name="replies">The scripted replies to return in order.</param>
    public FakeWizardInterpreter(IEnumerable<WizardReply> replies)
    {
        this.replies = new Queue<WizardReply>(replies);
    }

    /// <summary>
    /// Gets the list of effects that have been interpreted.
    /// </summary>
    public IReadOnlyList<WizardEffect> Effects => this.effects;

    /// <summary>
    /// Interprets the given effect by returning the next scripted reply.
    /// </summary>
    /// <param name="effect">The effect to interpret.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The next scripted reply.</returns>
    public Task<WizardReply> InterpretAsync(WizardEffect effect, CancellationToken cancellationToken)
    {
        this.effects.Add(effect);
        var reply = this.replies.Dequeue();
        return Task.FromResult(reply);
    }
}