using SoftEther.Rpc.Transport;
using System.Text.Json.Nodes;

namespace SoftEther.Rpc.Services;

// RADIUS (per-hub), cascade links (per-hub), OpenVPN/SSTP clone config
// (server-level) and DDNS status (server-level). Each should be shown only
// when its matching GetCaps flag is true - "b_support_radius",
// "b_support_cascade", "b_support_openvpn"/"b_support_sstp",
// "b_support_ddns" respectively.
public sealed record RadiusSettings(string ServerName, int Port, string Secret, int RetryIntervalSeconds);
public sealed record OpenVpnSstpConfig(bool OpenVpnEnabled, string OpenVpnPorts, bool SstpEnabled);
public sealed record OpenVpnSampleConfig(string ServerName, string FileName, byte[] Content);
public sealed record DdnsStatus(string CurrentHostName, string CurrentFqdn, string CurrentIPv4, string CurrentIPv6, string? LastErrorIPv4, string? LastErrorIPv6);
public sealed record CascadeLinkSummary(string AccountName, bool Online, bool Connected, string Hostname, string TargetHubName);

public sealed partial class ServerService
{
    // --- RADIUS (per hub) ---
    public async Task<RadiusSettings> GetHubRadiusAsync(string hubName, CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("GetHubRadius", new JsonObject { ["HubName_str"] = hubName }, ct)
            ?? throw new RpcException(-1, "No result");
        return new RadiusSettings(
            r["RadiusServerName_str"]?.GetValue<string>() ?? "",
            (int)(r["RadiusPort_u32"]?.GetValue<uint>() ?? 1812),
            r["RadiusSecret_str"]?.GetValue<string>() ?? "",
            (int)(r["RadiusRetryInterval_u32"]?.GetValue<uint>() ?? 0));
    }

    public Task SetHubRadiusAsync(string hubName, string serverName, int port, string secret, int retryIntervalSeconds, CancellationToken ct = default)
    {
        var parms = new JsonObject
        {
            ["HubName_str"] = hubName,
            ["RadiusServerName_str"] = serverName,
            ["RadiusPort_u32"] = port,
            ["RadiusSecret_str"] = secret,
            ["RadiusRetryInterval_u32"] = retryIntervalSeconds
        };
        return _rpc.CallAsync("SetHubRadius", parms, ct);
    }

    // --- Cascade (site-to-site) links (per hub) ---
    // Scoped to connecting to a password-authenticated hub on another
    // SoftEther server - certificate-based cascade auth and proxy options
    // (also present on VpnRpcCreateLink) are left out of scope for now.
    public async Task<IReadOnlyList<CascadeLinkSummary>> ListCascadeLinksAsync(string hubName, CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("EnumLink", new JsonObject { ["HubName_str"] = hubName }, ct);
        var list = new List<CascadeLinkSummary>();
        if (r?["LinkList"] is JsonArray arr)
        {
            foreach (var l in arr)
            {
                if (l is null) continue;
                list.Add(new CascadeLinkSummary(
                    l["AccountName_utf"]?.GetValue<string>() ?? "",
                    l["Online_bool"]?.GetValue<bool>() ?? false,
                    l["Connected_bool"]?.GetValue<bool>() ?? false,
                    l["Hostname_str"]?.GetValue<string>() ?? "",
                    l["TargetHubName_str"]?.GetValue<string>() ?? ""));
            }
        }
        return list;
    }

    // Field names here are confirmed against the full VpnRpcCreateLink
    // class, not guessed from the truncated first read of it: the remote
    // hub name wire key is "HubName_str" (NOT "TargetHubName_str" - that's
    // only the read-back field name in VpnRpcEnumLinkItem), auth username
    // is "Username_str", and plaintext password requires AuthType_u32 == 2
    // (PlainPassword) with "PlainPassword_str" - "Auth_Password_str" is a
    // user-auth field name from a different type (VpnRpcSetUser) and does
    // not apply here.
    public Task CreateCascadeLinkAsync(
        string localHubName, string accountName, string remoteHost, int remotePort, string remoteHubName,
        string username, string password, bool online, CancellationToken ct = default)
    {
        var parms = new JsonObject
        {
            ["HubName_Ex_str"] = localHubName,
            ["Online_bool"] = online,
            ["CheckServerCert_bool"] = false,
            ["AccountName_utf"] = accountName,
            ["Hostname_str"] = remoteHost,
            ["Port_u32"] = remotePort,
            ["ProxyType_u32"] = 0, // direct TCP, no proxy
            ["HubName_str"] = remoteHubName,
            ["AuthType_u32"] = 2, // PlainPassword
            ["Username_str"] = username,
            ["PlainPassword_str"] = password
        };
        return _rpc.CallAsync("CreateLink", parms, ct);
    }

    public Task SetCascadeLinkOnlineAsync(string hubName, string accountName, bool online, CancellationToken ct = default) =>
        _rpc.CallAsync(online ? "SetLinkOnline" : "SetLinkOffline",
            new JsonObject { ["HubName_str"] = hubName, ["AccountName_utf"] = accountName }, ct);

    public Task DeleteCascadeLinkAsync(string hubName, string accountName, CancellationToken ct = default) =>
        _rpc.CallAsync("DeleteLink", new JsonObject { ["HubName_str"] = hubName, ["AccountName_utf"] = accountName }, ct);

    // --- OpenVPN / SSTP clone server config (server-level) ---
    public async Task<OpenVpnSstpConfig> GetOpenVpnSstpConfigAsync(CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("GetOpenVpnSstpConfig", null, ct) ?? throw new RpcException(-1, "No result");
        return new OpenVpnSstpConfig(
            r["EnableOpenVPN_bool"]?.GetValue<bool>() ?? false,
            r["OpenVPNPortList_str"]?.GetValue<string>() ?? "1194",
            r["EnableSSTP_bool"]?.GetValue<bool>() ?? false);
    }

    public Task SetOpenVpnSstpConfigAsync(bool enableOpenVpn, string openVpnPorts, bool enableSstp, CancellationToken ct = default)
    {
        var parms = new JsonObject
        {
            ["EnableOpenVPN_bool"] = enableOpenVpn,
            ["OpenVPNPortList_str"] = openVpnPorts,
            ["EnableSSTP_bool"] = enableSstp
        };
        return _rpc.CallAsync("SetOpenVpnSstpConfig", parms, ct);
    }

    // MakeOpenVpnConfigFile takes no parameters and no hub name - it returns one
    // generic sample .ovpn file the admin fills in by hand, not a per-hub config
    // (verified against the official SoftEther VPN Server JSON-RPC API reference:
    // https://gitea.disconnected-by-peer.at/deb/softether-vpn - developer_tools/
    // vpnserver-jsonrpc-clients/README.md, MakeOpenVpnConfigFile section).
    public async Task<OpenVpnSampleConfig> MakeOpenVpnConfigFileAsync(CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("MakeOpenVpnConfigFile", [], ct) ?? throw new RpcException(-1, "No result");
        var serverName = r["ServerName_str"]?.GetValue<string>() ?? "";
        var fileName = r["FilePath_str"]?.GetValue<string>() ?? "openvpn_client_sample.ovpn";
        var base64 = r["Buffer_bin"]?.GetValue<string>() ?? "";
        var content = string.IsNullOrEmpty(base64) ? [] : Convert.FromBase64String(base64);
        return new OpenVpnSampleConfig(serverName, fileName, content);
    }

    // --- DDNS (server-level) ---
    public async Task<DdnsStatus> GetDdnsStatusAsync(CancellationToken ct = default)
    {
        var r = await _rpc.CallAsync("GetDDnsClientStatus", null, ct) ?? throw new RpcException(-1, "No result");
        return new DdnsStatus(
            r["CurrentHostName_str"]?.GetValue<string>() ?? "",
            r["CurrentFqdn_str"]?.GetValue<string>() ?? "",
            r["CurrentIPv4_str"]?.GetValue<string>() ?? "",
            r["CurrentIPv6_str"]?.GetValue<string>() ?? "",
            r["ErrStr_IPv4_utf"]?.GetValue<string>(),
            r["ErrStr_IPv6_utf"]?.GetValue<string>());
    }

    // Uses the generic VpnRpcTest request shape (StrValue_str) per the real
    // stub - ChangeDDnsClientHostname doesn't have its own dedicated type.
    public Task ChangeDdnsHostnameAsync(string newHostname, CancellationToken ct = default) =>
        _rpc.CallAsync("ChangeDDnsClientHostname", new JsonObject { ["StrValue_str"] = newHostname }, ct);
}
