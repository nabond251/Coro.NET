// <copyright file="WizardCoroutines.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

using Coro.NET;

namespace Coro.NET.Demo;

/// <summary>
/// The wizard coroutine logic for making a reservation.
/// </summary>
public static class WizardCoroutines
{
    /// <summary>
    /// Attempts to reserve a table by asking for the number of diners, date, name, and email.
    /// </summary>
    /// <param name="yielder">The yielder used to communicate with the driver.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public static async Task TryReserveAsync(IYielder<WizardEffect, WizardReply> yielder, CancellationToken cancellationToken)
    {
        var count = await ReadQuantityAsync(yielder, cancellationToken);
        var date = await ReadDateAsync(yielder, cancellationToken);
        var slotsReply = await yielder.YieldAsync(new GetSlots(date));
        var slots = ((Slots)slotsReply).Items;
        var availableSeats = slots.Sum(s => s.SeatsLeft);
        if (availableSeats < count)
        {
            await yielder.YieldAsync(new WriteLine($"Only {availableSeats} remaining seats."));
            return;
        }

        await yielder.YieldAsync(new WriteLine("Please enter your name:"));
        var nameReply = await yielder.YieldAsync(new ReadLine());
        var name = ((Line)nameReply).Value;
        await yielder.YieldAsync(new WriteLine("Please enter your email address:"));
        var emailReply = await yielder.YieldAsync(new ReadLine());
        var email = ((Line)emailReply).Value;
        var reservation = new Reservation { Date = date, Name = name, Email = email, Quantity = count };
        await yielder.YieldAsync(new PostReservation(reservation));
    }

    private static async Task<int> ReadQuantityAsync(IYielder<WizardEffect, WizardReply> yielder, CancellationToken cancellationToken)
    {
        while (true)
        {
            await yielder.YieldAsync(new WriteLine("Please enter number of diners:"));
            var reply = await yielder.YieldAsync(new ReadLine());
            var line = ((Line)reply).Value;
            if (int.TryParse(line, out var count))
            {
                return count;
            }

            await yielder.YieldAsync(new WriteLine("Not an integer."));
        }
    }

    private static async Task<DateTimeOffset> ReadDateAsync(IYielder<WizardEffect, WizardReply> yielder, CancellationToken cancellationToken)
    {
        while (true)
        {
            await yielder.YieldAsync(new WriteLine("Please enter your desired date:"));
            var reply = await yielder.YieldAsync(new ReadLine());
            var line = ((Line)reply).Value;
            if (DateTimeOffset.TryParse(line, out var date))
            {
                return date;
            }

            await yielder.YieldAsync(new WriteLine("Not a date."));
        }
    }
}