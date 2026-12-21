namespace Domain.Entities;

/// <summary>A key this installation made for itself, encrypted with its data protection keys.</summary>
public class SecretKey
{
    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public string ProtectedValue { get; set; } = default!;
}
