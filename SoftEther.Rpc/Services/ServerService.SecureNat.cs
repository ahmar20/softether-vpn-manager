using SoftEther.Rpc.Transport;
using System.Text.Json.Nodes;

namespace SoftEther.Rpc.Services;

// Gated by GetCaps "b_support_securenat" before being shown - see the note
// on ServerDashboardPage.Caps. EnableSecureNAT/DisableSecureNAT both take
// the plain VpnRpcHub shape (just HubName_str).
public sealed record SecureNatStatus(
    int TcpSessions, int UdpSessions, int IcmpSessions, int DnsSessions, int DhcpClients, bool KernelMode, bool RawIpMode);

public sealed partial class ServerService
{
    public Task EnableSecureNatAsync(string hubName, CancellationToken ct = default) =>
        _rpc.CallAsync("EnableSecureNAT", new JsonObject { ["HubName_str"] = hubName }, ct);

    public Task DisableSecureNatAsync(string hubName, CancellationToken ct = default) =>
        _rpc.CallAsync("DisableSecureNAT", new JsonObject { ["HubName_str"] = hubName }, ct);

    public async Task<SecureNatStatus> GetSecureNatStatusAsync(string hubName, CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("GetSecureNATStatus", new JsonObject { ["HubName_str"] = hubName }, ct)
            ?? throw new RpcException(-1, "No result");
        return new SecureNatStatus(
            (int)(r["NumTcpSessions_u32"]?.GetValue<uint>() ?? 0),
            (int)(r["NumUdpSessions_u32"]?.GetValue<uint>() ?? 0),
            (int)(r["NumIcmpSessions_u32"]?.GetValue<uint>() ?? 0),
            (int)(r["NumDnsSessions_u32"]?.GetValue<uint>() ?? 0),
            (int)(r["NumDhcpClients_u32"]?.GetValue<uint>() ?? 0),
            r["IsKernelMode_bool"]?.GetValue<bool>() ?? false,
            r["IsRawIpMode_bool"]?.GetValue<bool>() ?? false);
    }
}
