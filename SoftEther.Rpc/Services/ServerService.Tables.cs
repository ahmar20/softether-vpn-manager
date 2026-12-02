using System.Text.Json.Nodes;

namespace SoftEther.Rpc.Services;

public sealed record MacTableEntry(uint Key, string SessionName, string MacAddress, uint VlanId);
public sealed record IpTableEntry(uint Key, string SessionName, string IpAddress, bool DhcpAllocated);

public sealed partial class ServerService
{
    public async Task<IReadOnlyList<MacTableEntry>> ListMacTableAsync(string hubName, CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("EnumMacTable", new JsonObject { ["HubName_str"] = hubName }, ct);
        var list = new List<MacTableEntry>();
        if (r?["MacTable"] is JsonArray arr)
        {
            foreach (var m in arr)
            {
                if (m is null) continue;
                var macBytes = TryGetBytes(m["MacAddress_bin"]);
                list.Add(new MacTableEntry(
                    m["Key_u32"]?.GetValue<uint>() ?? 0,
                    m["SessionName_str"]?.GetValue<string>() ?? "",
                    macBytes is { Length: 6 } ? string.Join(":", macBytes.Select(b => b.ToString("X2"))) : "",
                    m["VlanId_u32"]?.GetValue<uint>() ?? 0));
            }
        }
        return list;
    }

    public async Task<IReadOnlyList<IpTableEntry>> ListIpTableAsync(string hubName, CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("EnumIpTable", new JsonObject { ["HubName_str"] = hubName }, ct);
        var list = new List<IpTableEntry>();
        if (r?["IpTable"] is JsonArray arr)
        {
            foreach (var i in arr)
            {
                if (i is null) continue;
                list.Add(new IpTableEntry(
                    i["Key_u32"]?.GetValue<uint>() ?? 0,
                    i["SessionName_str"]?.GetValue<string>() ?? "",
                    i["IpAddress_ip"]?.GetValue<string>() ?? "",
                    i["DhcpAllocated_bool"]?.GetValue<bool>() ?? false));
            }
        }
        return list;
    }

    private static byte[]? TryGetBytes(JsonNode? node)
    {
        var b64 = node?.GetValue<string>();
        if (string.IsNullOrEmpty(b64)) return null;
        try { return Convert.FromBase64String(b64); }
        catch { return null; }
    }
}
