using Domain.Common;

namespace Domain.Entities;

public class ScaleDevice : CompanyEntity<int>
{
    public int RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = default!;

    public string Name { get; set; } = default!;
    public string? Brand { get; set; }
    public string? ConnectionInfo { get; set; }
    /// <summary>Columns of the product file for the scale's software, in order, e.g. "plu,code,name,price".</summary>
    public string? ExportColumns { get; set; }
    /// <summary>";", ",", "|" or "tab".</summary>
    public string? ExportDelimiter { get; set; }
    public bool ExportHeader { get; set; } = true;
    /// <summary>"csv" or "txt".</summary>
    public string? ExportExtension { get; set; }
    /// <summary>Network address of the scale (or of the helper program that shares a serial scale).</summary>
    public string? ReadHost { get; set; }
    public int? ReadPort { get; set; }
    /// <summary>What to send to ask for the weight; \r, \n and \x05 style escapes are allowed. Empty if the scale sends by itself.</summary>
    public string? ReadCommand { get; set; }
    /// <summary>Regular expression that finds the weight in the answer; the group "weight" (or the first one) is read.</summary>
    public string? ReadPattern { get; set; }
    public bool IsActive { get; set; } = true;
}
