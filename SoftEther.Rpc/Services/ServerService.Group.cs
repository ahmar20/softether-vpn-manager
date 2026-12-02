using SoftEther.Rpc.Transport;
using System.Text.Json.Nodes;

namespace SoftEther.Rpc.Services;

public sealed record GroupSummary(string Name, string RealName, string Note, int NumUsers, bool DenyAccess);
public sealed record GroupDetail(string Name, string RealName, string Note);

public sealed partial class ServerService
{
    public async Task<IReadOnlyList<GroupSummary>> ListGroupsAsync(string hubName, CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("EnumGroup", new JsonObject { ["HubName_str"] = hubName }, ct);
        var list = new List<GroupSummary>();
        if (r?["GroupList"] is JsonArray arr)
        {
            foreach (var g in arr)
            {
                if (g is null) continue;
                list.Add(new GroupSummary(
                    g["Name_str"]?.GetValue<string>() ?? "",
                    g["Realname_utf"]?.GetValue<string>() ?? "",
                    g["Note_utf"]?.GetValue<string>() ?? "",
                    (int)(g["NumUsers_u32"]?.GetValue<uint>() ?? 0),
                    g["DenyAccess_bool"]?.GetValue<bool>() ?? false));
            }
        }
        return list;
    }

    public async Task<GroupDetail> GetGroupAsync(string hubName, string groupName, CancellationToken ct = default)
    {
        var parms = new JsonObject { ["HubName_str"] = hubName, ["Name_str"] = groupName };
        var r = await _rpc.CallAsync("GetGroup", parms, ct) ?? throw new RpcException(-1, "No result");
        return new GroupDetail(
            r["Name_str"]?.GetValue<string>() ?? groupName,
            r["Realname_utf"]?.GetValue<string>() ?? "",
            r["Note_utf"]?.GetValue<string>() ?? "");
    }

    // CreateGroup/SetGroup both use the identical request shape (VpnRpcSetGroup),
    // same pattern as CreateUser/SetUser. The ~30 policy:* fields are left at
    // server defaults (UsePolicy_bool unset) - same scope cut as user policy.
    private static JsonObject BuildGroupParams(string hubName, string name, string realName, string note) => new()
    {
        ["HubName_str"] = hubName,
        ["Name_str"] = name,
        ["Realname_utf"] = realName,
        ["Note_utf"] = note
    };

    public Task CreateGroupAsync(string hubName, string name, string realName, string note, CancellationToken ct = default) =>
        _rpc.CallAsync("CreateGroup", BuildGroupParams(hubName, name, realName, note), ct);

    public Task SetGroupAsync(string hubName, string name, string realName, string note, CancellationToken ct = default) =>
        _rpc.CallAsync("SetGroup", BuildGroupParams(hubName, name, realName, note), ct);

    // DeleteGroup reuses the DeleteUser request shape (HubName_str + Name_str).
    public Task DeleteGroupAsync(string hubName, string groupName, CancellationToken ct = default) =>
        _rpc.CallAsync("DeleteGroup", new JsonObject { ["HubName_str"] = hubName, ["Name_str"] = groupName }, ct);
}
