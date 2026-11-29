using Domain.Common;

namespace Domain.Entities.StoreMode;

/// <summary>A branch a user is limited to. A user with no rows may work in every branch.</summary>
public class StoreUserBranch : CompanyEntity<int>
{
    public int UserId { get; set; }
    public int RestaurantId { get; set; }
}
