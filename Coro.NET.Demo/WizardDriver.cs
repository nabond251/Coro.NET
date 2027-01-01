// <copyright file="WizardDriver.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

using Funcky.Monads;

namespace Coro.NET.Demo;

/// <summary>
///     Drives the reservation coroutine and dispatches its effects to a wizard interpreter.
/// </summary>
public static class WizardDriver
{
    /// <summary>
    ///     Runs the reservation coroutine until it completes, dispatching effects to the interpreter.
    /// </summary>
    /// <param name="interpreter">The wizard interpreter that processes effects.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async Task RunAsync(IWizardInterpreter interpreter, CancellationToken cancellationToken = default)
    {
        var (coroutine, yielded) = await Coroutine.CreateAsync<WizardEffect, WizardReply>(
            static (yielder, _) => WizardCoroutines.TryReserveAsync(yielder),
            default,
            cancellationToken);

        var current = yielded;
        while (true)
        {
            switch (current)
            {
                case Ok<WizardEffect>(var effect):
                    {
                        var reply = await interpreter.InterpretAsync(effect, cancellationToken);
                        current = await coroutine.ResumeAsync(reply);
                        break;
                    }

                case Error:
                default:
                    {
                        // ResumeAsync errors once the body stops yielding: either a clean
                        // finish or a fault. The completion task tells them apart — it
                        // completes on a normal finish and faults if the body threw.
                        await coroutine.CompletionTask;
                        return;
                    }
            }
        }
    }
}