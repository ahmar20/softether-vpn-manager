using SoftEther.Rpc.Transport;
using System.Text.Json.Nodes;

namespace SoftEther.Rpc.Services;

// CreateHub/SetHub/GetHub all share the VpnRpcCreateHub request/response
// shape per the real stubs. Only the Standalone hub type is exposed here -
// FarmStatic/FarmDynamic are cluster-only and explicitly out of scope for
// a home-router app (see the project notes on cluster/farm features).
public sealed record HubDetail(
    string Name, bool Online, uint MaxSessions, bool NoEnum);

public sealed partial class ServerService
{
    public async Task<HubDetail> GetHubAsync(string hubName, CancellationToken ct = default)
    {
        var parms = new JsonObject { ["HubName_str"] = hubName };
        var r = await _rpc.CallAsync("GetHub", parms, ct) ?? throw new RpcException(-1, "No result");
        return new HubDetail(
            r["HubName_str"]?.GetValue<string>() ?? hubName,
            r["Online_bool"]?.GetValue<bool>() ?? false,
            r["MaxSession_u32"]?.GetValue<uint>() ?? 0,
            r["NoEnum_bool"]?.GetValue<bool>() ?? false);
    }

    public Task CreateHubAsync(string hubName, string? adminPassword, uint maxSessions, bool noEnum, CancellationToken ct = default)
    {
        var parms = new JsonObject
        {
            ["HubName_str"] = hubName,
            ["AdminPasswordPlainText_str"] = adminPassword ?? "",
            ["Online_bool"] = true,
            ["MaxSession_u32"] = maxSessions,
            ["NoEnum_bool"] = noEnum,
            ["HubType_u32"] = 0 // Standalone
        };
        return _rpc.CallAsync("CreateHub", parms, ct);
    }

    // AdminPasswordPlainText_str left empty means "don't change the password"
    // on an update, per the field's own doc comment in VpnRpcCreateHub.
    public Task SetHubAsync(string hubName, string? newAdminPassword, uint maxSessions, bool noEnum, bool online, CancellationToken ct = default)
    {
        var parms = new JsonObject
        {
            ["HubName_str"] = hubName,
            ["AdminPasswordPlainText_str"] = newAdminPassword ?? "",
            ["Online_bool"] = online,
            ["MaxSession_u32"] = maxSessions,
            ["NoEnum_bool"] = noEnum,
            ["HubType_u32"] = 0
        };
        return _rpc.CallAsync("SetHub", parms, ct);
    }

    public Task DeleteHubAsync(string hubName, CancellationToken ct = default) =>
        _rpc.CallAsync("DeleteHub", new JsonObject { ["HubName_str"] = hubName }, ct);

    public Task SetHubOnlineAsync(string hubName, bool online, CancellationToken ct = default) =>
        _rpc.CallAsync("SetHubOnline", new JsonObject { ["HubName_str"] = hubName, ["Online_bool"] = online }, ct);
}
