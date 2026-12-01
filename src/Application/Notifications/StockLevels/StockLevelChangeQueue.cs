namespace Application.Notifications.StockLevels;

/// <summary>The balance changes saved during the current request that still have to be checked against minimums.</summary>
public class StockLevelChangeQueue
{
    private readonly List<StockLevelChange> _changes = new();

    public void Add(IEnumerable<StockLevelChange> changes) => _changes.AddRange(changes);

    public List<StockLevelChange> TakeAll()
    {
        var taken = _changes.ToList();
        _changes.Clear();
        return taken;
    }
}
