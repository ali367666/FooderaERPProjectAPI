namespace Domain.Common;

/// <summary>
/// For a company with a restaurant server a deleted row stays in the database, marked: sales that server has not sent
/// yet may still point at it. Lists and name checks leave such rows out; history still finds them.
/// </summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; set; }
}
