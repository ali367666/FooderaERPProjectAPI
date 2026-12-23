using Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace Domain.Entities;


public class User : IdentityUser<int>
{
    public string FullName { get; set; } = default!;

    /// <summary>The photo the user uploaded on their own profile page.</summary>
    public string? AvatarUrl { get; set; }

    public EmployeeWorkplaceType WorkplaceType { get; set; }
    public int CompanyId { get; set; }
    public Company Company { get; set; } = default!;
    public int? RestaurantId { get; set; }
    public Restaurant? Restaurant { get; set; }
    public int? WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Code { get; set; }

    /// <summary>The code again, encrypted with a key that is not in the database, so that an administrator can read it back.</summary>
    public string? ProtectedCode { get; set; }

    /// <summary>Like <see cref="Code"/>, holds only a keyed hash — never the card number itself.</summary>
    public string? RfidCardId { get; set; }

    public bool CanAccessAdminPanel { get; set; } = true;

    public bool CanAccessFrontOffice { get; set; } = false;

    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();

}