namespace Application.IdentityAdmin;

/// <summary>What one person's permissions are made of: what their roles give, and their own changes on top.</summary>
public class UserPermissionsDto
{
    /// <summary>Permissions given by the person's roles.</summary>
    public List<int> RolePermissionIds { get; set; } = new();

    /// <summary>Given to this person in addition to their roles.</summary>
    public List<int> GrantedIds { get; set; } = new();

    /// <summary>Taken away from this person although a role gives them.</summary>
    public List<int> RevokedIds { get; set; } = new();
}
