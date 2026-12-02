namespace SoftEther.App.Core.Storage;

// A saved SoftEther VPN Client to manage (its admin/management port, default 9931 - NOT the VPN Server's
// admin port). The admin password is kept separately in secure storage, same as ServerProfile. There is
// no certificate to pin here: the VPN Client's management protocol is plain TCP with no TLS at all (see
// SoftEther.Rpc.ClientProtocol.ClientRpcTransport), so this profile carries no pinned fingerprint.
public sealed class ClientProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public required string Host { get; set; }
    public int Port { get; set; } = 9931;
}
