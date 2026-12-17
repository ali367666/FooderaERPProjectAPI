namespace Application.IdentityAdmin;

public class UpdateUserPermissionsRequest
{
    public List<int> GrantedIds { get; set; } = new();
    public List<int> RevokedIds { get; set; } = new();
}
