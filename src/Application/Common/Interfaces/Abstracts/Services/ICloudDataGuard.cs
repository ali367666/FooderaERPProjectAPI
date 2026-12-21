namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>For the current request on a paired restaurant server: what may be written.</summary>
public interface ICloudDataGuard
{
    /// <summary>Of the cloud's data only the columns the restaurant owns may change (a dish's printer).</summary>
    bool OwnColumnsOnly { get; set; }
}
