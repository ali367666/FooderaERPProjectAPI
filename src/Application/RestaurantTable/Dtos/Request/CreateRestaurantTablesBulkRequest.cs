namespace Application.RestaurantTable.Dtos.Request;

public class CreateRestaurantTablesBulkRequest
{
    public int RestaurantId { get; set; }
    /// <summary>Hall the tables belong to; empty = no hall.</summary>
    public int? SectionId { get; set; }
    public int Count { get; set; }
    /// <summary>The word before the number ("Masa" gives "Masa 1"); empty = numbers only.</summary>
    public string? Prefix { get; set; }
    /// <summary>Empty = continue after the highest number already used.</summary>
    public int? StartNumber { get; set; }
    public int? Capacity { get; set; }
}
