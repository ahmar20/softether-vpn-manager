using SoftEther.App.Core.Storage;
using SoftEther.Rpc.Services;

namespace SoftEther.App.Core.ViewModels;

public sealed record ConnectionRow(string Name, string Title, string Address, string ConnectedText, bool IsThisDevice)
{
    // "This device" is a best-effort guess: the server only reports the source IP it saw, so this
    // matches it against the device's own addresses. It can be wrong behind NAT.
    public static ConnectionRow From(ConnectionSummary c, IReadOnlySet<string> localIps) => new(
        c.Name,
        string.IsNullOrEmpty(c.Hostname) ? c.Ip : c.Hostname,
        $"{c.Ip}:{c.Port}",
        c.ConnectedUtc is { } t ? $"connected {t.ToLocalTime():t}" : "",
        localIps.Contains(c.Ip));
}

public sealed class ConnectionsViewModel(ServerProfile profile) : ScreenViewModel(profile)
{
    private IReadOnlyList<ConnectionRow> _items = [];

    public IReadOnlyList<ConnectionRow> Items { get => _items; private set => SetProperty(ref _items, value); }

    protected override async Task LoadAsync(ServerService service)
    {
        var connections = await service.ListConnectionsAsync();
        var localIps = GetLocalIpAddresses();
        Items = [.. connections.Select(c => ConnectionRow.From(c, localIps))];
    }

    public Task<bool> DisconnectAsync(string connectionName) => WriteAsync(s => s.DisconnectConnectionAsync(connectionName));

    private static HashSet<string> GetLocalIpAddresses()
    {
        var set = new HashSet<string>();
        try
        {
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                foreach (var addr in ni.GetIPProperties().UnicastAddresses)
                    set.Add(addr.Address.ToString());
            }
        }
        catch
        {
            // Best effort only - the "this device" badge just won't show if this fails.
        }
        return set;
    }
}
