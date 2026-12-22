namespace Application.License;

public class IssueMonitorKeysRequest
{
    /// <summary>How many keys that are not tied to a POS terminal (an office computer).</summary>
    public int Count { get; set; }

    /// <summary>One key for each of these POS terminals, carrying its name.</summary>
    public List<int> WorkstationIds { get; set; } = new();
}
