using LazygitLauncher.Core.Models;

namespace LazygitLauncher.Core.Services;

/// <summary>
/// 自然字符串比较器（类似 Windows 资源管理器排序：使 api-2 排在 api-10 之前）。
/// </summary>
public sealed class NaturalStringComparer : IComparer<string?>
{
    public static NaturalStringComparer Instance { get; } = new();

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y)) return 0;
        if (x is null) return -1;
        if (y is null) return 1;

        var ix = 0;
        var iy = 0;

        while (ix < x.Length && iy < y.Length)
        {
            if (char.IsDigit(x[ix]) && char.IsDigit(y[iy]))
            {
                var startX = ix;
                while (ix < x.Length && char.IsDigit(x[ix])) ix++;
                var startY = iy;
                while (iy < y.Length && char.IsDigit(y[iy])) iy++;

                var spanX = x.AsSpan(startX, ix - startX).TrimStart('0');
                var spanY = y.AsSpan(startY, iy - startY).TrimStart('0');

                if (spanX.Length != spanY.Length)
                {
                    return spanX.Length.CompareTo(spanY.Length);
                }

                var numCmp = spanX.CompareTo(spanY, StringComparison.Ordinal);
                if (numCmp != 0)
                {
                    return numCmp;
                }

                // 数值相等时，短前缀零排前（如 2 vs 02）
                var rawLenCmp = (ix - startX).CompareTo(iy - startY);
                if (rawLenCmp != 0)
                {
                    return rawLenCmp;
                }
            }
            else
            {
                var cx = char.ToUpperInvariant(x[ix]);
                var cy = char.ToUpperInvariant(y[iy]);
                if (cx != cy)
                {
                    return cx.CompareTo(cy);
                }

                ix++;
                iy++;
            }
        }

        return (x.Length - ix).CompareTo(y.Length - iy);
    }
}

public static class RepoSortService
{
    public static List<T> ApplySort<T>(
        IEnumerable<T> items,
        RepoSortField field,
        bool descending,
        Func<T, string> nameSelector,
        Func<T, string> pathSelector)
    {
        var list = items.ToList();
        if (field == RepoSortField.Manual || list.Count <= 1)
        {
            return list;
        }

        Comparison<T> cmp = field switch
        {
            RepoSortField.Name => (a, b) =>
            {
                var primary = NaturalStringComparer.Instance.Compare(nameSelector(a), nameSelector(b));
                return primary != 0
                    ? primary
                    : NaturalStringComparer.Instance.Compare(pathSelector(a), pathSelector(b));
            },
            RepoSortField.Path => (a, b) =>
            {
                var primary = NaturalStringComparer.Instance.Compare(pathSelector(a), pathSelector(b));
                return primary != 0
                    ? primary
                    : NaturalStringComparer.Instance.Compare(nameSelector(a), nameSelector(b));
            },
            _ => (_, _) => 0
        };

        list.Sort((a, b) => descending ? -cmp(a, b) : cmp(a, b));
        return list;
    }
}
