namespace Qrionic.CalendarWidget.Core.Collections;

/// <summary>Minimal in-place update of an observable list, keyed by identity.</summary>
public static class ListMerge
{
    /// <summary>
    /// Makes <paramref name="current"/> equal to <paramref name="next"/>. Items with the same key are
    /// kept and updated via <paramref name="tryUpdate"/> (returning <see langword="false"/> replaces
    /// the item); removed items are deleted, new ones inserted. Keys must be unique.
    /// </summary>
    public static void Apply<T>(IList<T> current, IReadOnlyList<T> next, Func<T, string> key, Func<T, T, bool> tryUpdate)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(tryUpdate);

        for (var i = 0; i < next.Count; i++)
        {
            var fresh = next[i];
            var k = key(fresh);
            if (i < current.Count && key(current[i]) == k)
            {
                if (!tryUpdate(current[i], fresh))
                {
                    current[i] = fresh;
                }

                continue;
            }

            var found = -1;
            for (var j = i + 1; j < current.Count; j++)
            {
                if (key(current[j]) == k)
                {
                    found = j;
                    break;
                }
            }

            if (found < 0)
            {
                current.Insert(i, fresh);
                continue;
            }

            for (var r = found - 1; r >= i; r--)
            {
                current.RemoveAt(r);
            }

            if (!tryUpdate(current[i], fresh))
            {
                current[i] = fresh;
            }
        }

        while (current.Count > next.Count)
        {
            current.RemoveAt(current.Count - 1);
        }
    }
}
