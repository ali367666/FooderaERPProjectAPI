namespace Application.StoreMode.Access.Dtos.Response;

public class StoreUserAccessResponse
{
    public int UserId { get; set; }

    /// <summary>Empty means the user may work in every branch.</summary>
    public List<int> BranchIds { get; set; } = new();
}
