using SoftEther.App.Core.Storage;
using SoftEther.Rpc.Services;

namespace SoftEther.App.Core.ViewModels;

public sealed record CascadeLinkRow(string AccountName, string Subtitle, string ToggleText, bool Online)
{
    public static CascadeLinkRow From(CascadeLinkSummary c) => new(
        c.AccountName,
        $"{c.Hostname} -> hub \"{c.TargetHubName}\"",
        c.Online ? "Take offline" : "Bring online",
        c.Online);
}

public sealed record CascadeLinkInput(string AccountName, string Host, int Port, string RemoteHub, string Username, string Password);

public sealed class CascadeLinksViewModel(ServerProfile profile, string hubName) : HubScreenViewModel(profile, hubName)
{
    private IReadOnlyList<CascadeLinkRow> _items = [];

    public IReadOnlyList<CascadeLinkRow> Items { get => _items; private set => SetProperty(ref _items, value); }

    protected override async Task LoadAsync(ServerService service)
    {
        var links = await service.ListCascadeLinksAsync(HubName);
        Items = [.. links.Select(CascadeLinkRow.From)];
    }

    public Task<bool> CreateAsync(CascadeLinkInput link) =>
        WriteAsync(s => s.CreateCascadeLinkAsync(
            HubName, link.AccountName, link.Host, link.Port, link.RemoteHub, link.Username, link.Password, online: true));

    public Task<bool> SetOnlineAsync(string accountName, bool online) =>
        WriteAsync(s => s.SetCascadeLinkOnlineAsync(HubName, accountName, online));

    public Task<bool> DeleteAsync(string accountName) => WriteAsync(s => s.DeleteCascadeLinkAsync(HubName, accountName));
}
