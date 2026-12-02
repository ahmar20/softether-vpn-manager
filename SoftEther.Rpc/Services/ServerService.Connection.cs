using System.Text.Json.Nodes;

namespace SoftEther.Rpc.Services;

// Server-level, not hub-scoped: these are the raw TCP connections into the
// server (including ones still handshaking before they become a VPN
// session), per EnumConnection/DisconnectConnection/GetConnectionInfo.
public sealed record ConnectionSummary(string Name, string Hostname, string Ip, int Port, DateTime? ConnectedUtc, int Type);

public sealed partial class ServerService
{
    public async Task<IReadOnlyList<ConnectionSummary>> ListConnectionsAsync(CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("EnumConnection", null, ct);
        var list = new List<ConnectionSummary>();
        if (r?["ConnectionList"] is JsonArray arr)
        {
            foreach (var c in arr)
            {
                if (c is null) continue;
                list.Add(new ConnectionSummary(
                    c["Name_str"]?.GetValue<string>() ?? "",
                    c["Hostname_str"]?.GetValue<string>() ?? "",
                    c["Ip_ip"]?.GetValue<string>() ?? "",
                    (int)(c["Port_u32"]?.GetValue<uint>() ?? 0),
                    TryGetDate(c["ConnectedTime_dt"]),
                    c["Type_u32"]?.GetValue<int>() ?? 0));
            }
        }
        return list;
    }

    public Task DisconnectConnectionAsync(string connectionName, CancellationToken ct = default) =>
        _rpc.CallAsync("DisconnectConnection", new JsonObject { ["Name_str"] = connectionName }, ct);
}
