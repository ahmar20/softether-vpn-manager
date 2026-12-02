using SoftEther.App.Core.Storage;
using SoftEther.Rpc.ClientProtocol;
using System.Linq;

namespace SoftEther.App.Core.ViewModels;

public sealed record ClientAccountRowVm(
    string AccountName, string Subtitle, bool Connected, bool StartupAccount,
    string UserName, string ServerName, int Port, string HubName, string DeviceName)
{
    public static ClientAccountRowVm From(ClientAccountRow a) => new(
        a.AccountName,
        $"{a.UserName}@{a.ServerName}\nhub \"{a.HubName}\"" + (a.DeviceName.Length > 0 ? $"\n{a.DeviceName}" : ""),
        a.Connected, a.StartupAccount,
        a.UserName, a.ServerName, a.Port, a.HubName, a.DeviceName);
}

// The VPN Client's accounts list: every saved connection it knows about, with connect/disconnect and
// delete. Mirrors DashboardViewModel's shape on the server side.
public sealed class ClientAccountsViewModel(ClientProfile profile) : ClientScreenViewModel(profile)
{
    private IReadOnlyList<ClientAccountRowVm> _accounts = [];
    private int _adapterCount;

    public IReadOnlyList<ClientAccountRowVm> Accounts { get => _accounts; private set => SetProperty(ref _accounts, value); }

    // Virtual adapter count for the hero stat strip - fetched alongside the accounts every load/refresh
    // (not just when the add/edit form opens) so the header stays current without an extra round trip.
    public int AdapterCount { get => _adapterCount; private set => SetProperty(ref _adapterCount, value); }

    protected override async Task LoadAsync(ClientRpcService service)
    {
        var accounts = await service.ListAccountsAsync();
        Accounts = [.. accounts.Select(ClientAccountRowVm.From)];
        AdapterCount = (await service.ListVLansAsync()).Count;
    }

    public Task<bool> ConnectAsync(string accountName) => WriteAsync(s => s.ConnectAsync(accountName));

    public Task<bool> DisconnectAsync(string accountName) => WriteAsync(s => s.DisconnectAsync(accountName));

    public Task<bool> DeleteAsync(string accountName) => WriteAsync(s => s.DeleteAccountAsync(accountName));

    public Task<bool> CreateAsync(ClientAccountInput account) => WriteAsync(s => s.CreateAccountAsync(account));

    public Task<bool> UpdateAsync(ClientAccountInput account) => WriteAsync(s => s.SetAccountAsync(account));

    public Task<ClientAccountStatus?> LoadStatusAsync(string accountName) =>
        QueryAsync(s => s.GetAccountStatusAsync(accountName));

    // Full detail for pre-filling the edit form - includes the stored credential (hash or plaintext) so
    // editing doesn't force the password to be retyped. Null on failure (status already carries why).
    public Task<ClientAccountDetail?> GetDetailAsync(string accountName) =>
        QueryAsync(s => s.GetAccountAsync(accountName));

    // The virtual adapters available to assign to a connection - fetched fresh each time the add/edit
    // form opens, since adapters can be created/deleted from the separate Network Adapters screen.
    public async Task<IReadOnlyList<ClientVLanRow>> ListAdaptersAsync() => await QueryAsync(s => s.ListVLansAsync()) ?? [];

    public void ForgetClient() => ClientProfileStore.Delete(Profile.Id);
}
