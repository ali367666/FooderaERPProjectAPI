using Domain.Common;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;

namespace Domain.Entities;

public class Warehouse : CompanyEntity<int>, Domain.Common.ISoftDeletable
{
    public bool IsDeleted { get; set; }

    public string Name { get; set; } = default!;
    public WarehouseType Type { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Address { get; set; }

    public int? RestaurantId { get; set; }
    public Restaurant? Restaurant { get; set; }
    public int? ResponsibleEmployeeId { get; set; }
    public Employee? ResponsibleEmployee { get; set; }

    public int? DriverUserId { get; set; }     
    public User? DriverUser { get; set; }     
    public ICollection<WarehouseStockDocument> WarehouseStockDocuments { get; set; } = new List<WarehouseStockDocument>();

    public ICollection<WarehouseStock> WarehouseStocks { get; set; } = new List<WarehouseStock>();
}