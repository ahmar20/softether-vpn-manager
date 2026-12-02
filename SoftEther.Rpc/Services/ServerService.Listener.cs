using System.Text.Json.Nodes;

namespace SoftEther.Rpc.Services;

// CreateListener/DeleteListener/EnableListener all take the same shape
// (VpnRpcListener: Port_u32 + Enable_bool) per the real C# stubs.
public sealed record ListenerSummary(int Port, bool Enabled, bool HasError);

public sealed partial class ServerService
{
    public async Task<IReadOnlyList<ListenerSummary>> ListListenersAsync(CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("EnumListener", null, ct);
        var list = new List<ListenerSummary>();
        if (r?["ListenerList"] is JsonArray arr)
        {
            foreach (var l in arr)
            {
                if (l is null) continue;
                list.Add(new ListenerSummary(
                    (int)(l["Ports_u32"]?.GetValue<uint>() ?? 0),
                    l["Enables_bool"]?.GetValue<bool>() ?? false,
                    l["Errors_bool"]?.GetValue<bool>() ?? false));
            }
        }
        return list;
    }

    public Task CreateListenerAsync(int port, bool enable, CancellationToken ct = default) =>
        _rpc.CallAsync("CreateListener", new JsonObject { ["Port_u32"] = port, ["Enable_bool"] = enable }, ct);

    public Task DeleteListenerAsync(int port, CancellationToken ct = default) =>
        _rpc.CallAsync("DeleteListener", new JsonObject { ["Port_u32"] = port }, ct);

    public Task SetListenerEnabledAsync(int port, bool enable, CancellationToken ct = default) =>
        _rpc.CallAsync("EnableListener", new JsonObject { ["Port_u32"] = port, ["Enable_bool"] = enable }, ct);
}
