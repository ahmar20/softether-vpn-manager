using System.Text.Json.Nodes;

namespace SoftEther.Rpc.Services;

public sealed record TrustedCaSummary(uint Key, string Subject, string Issuer, DateTime? ExpiresUtc);

public sealed partial class ServerService
{
    public async Task<IReadOnlyList<TrustedCaSummary>> ListTrustedCasAsync(string hubName, CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("EnumCa", new JsonObject { ["HubName_str"] = hubName }, ct);
        var list = new List<TrustedCaSummary>();
        if (r?["CAList"] is JsonArray arr)
        {
            foreach (var c in arr)
            {
                if (c is null) continue;
                list.Add(new TrustedCaSummary(
                    c["Key_u32"]?.GetValue<uint>() ?? 0,
                    c["SubjectName_utf"]?.GetValue<string>() ?? "",
                    c["IssuerName_utf"]?.GetValue<string>() ?? "",
                    TryGetDate(c["Expires_dt"])));
            }
        }
        return list;
    }

    public Task AddTrustedCaAsync(string hubName, byte[] certDer, CancellationToken ct = default) =>
        _rpc.CallAsync("AddCa", new JsonObject
        {
            ["HubName_str"] = hubName,
            ["Cert_bin"] = Convert.ToBase64String(certDer)
        }, ct);

    public Task DeleteTrustedCaAsync(string hubName, uint key, CancellationToken ct = default) =>
        _rpc.CallAsync("DeleteCa", new JsonObject { ["HubName_str"] = hubName, ["Key_u32"] = key }, ct);
}
