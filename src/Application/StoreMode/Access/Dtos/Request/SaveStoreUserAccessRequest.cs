namespace Application.StoreMode.Access.Dtos.Request;

public class SaveStoreUserAccessRequest
{
    public List<int> BranchIds { get; set; } = new();
}
