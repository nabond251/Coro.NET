// <copyright file="WizardDriver.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

using Coro.NET;
using Funcky.Monads;

namespace Coro.NET.Demo;

/// <summary>
/// Drives the wizard coroutine to completion by interpreting effects and resuming with replies.
/// </summary>
public static class WizardDriver
{
    /// <summary>
    /// Drives the wizard coroutine to completion.
    /// </summary>
    /// <param name="interpreter">The interpreter to use for effects.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public static async Task RunAsync(IWizardInterpreter interpreter, CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var (coroutine, yielded) = await Coroutine.CreateAsync(
            static (yielder, _) => WizardCoroutines.TryReserveAsync(yielder, cts.Token),
            default(WizardReply),
            cts.Token);

        var result = yielded;
        while (coroutine.Status != TaskStatus.RanToCompletion)
        {
            var effect = result.Match(
                static () => throw new InvalidOperationException("Unexpected default result."),
                static ex => throw ex,
                static effect => effect);

            var reply = await interpreter.InterpretAsync((WizardEffect)effect, cancellationToken);
            result = await coroutine.ResumeAsync(reply);
        }
    }
}