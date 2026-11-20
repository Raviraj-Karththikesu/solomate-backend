using System;
using System.Collections.Generic;

namespace Solo_Mate_backend.DTOs.TripPlanning;

public sealed class PagedResultDto<T>
{
    public IReadOnlyList<T> Items { get; init; }
        = Array.Empty<T>();

    public int Page { get; init; }

    public int PageSize { get; init; }

    public int TotalCount { get; init; }

    public int TotalPages =>
        PageSize > 0
            ? (int)Math.Ceiling(
                (double)TotalCount / PageSize)
            : 0;

    public bool HasPreviousPage => Page > 1;

    public bool HasNextPage => Page < TotalPages;
}
