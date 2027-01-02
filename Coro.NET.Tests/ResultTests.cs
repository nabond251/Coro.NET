// <copyright file="ResultTests.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET.Tests;

/// <summary>
/// Tests for the C# 15 union <see cref="Result{T}"/>: implicit case conversions,
/// exhaustive pattern matching over both cases, nested results, and tuple-element
/// conversion.
/// </summary>
public class ResultTests
{
    /// <summary>
    /// An <see cref="Ok{T}"/> implicitly converts to <see cref="Result{T}"/> and
    /// round-trips its value through an exhaustive switch.
    /// </summary>
    [Fact]
    public void OkCaseImplicitConversion()
    {
        Result<int> result = new Ok<int>(42);

        var value = result switch
        {
            Ok<int>(var v) => v,
            Error => 0,
        };

        Assert.Equal(42, value);
    }

    /// <summary>
    /// An <see cref="Error"/> implicitly converts to <see cref="Result{T}"/> and
    /// carries the fault through an exhaustive switch.
    /// </summary>
    [Fact]
    public void ErrorCaseImplicitConversion()
    {
        var fault = new InvalidOperationException("boom");
        Result<int> result = new Error(fault);

        var message = result switch
        {
            Ok<int> => string.Empty,
            Error(var e) => e.Message,
        };

        Assert.Equal("boom", message);
    }

    /// <summary>
    /// The bare <c>Error</c> type pattern matches the error case without
    /// destructuring.
    /// </summary>
    [Fact]
    public void BareErrorPattern()
    {
        Result<int> result = new Error(new InvalidOperationException());

        var isError = result switch
        {
            Ok<int> => false,
            Error => true,
        };

        Assert.True(isError);
    }

    /// <summary>
    /// Implicit case conversions apply at tuple-element positions.
    /// </summary>
    [Fact]
    public void TupleElementConversion()
    {
        (Result<int>, Result<string>) tuple = (new Ok<int>(1), new Error(new InvalidOperationException("x")));

        var first = tuple.Item1 switch
        {
            Ok<int>(var v) => v,
            Error => 0,
        };

        Assert.Equal(1, first);
    }

    /// <summary>
    /// <see cref="Result{T}"/> nests through <see cref="List{T}"/> and matches
    /// element-wise, the shape <c>RunAllAsync</c> produces.
    /// </summary>
    [Fact]
    public void NestedResultList()
    {
        Result<List<Result<int>>> result = new Ok<List<Result<int>>>(
        [
            new Ok<int>(1),
            new Error(new InvalidOperationException("x")),
        ]);

        var summary = result switch
        {
            Ok<List<Result<int>>>(var items) => items switch
            {
                [Ok<int>(var a), Error] => $"mixed:{a}",
                _ => "other",
            },
            Error => "error",
        };

        Assert.Equal("mixed:1", summary);
    }
}
