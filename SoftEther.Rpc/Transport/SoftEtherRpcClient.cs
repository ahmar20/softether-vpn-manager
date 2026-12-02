using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json.Nodes;

namespace SoftEther.Rpc.Transport;

public sealed class RpcException(int code, string message) : Exception(message)
{
    public int Code { get; } = code;
}

public sealed class ServerConnectionOptions
{
    public required string Host { get; init; }
    public int Port { get; init; } = 5555;
    public required string AdminPassword { get; init; }
    // Null means server admin mode. Set to a hub name for hub admin mode.
    public string? HubName { get; init; }
    // SHA-256 fingerprint the user accepted, hex, colons optional. Required.
    public required string PinnedCertSha256 { get; init; }
}

public sealed class SoftEtherRpcClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly ServerConnectionOptions _opt;
    private int _nextId = 1;

    // Set when a request failed at the transport level (network drop, timeout, TLS/pin failure),
    // so the owner can discard this client and build a fresh one.
    public bool IsFaulted { get; private set; }

    // Filled in when a certificate is seen, so the UI can offer to pin it.
    public string? LastSeenCertSha256 { get; private set; }

    public SoftEtherRpcClient(ServerConnectionOptions options)
    {
        _opt = options;
        var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = ValidateCertificate
        };
        _http = new HttpClient(handler)
        {
            BaseAddress = new Uri($"https://{options.Host}:{options.Port}/api/"),
            Timeout = TimeSpan.FromSeconds(15)
        };
        _http.DefaultRequestHeaders.Add("X-VPNADMIN-PASSWORD", options.AdminPassword);
        if (!string.IsNullOrEmpty(options.HubName))
            _http.DefaultRequestHeaders.Add("X-VPNADMIN-HUBNAME", options.HubName);
    }

    private bool ValidateCertificate(HttpRequestMessage req, X509Certificate2? cert,
                                      X509Chain? chain, SslPolicyErrors errors)
    {
        if (cert is null) return false;
        LastSeenCertSha256 = cert.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256);
        return string.Equals(LastSeenCertSha256,
                              CertificateProbe.Normalize(_opt.PinnedCertSha256),
                              StringComparison.OrdinalIgnoreCase);
    }

    public async Task<JsonNode?> CallAsync(string method, JsonObject? parameters = null,
                                            CancellationToken ct = default)
    {
        var body = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = Interlocked.Increment(ref _nextId).ToString(),
            ["method"] = method,
            ["params"] = parameters ?? []
        };

        using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        HttpResponseMessage resp;
        try
        {
            resp = await _http.PostAsync("", content, ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            IsFaulted = true;
            throw;
        }
        using var response = resp;

        var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        var root = JsonNode.Parse(text) ?? throw new RpcException(-1, "Empty response");

        if (root["error"] is JsonNode err)
            throw new RpcException(err["code"]?.GetValue<int>() ?? -1,
                                    err["message"]?.GetValue<string>() ?? "Unknown RPC error");

        return root["result"];
    }

    public void Dispose() => _http.Dispose();
}
