using SoftEther.Rpc.ClientProtocol;

namespace SoftEther.App.Core.Storage;

// Same "one connection for the app's life" approach as ProfileConnector, but for a VPN Client's
// management socket: a real TCP connection (not pooled HTTP), so a faulted one must be dropped and
// reconnected rather than just retried.
public static class ClientConnector
{
    private static readonly Dictionary<Guid, (ClientProfile Profile, ClientRpcTransport Transport)> _clients = [];
    private static readonly SemaphoreSlim _gate = new(1, 1);

    public static void Forget(Guid profileId)
    {
        ClientRpcTransport? toDispose = null;
        lock (_clients)
        {
            if (_clients.Remove(profileId, out var entry)) toDispose = entry.Transport;
        }
        if (toDispose is not null) _ = toDispose.DisposeAsync().AsTask();
    }

    public sealed record ConnectResult(ClientRpcTransport? Transport, string? Error)
    {
        public bool Success => Transport is not null;
    }

    public static async Task<ConnectResult> ConnectAsync(ClientProfile profile)
    {
        await _gate.WaitAsync();
        try
        {
            ClientRpcTransport? stale = null;
            lock (_clients)
            {
                if (_clients.TryGetValue(profile.Id, out var cached))
                {
                    var p = cached.Profile;
                    var same = !cached.Transport.IsFaulted && p.Host == profile.Host && p.Port == profile.Port;
                    if (same) return new ConnectResult(cached.Transport, null);

                    _clients.Remove(profile.Id);
                    stale = cached.Transport;
                }
            }
            if (stale is not null) await stale.DisposeAsync();

            var result = await CreateAsync(profile);
            if (result.Transport is not null)
                lock (_clients) _clients[profile.Id] = (profile, result.Transport);
            return result;
        }
        finally { _gate.Release(); }
    }

    private static async Task<ConnectResult> CreateAsync(ClientProfile profile)
    {
        var password = await ClientProfileStore.GetPasswordAsync(profile.Id);
        if (string.IsNullOrEmpty(password))
            return new ConnectResult(null, "No saved password for this VPN Client - re-add it from the list.");

        try
        {
            var transport = await ClientRpcTransport.ConnectAsync(profile.Host, profile.Port, password);
            return new ConnectResult(transport, null);
        }
        catch (ClientRpcException ex)
        {
            return new ConnectResult(null, ex.Message);
        }
        catch (Exception ex)
        {
            return new ConnectResult(null, $"Couldn't reach the VPN Client: {ex.Message}");
        }
    }
}
