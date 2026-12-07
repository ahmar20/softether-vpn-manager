using SoftEther.App.Core.Storage;
using SoftEther.Rpc.ClientProtocol;
using System.Linq;

namespace SoftEther.App.Core.ViewModels;

public sealed record ClientAccountRowVm(
    string AccountName, string Subtitle, bool Connected, bool StartupAccount,
    string UserName, string ServerName, int Port, string HubName, string DeviceName,
    string? LiveStatusText)
{
    public static ClientAccountRowVm From(ClientAccountRow a, ClientSessionStatus? liveStatus) => new(
        a.AccountName,
        $"{a.UserName}@{a.ServerName}\nhub \"{a.HubName}\"" + (a.DeviceName.Length > 0 ? $"\n{a.DeviceName}" : ""),
        a.Connected, a.StartupAccount,
        a.UserName, a.ServerName, a.Port, a.HubName, a.DeviceName,
        FormatLiveStatus(a, liveStatus));

    // Shown only in the window between issuing Connect and the session reaching Established (Connected
    // still false, but a live SessionStatus is being polled) - mirrors the status the official Windows
    // Client Manager's own account list shows while negotiating. Once Connected flips true, the row's
    // existing "online" dot and switch already say everything needed, so no live text is shown then.
    private static string? FormatLiveStatus(ClientAccountRow a, ClientSessionStatus? liveStatus)
    {
        if (a.Connected || liveStatus is null) return null;
        return liveStatus switch
        {
            ClientSessionStatus.Connecting => "Connecting…",
            ClientSessionStatus.Negotiation => "Negotiating…",
            ClientSessionStatus.Auth => "Authenticating…",
            ClientSessionStatus.Retry => "Retrying…",
            _ => null,
        };
    }
}

// The VPN Client's accounts list: every saved connection it knows about, with connect/disconnect and
// delete. Mirrors DashboardViewModel's shape on the server side.
public sealed class ClientAccountsViewModel(ClientProfile profile) : ClientScreenViewModel(profile)
{
    // How long a Connect's background status poll keeps checking before giving up and leaving the row
    // as the next full reload shows it - a server stuck mid-negotiation forever shouldn't poll forever.
    private const int MaxPollSeconds = 45;

    private IReadOnlyList<ClientAccountRow> _rawAccounts = [];
    private readonly Dictionary<string, ClientSessionStatus> _liveStatus = [];
    private readonly Dictionary<string, CancellationTokenSource> _pollTokens = [];

    private IReadOnlyList<ClientAccountRowVm> _accounts = [];
    private int _adapterCount;

    public IReadOnlyList<ClientAccountRowVm> Accounts { get => _accounts; private set => SetProperty(ref _accounts, value); }

    // Virtual adapter count for the hero stat strip - fetched alongside the accounts every load/refresh
    // (not just when the add/edit form opens) so the header stays current without an extra round trip.
    public int AdapterCount { get => _adapterCount; private set => SetProperty(ref _adapterCount, value); }

    protected override async Task LoadAsync(ClientRpcService service)
    {
        _rawAccounts = await service.ListAccountsAsync();
        RebuildAccounts();
        AdapterCount = (await service.ListVLansAsync()).Count;
    }

    private void RebuildAccounts() => Accounts =
        [.. _rawAccounts.Select(a => ClientAccountRowVm.From(a, _liveStatus.TryGetValue(a.AccountName, out var s) ? s : null))];

    public async Task<bool> ConnectAsync(string accountName)
    {
        CancelPoll(accountName);
        var ok = await WriteAsync(s => s.ConnectAsync(accountName));
        if (ok) StartPolling(accountName);
        return ok;
    }

    public async Task<bool> DisconnectAsync(string accountName)
    {
        CancelPoll(accountName);
        _liveStatus.Remove(accountName);
        return await WriteAsync(s => s.DisconnectAsync(accountName));
    }

    public Task<bool> DeleteAsync(string accountName)
    {
        CancelPoll(accountName);
        _liveStatus.Remove(accountName);
        return WriteAsync(s => s.DeleteAccountAsync(accountName));
    }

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

    private void CancelPoll(string accountName)
    {
        if (_pollTokens.Remove(accountName, out var cts)) cts.Cancel();
    }

    private void StartPolling(string accountName)
    {
        var cts = new CancellationTokenSource();
        _pollTokens[accountName] = cts;
        // Seed "Connecting…" immediately so the row updates the instant the switch is flipped, rather
        // than waiting up to a second for the first poll tick below to land.
        _liveStatus[accountName] = ClientSessionStatus.Connecting;
        RebuildAccounts();
        _ = PollConnectingStatusAsync(accountName, cts.Token);
    }

    // Polls GetAccountStatus roughly once a second - the same call the account's own "Status" dialog
    // uses - until the session reaches Established (fully connected) or Idle (gave up), the VPN Client
    // can't be reached, MaxPollSeconds is hit, or this poll is cancelled by a newer Connect/Disconnect on
    // the same account. A full RefreshAsync() at the end (skipped if cancelled - the action that cancelled
    // this poll already triggers its own reload) picks up the final Connected/traffic state.
    private async Task PollConnectingStatusAsync(string accountName, CancellationToken ct)
    {
        try
        {
            for (var i = 0; i < MaxPollSeconds; i++)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), ct);

                var status = await QueryAsync(s => s.GetAccountStatusAsync(accountName));
                if (ct.IsCancellationRequested) return;
                if (status is null) break;
                if (status.SessionStatus is ClientSessionStatus.Established or ClientSessionStatus.Idle) break;

                _liveStatus[accountName] = status.SessionStatus;
                RebuildAccounts();
            }
        }
        catch (OperationCanceledException) { /* superseded by a newer Connect/Disconnect - that call owns cleanup */ }
        finally
        {
            if (!ct.IsCancellationRequested)
            {
                _liveStatus.Remove(accountName);
                _pollTokens.Remove(accountName);
                await RefreshAsync();
            }
        }
    }
}
