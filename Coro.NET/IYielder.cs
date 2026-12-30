// <copyright file="IYielder.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET;

public interface IYielder<TYield, TResume>
{
    Task<TResume?> YieldAsync(TYield value);
}
