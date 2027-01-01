// <copyright file="WizardCoroutines.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

using System.Globalization;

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
    /// <returns>A task that represents the asynchronous operation.</returns>
    public static async Task TryReserveAsync(IYielder<WizardEffect, WizardReply> yielder)
    {
        var count = await ReadQuantityAsync(yielder);
        var date = await ReadDateAsync(yielder);
        var slotsReply = await yielder.YieldAsync(new GetSlots(date));
        var slots = UnwrapSlots(slotsReply);
        var availableSeats = slots.Sum(s => s.SeatsLeft);
        if (availableSeats < count)
        {
            _ = await yielder.YieldAsync(new WriteLine($"Only {availableSeats} remaining seats."));
            return;
        }

        _ = await yielder.YieldAsync(new WriteLine("Please enter your name:"));
        var nameReply = await yielder.YieldAsync(new ReadLine());
        var name = UnwrapLine(nameReply);
        _ = await yielder.YieldAsync(new WriteLine("Please enter your email address:"));
        var emailReply = await yielder.YieldAsync(new ReadLine());
        var email = UnwrapLine(emailReply);
        var reservation = new Reservation { Date = date, Name = name, Email = email, Quantity = count };
        _ = await yielder.YieldAsync(new PostReservation(reservation));
    }

    private static async Task<int> ReadQuantityAsync(IYielder<WizardEffect, WizardReply> yielder)
    {
        while (true)
        {
            _ = await yielder.YieldAsync(new WriteLine("Please enter number of diners:"));
            var reply = await yielder.YieldAsync(new ReadLine());
            var line = UnwrapLine(reply);
            if (int.TryParse(line, CultureInfo.InvariantCulture, out var count))
            {
                return count;
            }

            _ = await yielder.YieldAsync(new WriteLine("Not an integer."));
        }
    }

    private static async Task<DateTimeOffset> ReadDateAsync(IYielder<WizardEffect, WizardReply> yielder)
    {
        while (true)
        {
            _ = await yielder.YieldAsync(new WriteLine("Please enter your desired date:"));
            var reply = await yielder.YieldAsync(new ReadLine());
            var line = UnwrapLine(reply);
            if (DateTimeOffset.TryParse(line, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                return date;
            }

            _ = await yielder.YieldAsync(new WriteLine("Not a date."));
        }
    }

    private static string UnwrapLine(WizardReply? reply)
    {
        return reply switch
        {
            Line line => line.Value,
            _ => throw new InvalidOperationException($"Expected a line reply, but received {reply}."),
        };
    }

    private static IReadOnlyList<Slot> UnwrapSlots(WizardReply? reply)
    {
        return reply switch
        {
            Slots slots => slots.Items,
            _ => throw new InvalidOperationException($"Expected a slots reply, but received {reply}."),
        };
    }
}