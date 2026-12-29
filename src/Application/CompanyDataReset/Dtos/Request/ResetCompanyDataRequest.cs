namespace Application.CompanyDataReset.Dtos.Request;

public class ResetCompanyDataRequest
{
    public int CompanyId { get; set; }
    /// <summary>Delete every document and movement; catalogs and settings stay.</summary>
    public bool Operations { get; set; }
    /// <summary>Delete the catalogs; only possible when no operations remain (or they are deleted in the same request).</summary>
    public bool Catalogs { get; set; }
    /// <summary>Put the company back to how a new one starts; the two choices above are then not needed.</summary>
    public bool Full { get; set; }
    /// <summary>The company's name typed by the user, to confirm.</summary>
    public string ConfirmName { get; set; } = string.Empty;
}
