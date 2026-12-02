using SoftEther.App.Core.Storage;
using SoftEther.Rpc.Services;

namespace SoftEther.App.Core.ViewModels;

public sealed record HubRow(string Name, bool Online, string UsersText, string SessionsText)
{
    public static HubRow From(HubSummary h) => new(h.Name, h.Online, $"{h.Users} users", $"{h.Sessions} sessions");
}

public sealed record CapChip(string Name, bool Supported)
{
    public string Icon => Supported ? "\u2713" : "\u2715";
}

// Server dashboard: server info, capabilities, hubs, and the server-level actions.
public sealed class DashboardViewModel(ServerProfile profile) : ScreenViewModel(profile)
{
    private string _productText = "";
    private string _osText = "";
    private string _hostNameText = "";
    private bool _hasInfo;
    private string _roleText = "";
    private bool _showUnavailableCaps;
    private bool _showOpenVpnSstp;
    private bool _showDdns;
    private List<CapChip> _allChips = [];
    private IReadOnlyList<CapChip> _capChips = [];
    private IReadOnlyList<HubRow> _hubs = [];

    public string ProductText { get => _productText; private set => SetProperty(ref _productText, value); }
    public string OsText { get => _osText; private set => SetProperty(ref _osText, value); }
    public string HostNameText { get => _hostNameText; private set => SetProperty(ref _hostNameText, value); }
    public bool HasInfo { get => _hasInfo; private set => SetProperty(ref _hasInfo, value); }
    public string RoleText { get => _roleText; private set => SetProperty(ref _roleText, value); }
    public bool ShowOpenVpnSstp { get => _showOpenVpnSstp; private set => SetProperty(ref _showOpenVpnSstp, value); }
    public bool ShowDdns { get => _showDdns; private set => SetProperty(ref _showDdns, value); }
    public IReadOnlyList<CapChip> CapChips { get => _capChips; private set => SetProperty(ref _capChips, value); }
    public IReadOnlyList<HubRow> Hubs { get => _hubs; private set => SetProperty(ref _hubs, value); }

    // Supported capabilities only by default; this reveals the unsupported ones too.
    public bool ShowUnavailableCaps
    {
        get => _showUnavailableCaps;
        set { if (SetProperty(ref _showUnavailableCaps, value)) RebuildChips(); }
    }

    protected override async Task LoadAsync(ServerService service)
    {
        var info = await service.GetSummaryAsync();
        var hubs = await service.ListHubsAsync();
        var caps = await service.GetCapsAsync();

        ProductText = $"{info.ProductName} {info.Version}";
        OsText = info.Os;
        HostNameText = info.HostName;
        HasInfo = true;

        RoleText = DescribeRole(caps);
        _allChips = BuildChips(caps);
        RebuildChips();

        ShowOpenVpnSstp = caps.GetBool("b_support_openvpn") || caps.GetBool("b_support_sstp");
        ShowDdns = caps.GetBool("b_support_ddns");

        Hubs = [.. hubs.Select(HubRow.From)];
    }

    private void RebuildChips() =>
        CapChips = ShowUnavailableCaps ? [.. _allChips] : [.. _allChips.Where(c => c.Supported)];

    // Role comes from the three mutually exclusive role caps; a missing cap reads as unsupported, never as yes.
    private static string DescribeRole(ServerService.ServerCaps caps) =>
        caps.GetBool("b_cluster_controller") ? "Cluster controller"
        : caps.GetBool("b_cluster_member") ? "Cluster member"
        : caps.GetBool("b_bridge") ? "VPN Bridge"
        : "Standalone server";

    private static List<CapChip> BuildChips(ServerService.ServerCaps caps) =>
    [
        new("SecureNAT", caps.GetBool("b_support_securenat")),
        new("RADIUS", caps.GetBool("b_support_radius")),
        new("Cascade", caps.GetBool("b_support_cascade")),
        new("IPsec", caps.GetBool("b_support_ipsec")),
        new("SSTP", caps.GetBool("b_support_sstp")),
        new("OpenVPN", caps.GetBool("b_support_openvpn")),
        new("DDNS", caps.GetBool("b_support_ddns")),
    ];

    public Task<bool> CreateHubAsync(string name, string? password, uint maxSessions, bool noEnum) =>
        WriteAsync(s => s.CreateHubAsync(name, password, maxSessions, noEnum));

    // OpenVPN / SSTP: read current settings for the dialog, then save.
    public Task<OpenVpnSstpConfig?> LoadOpenVpnSstpAsync() => QueryAsync(s => s.GetOpenVpnSstpConfigAsync());

    public Task<bool> SaveOpenVpnSstpAsync(OpenVpnSstpConfig config) =>
        WriteAsync(s => s.SetOpenVpnSstpConfigAsync(config.OpenVpnEnabled, config.OpenVpnPorts, config.SstpEnabled));

    // One generic sample .ovpn from the server (not per hub); the UI saves or shares the bytes.
    public Task<OpenVpnSampleConfig?> GenerateOpenVpnConfigAsync() => QueryAsync(s => s.MakeOpenVpnConfigFileAsync());

    // Dynamic DNS.
    public Task<DdnsStatus?> LoadDdnsStatusAsync() => QueryAsync(s => s.GetDdnsStatusAsync());

    public Task<bool> ChangeDdnsHostnameAsync(string hostname) => WriteAsync(s => s.ChangeDdnsHostnameAsync(hostname));

    // Changes the server's admin password and keeps the locally saved copy in sync. The cached client
    // still carries the old password, so it is dropped and rebuilt on the next call.
    public async Task<bool> ChangeAdminPasswordAsync(string newPassword)
    {
        var ok = await ActionAsync(s => s.SetServerPasswordAsync(newPassword));
        if (!ok) return false;

        await ProfileStore.SetPasswordAsync(Profile.Id, newPassword);
        ProfileConnector.Forget(Profile.Id);
        Status = "Admin password changed.";
        return true;
    }

    public void ForgetServer() => ProfileStore.Delete(Profile.Id);
}
