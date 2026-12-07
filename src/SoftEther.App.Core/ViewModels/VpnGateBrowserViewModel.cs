using CommunityToolkit.Mvvm.ComponentModel;
using SoftEther.App.Core.Storage;
using SoftEther.App.Core.VpnGate;
using SoftEther.Rpc.ClientProtocol;
using System.Linq;

namespace SoftEther.App.Core.ViewModels;

// Browses VPN Gate's public server list and imports a chosen one as a connection account on one saved
// VPN Client. Deliberately NOT a ClientScreenViewModel: fetching the list is a plain HTTPS call with no
// VPN Client involved at all, so forcing it through that base's "connect to the client first" LoadAsync
// would open a pointless management-socket connection on every refresh. Only ImportAsync talks to the
// VPN Client, and it does so directly.
//
// Hub/user/password are VPN Gate's own fixed convention, not a guess: activating the VPN Gate extension
// on a SoftEther server creates a Virtual Hub literally named "VPNGATE" containing one anonymous-attribute
// user named "vpn" (SoftEther's own docs: https://www.softether.org - "What is different between..."),
// and vpngate.net's own connect guide gives the matching password "vpn". That user authenticates with
// SoftEther's own "Standard Password" scheme (the client hashes the password before anything goes on the
// wire) - not "Plain Password" (sent as cleartext, meant for RADIUS/NT-backed hubs), which is what an
// earlier version of this importer used and is believed to be why some servers rejected the import outright
// even with the right host/port/hub. Some servers are still fussy about a manual (non-plugin) connection
// for reasons beyond these fields - that's a VPN Gate/SoftEther client quirk, not something this app can
// smooth over, so a failed import should be read as "try a different server" rather than a bug in these
// defaults.
public sealed class VpnGateBrowserViewModel(ClientProfile clientProfile) : ObservableObject
{
    public const string HubName = "VPNGATE";
    public const string Username = "vpn";
    public const string Password = "vpn";

    private bool _isBusy;
    private bool _isInitialLoading;
    private bool _hasLoadedOnce;
    private string _status = "";
    private IReadOnlyList<VpnGateServer> _servers = [];

    public bool IsBusy { get => _isBusy; private set => SetProperty(ref _isBusy, value); }
    public bool IsInitialLoading { get => _isInitialLoading; private set => SetProperty(ref _isInitialLoading, value); }
    public bool HasLoadedOnce { get => _hasLoadedOnce; private set => SetProperty(ref _hasLoadedOnce, value); }

    public string Status
    {
        get => _status;
        private set { if (SetProperty(ref _status, value)) OnPropertyChanged(nameof(HasStatus)); }
    }

    public bool HasStatus => _status.Length > 0;

    // Best (most-used, best-scoring) servers first - VPN Gate's own score already weighs uptime, ping
    // and throughput together, so it is a reasonable "most likely to actually work" ordering.
    public IReadOnlyList<VpnGateServer> Servers { get => _servers; private set => SetProperty(ref _servers, value); }

    public async Task RefreshAsync()
    {
        if (!HasLoadedOnce) IsInitialLoading = true; else IsBusy = true;
        try
        {
            var servers = await VpnGateCatalog.FetchAsync();
            // Drop servers whose OpenVPN config offered no TCP-tagged "remote" line - SoftEther's own
            // protocol is TCP-only, so there is no port this app could actually use for them at all.
            Servers = [.. servers.Where(s => s.BestTcpPort is not null).OrderByDescending(s => s.Score)];
            Status = "";
        }
        catch (Exception ex)
        {
            Status = $"Couldn't fetch the VPN Gate list: {ex.Message}";
        }
        finally
        {
            HasLoadedOnce = true;
            IsInitialLoading = false;
            IsBusy = false;
        }
    }

    // The ports to offer in the import form's picker - every TCP-tagged "remote" line the server's
    // OpenVPN config had (UDP ones are left out entirely; see RefreshAsync, which already drops any
    // server with no TCP endpoint at all, so this is never empty).
    public static IReadOnlyList<(int Port, string Label)> PortChoices(VpnGateServer server) =>
        [.. server.Endpoints
            .Where(e => e.Protocol == VpnGateTransport.Tcp)
            .Select(e => (e.Port, $"{e.Port} (TCP)"))];

    // Imports one server as a new connection account on the VPN Client this browser was opened for, using
    // the port the user picked from PortChoices (not necessarily server.BestTcpPort - the import form lets
    // them override it).
    public async Task<bool> ImportAsync(VpnGateServer server, string accountName, int port)
    {
        IsBusy = true;
        try
        {
            var connect = await ClientConnector.ConnectAsync(clientProfile);
            if (connect.Transport is null)
            {
                Status = connect.Error ?? "Couldn't reach the VPN Client.";
                return false;
            }

            var input = new ClientAccountInput(
                accountName, server.DisplayHost, port, HubName,
                ClientAuthType.Password, Username, Password,
                UseEncrypt: true, UseCompress: true, CheckServerCert: false);

            await new ClientRpcService(connect.Transport).CreateAccountAsync(input);
            Status = "";
            return true;
        }
        catch (ClientRpcException ex)
        {
            Status = $"The VPN Client rejected it: {ex.Message}";
            return false;
        }
        catch (Exception ex)
        {
            Status = $"Couldn't import: {ex.Message}";
            return false;
        }
        finally { IsBusy = false; }
    }
}
