namespace EvoPdp.Shared;

public sealed record PageRequest(int Page = 1, int Size = 25)
{
    public const int MaxSize = 100;

    public int SafePage => Math.Max(1, Page);

    public int SafeSize => Math.Clamp(Size, 1, MaxSize);

    public int Skip => (SafePage - 1) * SafeSize;
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int Size, long Total);
