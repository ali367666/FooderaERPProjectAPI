namespace Domain.Entities;

/// <summary>
/// One person's difference from their roles: a permission given on top of the roles (<see cref="IsGranted"/>),
/// or taken away from this person only. Without rows here a user has exactly what their roles give.
/// </summary>
public class UserPermission
{
    public int UserId { get; set; }
    public User User { get; set; } = default!;

    public int PermissionId { get; set; }
    public Permission Permission { get; set; } = default!;

    /// <summary>True: given in addition to the roles. False: taken away although a role gives it.</summary>
    public bool IsGranted { get; set; }
}
