// <copyright file="WriteLine.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Demo;

/// <summary>
/// An effect that writes a line of text to the wizard's output.
/// </summary>
/// <param name="Text">The text to write.</param>
public sealed record WriteLine(string Text);