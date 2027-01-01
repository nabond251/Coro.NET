// <copyright file="WizardTests.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

using System.Globalization;

namespace Coro.NET.Demo.Tests;

/// <summary>
/// Tests for the wizard coroutine.
/// </summary>
public class WizardTests
{
    /// <summary>
    /// Tests that a valid reservation is posted correctly.
    /// </summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Fact]
    public async Task PostsValidReservationAsync()
    {
        var interpreter = new FakeWizardInterpreter([
            new Ack(), // WriteLine "Please enter number of diners:"
            new Line("4"), // ReadLine
            new Ack(), // WriteLine "Please enter your desired date:"
            new Line("2017-11-25 18-30-00Z"), // ReadLine (bad format)
            new Ack(), // WriteLine "Not a date."
            new Ack(), // WriteLine "Please enter your desired date:"
            new Line("2017-11-25 18:30:00Z"), // ReadLine (good)
            new Slots([new Slot { SlotDate = DateTimeOffset.Parse("2017-11-25", CultureInfo.InvariantCulture), SeatsLeft = 4 }]), // GetSlots
            new Ack(), // WriteLine "Please enter your name:"
            new Line("Mark Seemann"), // ReadLine
            new Ack(), // WriteLine "Please enter your email address:"
            new Line("mark@example.org"), // ReadLine
            new Ack(), // PostReservation
        ]);

        await WizardDriver.RunAsync(interpreter, TestContext.Current.CancellationToken);

        Assert.Equal(
            [
                new WriteLine("Please enter number of diners:"),
                new ReadLine(),
                new WriteLine("Please enter your desired date:"),
                new ReadLine(),
                new WriteLine("Not a date."),
                new WriteLine("Please enter your desired date:"),
                new ReadLine(),
                new GetSlots(DateTimeOffset.Parse("2017-11-25 18:30:00Z", CultureInfo.InvariantCulture)),
                new WriteLine("Please enter your name:"),
                new ReadLine(),
                new WriteLine("Please enter your email address:"),
                new ReadLine(),
                new PostReservation(new Reservation { Date = DateTimeOffset.Parse("2017-11-25 18:30:00Z", CultureInfo.InvariantCulture), Name = "Mark Seemann", Email = "mark@example.org", Quantity = 4 }),
            ],
            interpreter.Effects);
    }

    /// <summary>
    /// Tests that an overbooked reservation is prevented.
    /// </summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Fact]
    public async Task PreventsOverbookedReservationAsync()
    {
        var interpreter = new FakeWizardInterpreter([
            new Ack(), // WriteLine "Please enter number of diners:"
            new Line("four"), // ReadLine (bad int)
            new Ack(), // WriteLine "Not an integer."
            new Ack(), // WriteLine "Please enter number of diners:"
            new Line("4"), // ReadLine
            new Ack(), // WriteLine "Please enter your desired date:"
            new Line("2017-11-25 18:30:00Z"), // ReadLine
            new Slots([
                new Slot { SlotDate = DateTimeOffset.Parse("2017-11-25", CultureInfo.InvariantCulture), SeatsLeft = 2 },
                new Slot { SlotDate = DateTimeOffset.Parse("2017-11-25", CultureInfo.InvariantCulture), SeatsLeft = 1 },
            ]), // GetSlots (sum=3 < 4)
            new Ack(), // WriteLine "Only 3 remaining seats."
        ]);

        await WizardDriver.RunAsync(interpreter, TestContext.Current.CancellationToken);

        Assert.Equal(
            [
                new WriteLine("Please enter number of diners:"),
                new ReadLine(),
                new WriteLine("Not an integer."),
                new WriteLine("Please enter number of diners:"),
                new ReadLine(),
                new WriteLine("Please enter your desired date:"),
                new ReadLine(),
                new GetSlots(DateTimeOffset.Parse("2017-11-25 18:30:00Z", CultureInfo.InvariantCulture)),
                new WriteLine("Only 3 remaining seats."),
            ],
            interpreter.Effects);
    }
}
