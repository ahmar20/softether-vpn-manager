using SoftEther.Rpc.Transport;
using System.Text.Json.Nodes;

namespace SoftEther.Rpc.Services;

public sealed record HubLogSettings(bool SaveSecurityLog, bool SavePacketLog);
public sealed record LogFileSummary(string FilePath, uint FileSizeBytes, DateTime? UpdatedUtc);

public sealed partial class ServerService
{
    public async Task<HubLogSettings> GetHubLogAsync(string hubName, CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("GetHubLog", new JsonObject { ["HubName_str"] = hubName }, ct)
            ?? throw new RpcException(-1, "No result");
        return new HubLogSettings(
            r["SaveSecurityLog_bool"]?.GetValue<bool>() ?? false,
            r["SavePacketLog_bool"]?.GetValue<bool>() ?? false);
    }

    // SetHubLog's VpnRpcHubLog also carries SecurityLogSwitchType_u32,
    // PacketLogSwitchType_u32 and a 16-entry PacketLogConfig_u32 array that
    // this app doesn't expose yet; GetHubLog is called first and only the
    // two save-flags are changed, so the rest of the server's existing
    // settings round-trip unchanged rather than being silently reset.
    public async Task SetHubLogAsync(string hubName, bool saveSecurityLog, bool savePacketLog, CancellationToken ct = default)
    {
        var current = await _rpc.CallAsync("GetHubLog", new JsonObject { ["HubName_str"] = hubName }, ct)
            ?? throw new RpcException(-1, "No result");

        var parms = current.DeepClone()!.AsObject();
        parms["HubName_str"] = hubName;
        parms["SaveSecurityLog_bool"] = saveSecurityLog;
        parms["SavePacketLog_bool"] = savePacketLog;

        await _rpc.CallAsync("SetHubLog", parms, ct);
    }

    public async Task<IReadOnlyList<LogFileSummary>> ListLogFilesAsync(CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("EnumLogFile", null, ct);
        var list = new List<LogFileSummary>();
        if (r?["LogFiles"] is JsonArray arr)
        {
            foreach (var l in arr)
            {
                if (l is null) continue;
                list.Add(new LogFileSummary(
                    l["FilePath_str"]?.GetValue<string>() ?? "",
                    l["FileSize_u32"]?.GetValue<uint>() ?? 0,
                    TryGetDate(l["UpdatedTime_dt"])));
            }
        }
        return list;
    }

    // Reads a log file in chunks via repeated ReadLogFile calls (the RPC's
    // own paging mechanism), capped at 256KB so a huge log can't stall the
    // UI or blow up memory on a phone - enough for "what happened recently".
    public async Task<string> ReadLogFileTextAsync(string filePath, CancellationToken ct = default)
    {
        const int maxBytes = 256 * 1024;
        using var mem = new MemoryStream();
        uint offset = 0;

        while (mem.Length < maxBytes)
        {
            var parms = new JsonObject { ["FilePath_str"] = filePath, ["Offset_u32"] = offset };
            var r = await _rpc.CallAsync("ReadLogFile", parms, ct);
            var b64 = r?["Buffer_bin"]?.GetValue<string>();
            if (string.IsNullOrEmpty(b64)) break;

            var chunk = Convert.FromBase64String(b64);
            if (chunk.Length == 0) break;

            mem.Write(chunk, 0, chunk.Length);
            offset += (uint)chunk.Length;
        }

        return System.Text.Encoding.UTF8.GetString(mem.ToArray());
    }
}
