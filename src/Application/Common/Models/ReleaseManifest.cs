namespace Application.Common.Models;

/// <summary>The signed description of one release (release.json).</summary>
public sealed record ReleaseManifest(string Version, string Sha256);
