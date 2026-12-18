using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Qrionic.CalendarWidget.Core.Collections;

namespace Qrionic.CalendarWidget.Core.Tests;

public class ListMergeTests
{
    private sealed class Row(string key, string content)
    {
        public string Key { get; } = key;

        public string Content { get; set; } = content;
    }

    private static List<string> Merge(ObservableCollection<Row> current, params Row[] next)
    {
        var changes = new List<string>();
        current.CollectionChanged += (_, e) => changes.Add(e.Action.ToString());
        ListMerge.Apply(current, next, r => r.Key, (cur, fresh) =>
        {
            cur.Content = fresh.Content;
            return true;
        });
        return changes;
    }

    [Fact]
    public void Unchanged_keys_cause_no_collection_changes()
    {
        var a = new Row("a", "1");
        var list = new ObservableCollection<Row> { a, new("b", "1") };

        var changes = Merge(list, new Row("a", "2"), new Row("b", "2"));

        Assert.Empty(changes);
        Assert.Same(a, list[0]);
        Assert.Equal("2", list[0].Content);
    }

    [Fact]
    public void Moving_now_marker_removes_and_inserts_only_the_marker()
    {
        var list = new ObservableCollection<Row> { new("a", ""), new("now", "13:59"), new("b", ""), new("c", "") };

        var changes = Merge(list, new Row("a", ""), new Row("b", ""), new Row("now", "14:00"), new Row("c", ""));

        Assert.Equal(["a", "b", "now", "c"], list.Select(r => r.Key));
        Assert.Equal([nameof(NotifyCollectionChangedAction.Remove), nameof(NotifyCollectionChangedAction.Add)], changes);
        Assert.Equal("14:00", list[2].Content);
    }

    [Fact]
    public void Day_roll_over_drops_first_and_appends_last()
    {
        var list = new ObservableCollection<Row> { new("d1", ""), new("d2", ""), new("d3", "") };

        Merge(list, new Row("d2", ""), new Row("d3", ""), new Row("d4", ""));

        Assert.Equal(["d2", "d3", "d4"], list.Select(r => r.Key));
    }

    [Fact]
    public void Failed_update_replaces_the_item()
    {
        var list = new ObservableCollection<Row> { new("a", "old") };
        var fresh = new Row("a", "new");

        ListMerge.Apply(list, [fresh], r => r.Key, (_, _) => false);

        Assert.Same(fresh, list[0]);
    }
}
