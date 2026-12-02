using SoftEther.Rpc.Transport;

namespace SoftEther.App.Core.Storage;

// Centralizes the "load password, re-verify the pinned certificate, build
// an RPC client" sequence used by every screen that talks to a saved
// server, so the cert-pinning safety check lives in exactly one place
// instead of being copy-pasted (and possibly drifting) across pages.
public static class ProfileConnector
{
    // One RPC client (one HttpClient, so one pooled keep-alive TLS connection) per saved
    // server, kept for the life of the app. SoftEther's JSON-RPC is plain HTTPS request/
    // response with the admin password sent as a header, so there's no login session to
    // keep alive - reusing the client just avoids a fresh TLS handshake (plus a separate
    // certificate probe) on every refresh and every action.
    private static readonly Dictionary<Guid, (ServerProfile Profile, SoftEtherRpcClient Client)> _clients = [];
    private static readonly SemaphoreSlim _gate = new(1, 1);

    // Drop and dispose the cached client for a server (profile forgotten, password changed,
    // connection found dead). The next ConnectAsync builds a fresh one.
    public static void Forget(Guid profileId)
    {
        lock (_clients)
        {
            if (_clients.Remove(profileId, out var entry))
                entry.Client.Dispose();
        }
    }

    public sealed record ConnectResult(SoftEtherRpcClient? Client, string? Error)
    {
        public bool Success => Client is not null;
    }

    public static async Task<ConnectResult> ConnectAsync(ServerProfile profile)
    {
        await _gate.WaitAsync();
        try
        {
            lock (_clients)
            {
                if (_clients.TryGetValue(profile.Id, out var cached))
                {
                    var p = cached.Profile;
                    bool same = !cached.Client.IsFaulted
                        && p.Host == profile.Host && p.Port == profile.Port
                        && p.HubName == profile.HubName && p.PinnedCertSha256 == profile.PinnedCertSha256;
                    if (same) return new ConnectResult(cached.Client, null);

                    _clients.Remove(profile.Id);
                    cached.Client.Dispose();
                }
            }

            var result = await CreateAsync(profile);
            if (result.Client is not null)
                lock (_clients) _clients[profile.Id] = (profile, result.Client);
            return result;
        }
        finally { _gate.Release(); }
    }

    private static async Task<ConnectResult> CreateAsync(ServerProfile profile)
    {
        var password = await ProfileStore.GetPasswordAsync(profile.Id);
        if (string.IsNullOrEmpty(password))
            return new ConnectResult(null, "No saved password for this server - re-add it from the server list.");

        ServerCertificateInfo liveCert;
        try
        {
            liveCert = await CertificateProbe.FetchAsync(profile.Host, profile.Port);
        }
        catch (Exception ex)
        {
            return new ConnectResult(null, $"Couldn't reach the server: {ex.Message}");
        }

        // The server's identity must match what was pinned when this
        // profile was created. A mismatch means the certificate changed
        // since then - refuse to send the password rather than silently
        // trusting a different certificate.
        if (!string.Equals(CertificateProbe.Normalize(liveCert.Sha256),
                            CertificateProbe.Normalize(profile.PinnedCertSha256),
                            StringComparison.OrdinalIgnoreCase))
        {
            return new ConnectResult(null,
                "The server's certificate has changed since this profile was trusted. " +
                "Refusing to connect - remove and re-add this server only if you expected this.");
        }

        var client = new SoftEtherRpcClient(new ServerConnectionOptions
        {
            Host = profile.Host,
            Port = profile.Port,
            AdminPassword = password,
            HubName = profile.HubName,
            PinnedCertSha256 = profile.PinnedCertSha256
        });
        return new ConnectResult(client, null);
    }
}
