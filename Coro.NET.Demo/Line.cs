// <copyright file="Line.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Demo;

/// <summary>
/// A reply that carries a line of text.
/// </summary>
/// <param name="Value">The line of text.</param>
public sealed record Line(string Value);