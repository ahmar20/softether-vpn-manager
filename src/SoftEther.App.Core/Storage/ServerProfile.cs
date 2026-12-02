namespace SoftEther.App.Core.Storage;

// A saved connection to one SoftEther VPN Server. The admin password is
// deliberately NOT a property here - it is kept separately in SecureStorage
// (see ProfileStore) so it never sits in the same JSON blob as everything else.
public sealed class ServerProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public required string Host { get; set; }
    public int Port { get; set; } = 5555;
    // Null means server admin mode. Set to a hub name to manage that hub instead.
    public string? HubName { get; set; }
    // SHA-256 fingerprint the user accepted when this profile was created.
    public required string PinnedCertSha256 { get; set; }
}
