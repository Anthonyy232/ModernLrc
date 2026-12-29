using System.Collections.Immutable;
using System.Runtime.InteropServices;
using ModernLrc.Model;

namespace ModernLrc.Internal;

internal static class LrcLineStableSort
{
    public static ImmutableArray<LrcLine> Sort(List<LrcLine> lines, out bool reordered)
    {
        reordered = false;
        for (int i = 1; i < lines.Count && !reordered; i++)
            reordered = lines[i].Timestamp < lines[i - 1].Timestamp;

        var snapshot = reordered ? lines.OrderBy(static l => l.Timestamp).ToArray() : lines.ToArray();
        return ImmutableCollectionsMarshal.AsImmutableArray(snapshot);
    }
}
