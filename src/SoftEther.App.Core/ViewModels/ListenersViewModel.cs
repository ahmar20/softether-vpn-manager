using SoftEther.App.Core.Storage;
using SoftEther.Rpc.Services;

namespace SoftEther.App.Core.ViewModels;

public sealed record ListenerRow(int Port, bool Enabled, bool HasError)
{
    // The app's own admin-API port: UIs warn before disabling or deleting it.
    public const int AdminPort = 5555;

    public string Title => $"TCP port {Port}";
    public string StatusText => HasError ? "Error" : (Enabled ? "Enabled" : "Disabled");
    public bool IsAdminPort => Port == AdminPort;

    public static ListenerRow From(ListenerSummary l) => new(l.Port, l.Enabled, l.HasError);
}

public sealed class ListenersViewModel(ServerProfile profile) : ScreenViewModel(profile)
{
    private IReadOnlyList<ListenerRow> _items = [];

    public IReadOnlyList<ListenerRow> Items { get => _items; private set => SetProperty(ref _items, value); }

    protected override async Task LoadAsync(ServerService service)
    {
        var listeners = await service.ListListenersAsync();
        Items = [.. listeners.OrderBy(l => l.Port).Select(ListenerRow.From)];
    }

    public async Task<bool> AddAsync(string? portText)
    {
        if (!int.TryParse(portText, out var port) || port <= 0 || port > 65535)
        {
            Status = "Enter a valid port number.";
            return false;
        }
        return await WriteAsync(s => s.CreateListenerAsync(port, enable: true));
    }

    public Task<bool> SetEnabledAsync(int port, bool enabled) => WriteAsync(s => s.SetListenerEnabledAsync(port, enabled));

    public Task<bool> DeleteAsync(int port) => WriteAsync(s => s.DeleteListenerAsync(port));
}
