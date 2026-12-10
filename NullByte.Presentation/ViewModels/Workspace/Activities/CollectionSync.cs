using System.Collections.ObjectModel;

namespace NullByte.Presentation.ViewModels.Workspace.Activities;

/// <summary>Updates an observable collection in place so existing items keep their identity (selection, focus) between refreshes.</summary>
internal static class CollectionSync
{
    public static void Update<TItem, TSource>(
        ObservableCollection<TItem> items,
        IReadOnlyList<TSource> source,
        Func<TSource, string> sourceKey,
        Func<TItem, string> itemKey,
        Func<TSource, TItem> create,
        Action<TItem, TSource> update)
    {
        for (var index = items.Count - 1; index >= 0; index--)
        {
            var key = itemKey(items[index]);
            if (!source.Any(entry => string.Equals(sourceKey(entry), key, StringComparison.Ordinal)))
                items.RemoveAt(index);
        }

        for (var index = 0; index < source.Count; index++)
        {
            var entry = source[index];
            var key = sourceKey(entry);
            var existing = -1;
            for (var candidate = index; candidate < items.Count; candidate++)
            {
                if (!string.Equals(itemKey(items[candidate]), key, StringComparison.Ordinal)) continue;
                existing = candidate;
                break;
            }

            if (existing < 0)
            {
                items.Insert(index, create(entry));
                continue;
            }

            if (existing != index) items.Move(existing, index);
            update(items[index], entry);
        }
    }
}
