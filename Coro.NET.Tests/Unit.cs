// <copyright file="Unit.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Tests;

/// <summary>
/// Test filler for the <c>notnull</c> <c>TYield</c>/<c>TResume</c> constraints —
/// a unit value with no payload. Replaces Funcky's <c>Unit</c>; test-local by
/// design, since the kernel API never required a unit type.
/// </summary>
internal readonly struct Unit
{
    /// <summary>
    /// Gets the one and only unit value.
    /// </summary>
    public static Unit Value => default;
}
