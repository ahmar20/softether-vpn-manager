using System.Text.Json.Nodes;
using SoftEther.Rpc.Transport;

namespace SoftEther.Rpc.Services;

public sealed record ServerSummary(string ProductName, string Version, string HostName, string Os);
public sealed record HubSummary(string Name, bool Online, int Users, int Sessions);

public sealed record UserSummary(
    string Name, string GroupName, string RealName, string Note,
    int NumLogins, DateTime? LastLoginUtc, bool DenyAccess, DateTime? ExpiresUtc);

public sealed record SessionSummary(
    string Name, string Username, string ClientIp, string Hostname,
    int CurrentTcp, ulong PacketSize, DateTime? CreatedUtc, DateTime? LastCommUtc);

public sealed partial class ServerService(SoftEtherRpcClient rpc)
{
    private readonly SoftEtherRpcClient _rpc = rpc;

    // Sets the VPN Server's own administrator password (server-wide, not
    // per-hub) - confirmed against the official JSON-RPC readme: a single
    // PlainTextPassword_str field, no HubName. Only meaningful for a
    // profile connected in full server-admin mode (HubName not set), which
    // is the only mode this app currently creates via Add Server.
    public Task SetServerPasswordAsync(string plainTextPassword, CancellationToken ct = default)
    {
        var parms = new JsonObject { ["PlainTextPassword_str"] = plainTextPassword };
        return _rpc.CallAsync("SetServerPassword", parms, ct);
    }

    // GetCaps is the server's own, live-reported feature capability list -
    // confirmed against the actual SoftEtherVPN source (src/Cedar/Server.c,
    // GetServerCapsMain): features like SecureNAT/RADIUS/IPsec/SSTP/OpenVPN/
    // cascade links are gated there by server role (standalone vs bridge vs
    // cluster member), not by any "edition" label. There is no separate
    // "Stable Edition" build of the open-source server - "Developer Edition"
    // in GetServerInfo's ServerProductName_str is a fixed string baked into
    // every open-source build, not a feature gate. GetCaps is the correct,
    // future-proof thing to check before showing a feature, and every
    // caps-gated screen this app adds later should read from here rather
    // than parsing ServerProductName_str.
    public sealed class ServerCaps(IReadOnlyDictionary<string, uint> values)
    {
        private readonly IReadOnlyDictionary<string, uint> _values = values;

        public bool GetBool(string capName) => _values.TryGetValue(capName, out var v) && v != 0;
        public uint GetInt(string capName, uint fallback = 0) => _values.TryGetValue(capName, out var v) ? v : fallback;
    }

    public async Task<ServerCaps> GetCapsAsync(CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("GetCaps", null, ct);
        var dict = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
        if (r?["CapsList"] is JsonArray arr)
        {
            foreach (var c in arr)
            {
                var name = c?["CapsName_str"]?.GetValue<string>();
                if (string.IsNullOrEmpty(name)) continue;
                dict[name] = c!["CapsValue_u32"]?.GetValue<uint>() ?? 0;
            }
        }
        return new ServerCaps(dict);
    }

    public async Task<ServerSummary> GetSummaryAsync(CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("GetServerInfo", null, ct)
            ?? throw new RpcException(-1, "No result");
        return new ServerSummary(
            r["ServerProductName_str"]?.GetValue<string>() ?? "",
            r["ServerVersionString_str"]?.GetValue<string>() ?? "",
            r["ServerHostName_str"]?.GetValue<string>() ?? "",
            r["OsProductName_str"]?.GetValue<string>() ?? "");
    }

    public async Task<IReadOnlyList<HubSummary>> ListHubsAsync(CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("EnumHub", null, ct);
        var list = new List<HubSummary>();
        if (r?["HubList"] is JsonArray arr)
        {
            foreach (var h in arr)
            {
                if (h is null) continue;
                list.Add(new HubSummary(
                    h["HubName_str"]?.GetValue<string>() ?? "",
                    h["Online_bool"]?.GetValue<bool>() ?? false,
                    h["NumUsers_u32"]?.GetValue<int>() ?? 0,
                    h["NumSessions_u32"]?.GetValue<int>() ?? 0));
            }
        }
        return list;
    }

    // Field names below are taken verbatim from the official SoftEtherVPN
    // repo's VPNServerRpcTypes.cs (VpnRpcEnumUserItem / VpnRpcEnumSessionItem),
    // not guessed - confirmed against the actual source during this session.
    public async Task<IReadOnlyList<UserSummary>> ListUsersAsync(string hubName, CancellationToken ct = default)
    {
        var parms = new JsonObject { ["HubName_str"] = hubName };
        var r = await _rpc.CallAsync("EnumUser", parms, ct);
        var list = new List<UserSummary>();
        if (r?["UserList"] is JsonArray arr)
        {
            foreach (var u in arr)
            {
                if (u is null) continue;
                var hasExpiry = u["IsExpiresFilled_bool"]?.GetValue<bool>() ?? false;
                list.Add(new UserSummary(
                    u["Name_str"]?.GetValue<string>() ?? "",
                    u["GroupName_str"]?.GetValue<string>() ?? "",
                    u["Realname_utf"]?.GetValue<string>() ?? "",
                    u["Note_utf"]?.GetValue<string>() ?? "",
                    (int)(u["NumLogin_u32"]?.GetValue<uint>() ?? 0),
                    TryGetDate(u["LastLoginTime_dt"]),
                    u["DenyAccess_bool"]?.GetValue<bool>() ?? false,
                    hasExpiry ? TryGetDate(u["Expires_dt"]) : null));
            }
        }
        return list;
    }

    public async Task<IReadOnlyList<SessionSummary>> ListSessionsAsync(string hubName, CancellationToken ct = default)
    {
        var parms = new JsonObject { ["HubName_str"] = hubName };
        var r = await _rpc.CallAsync("EnumSession", parms, ct);
        var list = new List<SessionSummary>();
        if (r?["SessionList"] is JsonArray arr)
        {
            foreach (var s in arr)
            {
                if (s is null) continue;
                list.Add(new SessionSummary(
                    s["Name_str"]?.GetValue<string>() ?? "",
                    s["Username_str"]?.GetValue<string>() ?? "",
                    s["ClientIP_ip"]?.GetValue<string>() ?? "",
                    s["Hostname_str"]?.GetValue<string>() ?? "",
                    (int)(s["CurrentNumTcp_u32"]?.GetValue<uint>() ?? 0),
                    s["PacketSize_u64"]?.GetValue<ulong>() ?? 0,
                    TryGetDate(s["CreatedTime_dt"]),
                    TryGetDate(s["LastCommTime_dt"])));
            }
        }
        return list;
    }

    // Mirrors VpnRpcUserAuthType in VPNServerRpcTypes.cs exactly (same
    // underlying values), so casting to/from int for AuthType_u32 is safe.
    public enum UserAuthType { Anonymous = 0, Password = 1, UserCert = 2, RootCert = 3, Radius = 4, NtDomain = 5 }

    // VpnRpcSetUser's "policy:*" block has ~37 fields in total (bandwidth,
    // VLAN, MAC/IP limits, IPv6 filtering, DHCP/routing restrictions, RA/RS
    // filtering, etc.) - field names confirmed verbatim against the real
    // VPNServerRpcTypes.cs (grep 'policy:' on the cached stub). This app
    // scopes the "Advanced" section to the subset an admin most commonly
    // wants to hand-tune for a single user: access allow/deny, bandwidth
    // caps, connection/session limits, VLAN tag, and MAC/IP checking. The
    // remaining fields (IPv6-specific filters, DHCP/routing restrictions,
    // RA/RS filtering, QoS, privacy filter, etc.) are left out - when
    // UsePolicy is on, any field not set here is simply omitted from the
    // request and the server applies its own default (false/0) for it.
    public sealed record UserSecurityPolicy
    {
        public bool AllowAccess { get; init; } = true;
        public uint MaxUploadBps { get; init; }
        public uint MaxDownloadBps { get; init; }
        public uint MaxConnection { get; init; }
        public uint TimeOutSeconds { get; init; }
        public uint MultiLogins { get; init; }
        public uint VLanId { get; init; }
        public bool NoBroadcastLimiter { get; init; }
        public bool FixPassword { get; init; }
        public bool NoSavePassword { get; init; }
        public bool CheckMac { get; init; }
        public bool CheckIp { get; init; }
        public uint MaxMac { get; init; }
        public uint MaxIp { get; init; }
    }

    public sealed record UserDetail(
        string Name, string GroupName, string RealName, string Note,
        UserAuthType AuthType, DateTime? ExpiresUtc,
        string? RootCertCommonName, string? RadiusUsername, string? NtUsername,
        bool UsePolicy, UserSecurityPolicy? Policy);

    // Shared request shape for both CreateUser and SetUser (editing) - the
    // real RPC uses the identical VpnRpcSetUser type for both calls, only
    // the method name differs.
    public sealed record UserEditRequest
    {
        public required string HubName { get; init; }
        public required string Name { get; init; }
        public string GroupName { get; init; } = "";
        public string RealName { get; init; } = "";
        public string Note { get; init; } = "";
        public DateTime? ExpiresUtc { get; init; }
        public UserAuthType AuthType { get; init; } = UserAuthType.Password;
        public string? Password { get; init; }
        public byte[]? UserCertData { get; init; }
        public string? RootCertCommonName { get; init; }
        public string? RadiusUsername { get; init; }
        public string? NtUsername { get; init; }

        // Null or UsePolicy == false -> UsePolicy_bool is sent as false and
        // no policy:* fields are sent at all, so the hub's own defaults
        // apply, same as before this field existed.
        public bool UsePolicy { get; init; }
        public UserSecurityPolicy? Policy { get; init; }
    }

    public async Task<UserDetail> GetUserAsync(string hubName, string userName, CancellationToken ct = default)
    {
        var parms = new JsonObject { ["HubName_str"] = hubName, ["Name_str"] = userName };
        var r = await _rpc.CallAsync("GetUser", parms, ct) ?? throw new RpcException(-1, "No result");

        var authType = (UserAuthType)(r["AuthType_u32"]?.GetValue<int>() ?? 0);
        // SoftEther represents "no expiration" as the zero/epoch timestamp
        // rather than a separate flag on this type (unlike EnumUser's
        // IsExpiresFilled_bool) - treat anything at or before 1971 as unset.
        // NOTE: this sentinel is inferred, not confirmed against a live
        // GetUser call - worth spot-checking against a real no-expiry user.
        var expireRaw = TryGetDate(r["ExpireTime_dt"]);
        DateTime expires = expireRaw is DateTime exp && exp.Year > 1971 ? exp : DateTime.MaxValue;

        var usePolicy = r["UsePolicy_bool"]?.GetValue<bool>() ?? false;
        UserSecurityPolicy? policy = null;
        if (usePolicy)
        {
            policy = new UserSecurityPolicy
            {
                AllowAccess = r["policy:Access_bool"]?.GetValue<bool>() ?? true,
                MaxUploadBps = r["policy:MaxUpload_u32"]?.GetValue<uint>() ?? 0,
                MaxDownloadBps = r["policy:MaxDownload_u32"]?.GetValue<uint>() ?? 0,
                MaxConnection = r["policy:MaxConnection_u32"]?.GetValue<uint>() ?? 0,
                TimeOutSeconds = r["policy:TimeOut_u32"]?.GetValue<uint>() ?? 0,
                MultiLogins = r["policy:MultiLogins_u32"]?.GetValue<uint>() ?? 0,
                VLanId = r["policy:VLanId_u32"]?.GetValue<uint>() ?? 0,
                NoBroadcastLimiter = r["policy:NoBroadcastLimiter_bool"]?.GetValue<bool>() ?? false,
                FixPassword = r["policy:FixPassword_bool"]?.GetValue<bool>() ?? false,
                NoSavePassword = r["policy:NoSavePassword_bool"]?.GetValue<bool>() ?? false,
                CheckMac = r["policy:CheckMac_bool"]?.GetValue<bool>() ?? false,
                CheckIp = r["policy:CheckIP_bool"]?.GetValue<bool>() ?? false,
                MaxMac = r["policy:MaxMac_u32"]?.GetValue<uint>() ?? 0,
                MaxIp = r["policy:MaxIP_u32"]?.GetValue<uint>() ?? 0
            };
        }

        return new UserDetail(
            r["Name_str"]?.GetValue<string>() ?? userName,
            r["GroupName_str"]?.GetValue<string>() ?? "",
            r["Realname_utf"]?.GetValue<string>() ?? "",
            r["Note_utf"]?.GetValue<string>() ?? "",
            authType,
            expires,
            r["CommonName_utf"]?.GetValue<string>(),
            r["RadiusUsername_utf"]?.GetValue<string>(),
            r["NtUsername_utf"]?.GetValue<string>(),
            usePolicy,
            policy);
    }

    public Task CreateUserAsync(UserEditRequest req, CancellationToken ct = default) =>
        _rpc.CallAsync("CreateUser", BuildSetUserParams(req), ct);

    public Task SetUserAsync(UserEditRequest req, CancellationToken ct = default) =>
        _rpc.CallAsync("SetUser", BuildSetUserParams(req), ct);

    private static JsonObject BuildSetUserParams(UserEditRequest req)
    {
        var parms = new JsonObject
        {
            ["HubName_str"] = req.HubName,
            ["Name_str"] = req.Name,
            ["GroupName_str"] = req.GroupName,
            ["Realname_utf"] = req.RealName,
            ["Note_utf"] = req.Note,
            ["AuthType_u32"] = (int)req.AuthType,
            // No expiration -> epoch, matching the "unset" sentinel GetUser
            // returns (see the comment on GetUserAsync above).
            ["ExpireTime_dt"] = req.ExpiresUtc ?? new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        };

        switch (req.AuthType)
        {
            case UserAuthType.Password:
                parms["Auth_Password_str"] = req.Password ?? "";
                break;
            case UserAuthType.UserCert:
                if (req.UserCertData is { Length: > 0 } certBytes)
                    parms["UserX_bin"] = Convert.ToBase64String(certBytes);
                break;
            case UserAuthType.RootCert:
                parms["CommonName_utf"] = req.RootCertCommonName ?? "";
                break;
            case UserAuthType.Radius:
                parms["RadiusUsername_utf"] = req.RadiusUsername ?? "";
                break;
            case UserAuthType.NtDomain:
                parms["NtUsername_utf"] = req.NtUsername ?? "";
                break;
            case UserAuthType.Anonymous:
            default:
                break;
        }

        parms["UsePolicy_bool"] = req.UsePolicy;
        if (req.UsePolicy && req.Policy is { } p)
        {
            parms["policy:Access_bool"] = p.AllowAccess;
            parms["policy:MaxUpload_u32"] = p.MaxUploadBps;
            parms["policy:MaxDownload_u32"] = p.MaxDownloadBps;
            parms["policy:MaxConnection_u32"] = p.MaxConnection;
            parms["policy:TimeOut_u32"] = p.TimeOutSeconds;
            parms["policy:MultiLogins_u32"] = p.MultiLogins;
            parms["policy:VLanId_u32"] = p.VLanId;
            parms["policy:NoBroadcastLimiter_bool"] = p.NoBroadcastLimiter;
            parms["policy:FixPassword_bool"] = p.FixPassword;
            parms["policy:NoSavePassword_bool"] = p.NoSavePassword;
            parms["policy:CheckMac_bool"] = p.CheckMac;
            parms["policy:CheckIP_bool"] = p.CheckIp;
            parms["policy:MaxMac_u32"] = p.MaxMac;
            parms["policy:MaxIP_u32"] = p.MaxIp;
        }

        return parms;
    }

    // HubName_str + Name_str is the full request shape for both of these
    // per VpnRpcDeleteSession / VpnRpcDeleteUser in VPNServerRpcTypes.cs -
    // confirmed against the real source, not guessed.
    public Task DeleteSessionAsync(string hubName, string sessionName, CancellationToken ct = default)
    {
        var parms = new JsonObject
        {
            ["HubName_str"] = hubName,
            ["Name_str"] = sessionName
        };
        return _rpc.CallAsync("DeleteSession", parms, ct);
    }

    public Task DeleteUserAsync(string hubName, string userName, CancellationToken ct = default)
    {
        var parms = new JsonObject
        {
            ["HubName_str"] = hubName,
            ["Name_str"] = userName
        };
        return _rpc.CallAsync("DeleteUser", parms, ct);
    }

    // Dates come back from the server as serialized DateTime values; be
    // defensive about the exact wire format rather than letting a parse
    // failure take down the whole list.
    private static DateTime? TryGetDate(JsonNode? node)
    {
        if (node is null) return null;
        try { return node.GetValue<DateTime>(); }
        catch { return null; }
    }
}
