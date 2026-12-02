using System.Text.Json.Nodes;

namespace SoftEther.Rpc.Services;

// VpnAccess has ~30 fields total (IPv4/IPv6 rules, MAC checks, delay/
// jitter/loss simulation, redirect URL). Scoped here to the common IPv4
// case - address/mask, protocol, port ranges, username, priority,
// discard-vs-pass - which covers normal home-router access control.
// IPv6 rules, MAC-address matching, and traffic-shaping fields are left
// out of scope; extending this record covers them if ever needed.
public sealed record AccessRuleSummary(
    uint Id, string Note, bool Active, uint Priority, bool Discard,
    string SrcIp, string SrcMask, string DestIp, string DestMask,
    uint Protocol, uint SrcPortStart, uint SrcPortEnd, uint DestPortStart, uint DestPortEnd,
    string SrcUsername, string DestUsername);

public sealed partial class ServerService
{
    public async Task<IReadOnlyList<AccessRuleSummary>> ListAccessRulesAsync(string hubName, CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("EnumAccess", new JsonObject { ["HubName_str"] = hubName }, ct);
        var list = new List<AccessRuleSummary>();
        if (r?["AccessList"] is JsonArray arr)
        {
            foreach (var a in arr)
            {
                if (a is null) continue;
                list.Add(new AccessRuleSummary(
                    a["Id_u32"]?.GetValue<uint>() ?? 0,
                    a["Note_utf"]?.GetValue<string>() ?? "",
                    a["Active_bool"]?.GetValue<bool>() ?? false,
                    a["Priority_u32"]?.GetValue<uint>() ?? 0,
                    a["Discard_bool"]?.GetValue<bool>() ?? false,
                    a["SrcIpAddress_ip"]?.GetValue<string>() ?? "",
                    a["SrcSubnetMask_ip"]?.GetValue<string>() ?? "",
                    a["DestIpAddress_ip"]?.GetValue<string>() ?? "",
                    a["DestSubnetMask_ip"]?.GetValue<string>() ?? "",
                    a["Protocol_u32"]?.GetValue<uint>() ?? 0,
                    a["SrcPortStart_u32"]?.GetValue<uint>() ?? 0,
                    a["SrcPortEnd_u32"]?.GetValue<uint>() ?? 0,
                    a["DestPortStart_u32"]?.GetValue<uint>() ?? 0,
                    a["DestPortEnd_u32"]?.GetValue<uint>() ?? 0,
                    a["SrcUsername_str"]?.GetValue<string>() ?? "",
                    a["DestUsername_str"]?.GetValue<string>() ?? ""));
            }
        }
        return list;
    }

    // AddAccess takes AccessListSingle: a one-item VpnAccess[] array, not a
    // bare object, per VpnRpcAddAccess - confirmed against the real stub.
    public Task AddAccessRuleAsync(
        string hubName, string note, bool active, uint priority, bool discard,
        string srcIp, string srcMask, string destIp, string destMask,
        uint protocol, uint srcPortStart, uint srcPortEnd, uint destPortStart, uint destPortEnd,
        string srcUsername, string destUsername, CancellationToken ct = default)
    {
        var rule = new JsonObject
        {
            ["Note_utf"] = note,
            ["Active_bool"] = active,
            ["Priority_u32"] = priority,
            ["Discard_bool"] = discard,
            ["IsIPv6_bool"] = false,
            ["SrcIpAddress_ip"] = string.IsNullOrEmpty(srcIp) ? "0.0.0.0" : srcIp,
            ["SrcSubnetMask_ip"] = string.IsNullOrEmpty(srcMask) ? "0.0.0.0" : srcMask,
            ["DestIpAddress_ip"] = string.IsNullOrEmpty(destIp) ? "0.0.0.0" : destIp,
            ["DestSubnetMask_ip"] = string.IsNullOrEmpty(destMask) ? "0.0.0.0" : destMask,
            ["Protocol_u32"] = protocol,
            ["SrcPortStart_u32"] = srcPortStart,
            ["SrcPortEnd_u32"] = srcPortEnd,
            ["DestPortStart_u32"] = destPortStart,
            ["DestPortEnd_u32"] = destPortEnd,
            ["SrcUsername_str"] = srcUsername ?? "",
            ["DestUsername_str"] = destUsername ?? ""
        };
        var parms = new JsonObject
        {
            ["HubName_str"] = hubName,
            ["AccessListSingle"] = new JsonArray(rule)
        };
        return _rpc.CallAsync("AddAccess", parms, ct);
    }

    public Task DeleteAccessRuleAsync(string hubName, uint id, CancellationToken ct = default) =>
        _rpc.CallAsync("DeleteAccess", new JsonObject { ["HubName_str"] = hubName, ["Id_u32"] = id }, ct);
}
