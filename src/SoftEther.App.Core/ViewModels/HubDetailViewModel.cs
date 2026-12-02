using SoftEther.App.Core.Storage;
using SoftEther.Rpc.Services;
using SoftEther.Rpc.Transport;

namespace SoftEther.App.Core.ViewModels;

public sealed record UserRow(string Name, string GroupText, string LastLoginText, string ExpiresText, string LoginsText, string DeniedSuffix)
{
    public static UserRow From(UserSummary u) => new(
        u.Name,
        string.IsNullOrEmpty(u.GroupName) ? "" : $"Group: {u.GroupName}",
        u.LastLoginUtc is { } last ? $"Last login: {last.ToLocalTime():g}" : "Never logged in",
        u.ExpiresUtc is { } exp ? $"Expires: {exp.ToLocalTime():g}" : "",
        $"{u.NumLogins} logins",
        u.DenyAccess ? "  (access denied)" : "");
}

// RawName is the session's RPC-level name (needed to disconnect it); Username can be blank for some session types.
public sealed record SessionRow(string RawName, string Username, string ClientInfo, string TransferredText, string TcpText, string SinceText)
{
    public static SessionRow From(SessionSummary s) => new(
        s.Name,
        string.IsNullOrEmpty(s.Username) ? s.Name : s.Username,
        string.IsNullOrEmpty(s.ClientIp) ? s.Hostname : $"{s.Hostname} ({s.ClientIp})",
        $"{FormatBytes(s.PacketSize)} transferred",
        $"{s.CurrentTcp} TCP connections",
        s.CreatedUtc is { } created ? $"Connected since {created.ToLocalTime():g}" : "");

    private static string FormatBytes(ulong bytes)
    {
        double b = bytes;
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var i = 0;
        while (b >= 1024 && i < units.Length - 1) { b /= 1024; i++; }
        return $"{b:0.#} {units[i]}";
    }
}

// Hub detail: hub state, which optional sections this server supports, live sessions and users.
public sealed class HubDetailViewModel(ServerProfile profile, string hubName) : HubScreenViewModel(profile, hubName)
{
    private bool _online;
    private uint _maxSessions;
    private bool _noEnum;
    private bool _showRadius;
    private bool _showSecureNat;
    private bool _showCascade;
    private string _sessionsHeader = "Sessions";
    private IReadOnlyList<SessionRow> _sessions = [];
    private IReadOnlyList<UserRow> _users = [];

    public bool Online { get => _online; private set => SetProperty(ref _online, value); }
    public uint MaxSessions { get => _maxSessions; private set => SetProperty(ref _maxSessions, value); }
    public bool NoEnum { get => _noEnum; private set => SetProperty(ref _noEnum, value); }
    public bool ShowRadius { get => _showRadius; private set => SetProperty(ref _showRadius, value); }
    public bool ShowSecureNat { get => _showSecureNat; private set => SetProperty(ref _showSecureNat, value); }
    public bool ShowCascade { get => _showCascade; private set => SetProperty(ref _showCascade, value); }
    public string SessionsHeader { get => _sessionsHeader; private set => SetProperty(ref _sessionsHeader, value); }
    public IReadOnlyList<SessionRow> Sessions { get => _sessions; private set => SetProperty(ref _sessions, value); }
    public IReadOnlyList<UserRow> Users { get => _users; private set => SetProperty(ref _users, value); }

    protected override async Task LoadAsync(ServerService service)
    {
        var hub = await service.GetHubAsync(HubName);
        Online = hub.Online;
        MaxSessions = hub.MaxSessions;
        NoEnum = hub.NoEnum;

        var caps = await service.GetCapsAsync();
        ShowRadius = caps.GetBool("b_support_radius");
        ShowSecureNat = caps.GetBool("b_support_securenat");
        ShowCascade = caps.GetBool("b_support_cascade");

        var sessions = await service.ListSessionsAsync(HubName);
        var users = await service.ListUsersAsync(HubName);

        SessionsHeader = sessions.Count > 0 ? $"Sessions ({sessions.Count})" : "Sessions";
        Sessions = [.. sessions.Select(SessionRow.From)];
        Users = [.. users.Select(UserRow.From)];
    }

    // Hub settings. Online state is kept as it is while editing the other fields.
    public Task<bool> EditHubAsync(string name, string? newPassword, uint maxSessions, bool noEnum) =>
        WriteAsync(s => s.SetHubAsync(name, newPassword, maxSessions, noEnum, online: Online));

    public Task<bool> SetOnlineAsync(bool online) => WriteAsync(s => s.SetHubOnlineAsync(HubName, online));

    // The UI confirms by having the user type the hub name; call this only after that matches.
    public Task<bool> DeleteHubAsync() => ActionAsync(s => s.DeleteHubAsync(HubName));

    public void ReportError(string message) => Status = message;

    // SecureNAT: null when it is not enabled on this hub (the server answers with an error then).
    public async Task<SecureNatStatus?> LoadSecureNatStatusAsync()
    {
        SecureNatStatus? status = null;
        await ActionAsync(async s =>
        {
            try { status = await s.GetSecureNatStatusAsync(HubName); }
            catch (RpcException) { status = null; }
        });
        return status;
    }

    public Task<bool> SetSecureNatAsync(bool enable) =>
        WriteAsync(s => enable ? s.EnableSecureNatAsync(HubName) : s.DisableSecureNatAsync(HubName));

    // RADIUS.
    public Task<RadiusSettings?> LoadRadiusAsync() => QueryAsync(s => s.GetHubRadiusAsync(HubName));

    public Task<bool> SaveRadiusAsync(RadiusSettings radius) =>
        WriteAsync(s => s.SetHubRadiusAsync(HubName, radius.ServerName, radius.Port, radius.Secret, radius.RetryIntervalSeconds));

    // Sessions and users.
    public Task<bool> DisconnectSessionAsync(string rawSessionName) => WriteAsync(s => s.DeleteSessionAsync(HubName, rawSessionName));

    public Task<ServerService.UserDetail?> LoadUserAsync(string userName) => QueryAsync(s => s.GetUserAsync(HubName, userName));

    public Task<bool> DeleteUserAsync(string userName) => WriteAsync(s => s.DeleteUserAsync(HubName, userName));
}
