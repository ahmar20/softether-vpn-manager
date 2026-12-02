namespace SoftEther.Rpc.ClientProtocol;

// Typed calls over ClientRpcTransport, matching the exact PACK field names used by the real SoftEther VPN
// Client (src/Cedar/Client.c: InRpcClientOption/OutRpcClientOption, InRpcClientAuth/OutRpcClientAuth,
// InRpcClientCreateAccount/OutRpcClientCreateAccount, InRpcClientEnumAccount/OutRpcClientEnumAccount,
// InRpcClientDeleteAccount/OutRpcClientDeleteAccount, InRpcClientConnect/OutRpcClientConnect,
// InRpcClientGetConnectionStatus/OutRpcClientGetConnectionStatus, InRpcClientConfig/OutRpcClientConfig,
// InRpcClientPassword/OutRpcClientPassword, InRpcClientPasswordSetting/OutRpcClientPasswordSetting).
// Verified against the SoftEtherVPN_Stable fork specifically (the VPN Client build this app targets
// reports itself as Build 9807+, which is that fork, not the original SoftEtherVPN/SoftEtherVPN repo).
// Only the fields this app actually uses are read or written; a PACK is read by field name, so leaving a
// field out just means the VPN Client applies its own default for it, same as the official client
// manager does for anything it doesn't show.
public sealed class ClientRpcService(ClientRpcTransport rpc)
{
    // The real NumRetry wire value for "reconnect forever" (Client.c/CM.c: NumRetry = INFINITE, Windows'
    // 0xFFFFFFFF). Exposed on ClientAccountInput/ClientAccountDetail as -1, a friendlier shape for a
    // number field than the raw 32-bit constant.
    private const uint NumRetryInfinite = 0xFFFFFFFF;

    public async Task<IReadOnlyList<ClientAccountRow>> ListAccountsAsync(CancellationToken ct = default)
    {
        var p = await rpc.CallAsync("EnumAccount", null, ct);
        var count = (int)p.GetInt("NumItem");
        var rows = new List<ClientAccountRow>(count);
        for (var i = 0; i < count; i++)
        {
            rows.Add(new ClientAccountRow(
                p.GetUniStr("AccountName", i),
                p.GetStr("UserName", i),
                p.GetStr("ServerName", i),
                (int)p.GetInt("Port", i),
                p.GetStr("HubName", i),
                p.GetStr("DeviceName", i),
                p.GetBool("Active", i),
                p.GetBool("StartupAccount", i),
                p.GetBool("Connected", i),
                FromUnixIfSet(p.GetInt64("LastConnectDateTime", i))));
        }
        return rows;
    }

    // GetAccount's response is the exact same wire shape as Create/SetAccount's request (OutRpcClientGetAccount
    // calls the same OutRpcClientOption/OutRpcClientAuth as OutRpcClientCreateAccount) - including, for
    // Password auth, the stored 20-byte hash, and for PlainPassword auth, the stored plaintext. That's what
    // lets an edit keep the existing credential without the user retyping it.
    public async Task<ClientAccountDetail> GetAccountAsync(string accountName, CancellationToken ct = default)
    {
        var request = new Pack();
        request.AddUniStr("AccountName", accountName);
        var p = await rpc.CallAsync("GetAccount", request, ct);

        var authType = (ClientAuthType)p.GetInt("AuthType");
        return new ClientAccountDetail(
            p.GetUniStr("AccountName"),
            p.GetStr("Hostname"),
            (int)p.GetInt("Port"),
            p.GetStr("HubName"),
            p.GetStr("DeviceName"),
            authType,
            p.GetStr("Username"),
            authType == ClientAuthType.Password ? p.GetData("HashedPassword") : null,
            authType == ClientAuthType.PlainPassword ? p.GetStr("PlainPassword") : null,
            p.GetBool("UseEncrypt"),
            p.GetBool("UseCompress"),
            p.GetBool("CheckServerCert"),
            p.GetBool("StartupAccount"),
            FromWireRetry(p.GetInt("NumRetry")),
            (int)p.GetInt("RetryInterval"),
            (ClientProxyType)p.GetInt("ProxyType"),
            p.GetStr("ProxyName"),
            (int)p.GetInt("ProxyPort"),
            p.GetStr("ProxyUsername"),
            p.GetStr("ProxyPassword"));
    }

    public async Task CreateAccountAsync(ClientAccountInput account, CancellationToken ct = default)
    {
        var p = new Pack();
        WriteClientOption(p, account);
        WriteClientAuth(p, account);
        p.AddBool("StartupAccount", account.StartupAccount);
        p.AddBool("CheckServerCert", account.CheckServerCert);
        await rpc.CallAsync("CreateAccount", p, ct);
    }

    public async Task SetAccountAsync(ClientAccountInput account, CancellationToken ct = default)
    {
        var p = new Pack();
        WriteClientOption(p, account);
        WriteClientAuth(p, account);
        p.AddBool("StartupAccount", account.StartupAccount);
        p.AddBool("CheckServerCert", account.CheckServerCert);
        await rpc.CallAsync("SetAccount", p, ct);
    }

    public async Task DeleteAccountAsync(string accountName, CancellationToken ct = default)
    {
        var p = new Pack();
        p.AddUniStr("AccountName", accountName);
        await rpc.CallAsync("DeleteAccount", p, ct);
    }

    public async Task ConnectAsync(string accountName, CancellationToken ct = default)
    {
        var p = new Pack();
        p.AddUniStr("AccountName", accountName);
        await rpc.CallAsync("Connect", p, ct);
    }

    public async Task DisconnectAsync(string accountName, CancellationToken ct = default)
    {
        var p = new Pack();
        p.AddUniStr("AccountName", accountName);
        await rpc.CallAsync("Disconnect", p, ct);
    }

    // Virtual network adapters ("Virtual LAN cards") the VPN Client has created - a device-wide resource,
    // not owned by any one account, matching the "VPN Client Manager" > "Virtual Network Adapter" UI in
    // the official client (src/Cedar/Client.c: InRpcCreateVLan/InRpcClientEnumVLan, functions
    // "CreateVLan"/"EnumVLan"/"DeleteVLan"/"EnableVLan"/"DisableVLan").
    public async Task<IReadOnlyList<ClientVLanRow>> ListVLansAsync(CancellationToken ct = default)
    {
        var p = await rpc.CallAsync("EnumVLan", null, ct);
        var count = (int)p.GetInt("NumItem");
        var rows = new List<ClientVLanRow>(count);
        for (var i = 0; i < count; i++)
        {
            rows.Add(new ClientVLanRow(
                p.GetStr("DeviceName", i),
                p.GetBool("Enabled", i),
                p.GetStr("MacAddress", i),
                p.GetStr("Version", i)));
        }
        return rows;
    }

    public Task CreateVLanAsync(string deviceName, CancellationToken ct = default) =>
        rpc.CallAsync("CreateVLan", NamedDevice(deviceName), ct);

    public Task DeleteVLanAsync(string deviceName, CancellationToken ct = default) =>
        rpc.CallAsync("DeleteVLan", NamedDevice(deviceName), ct);

    public Task EnableVLanAsync(string deviceName, CancellationToken ct = default) =>
        rpc.CallAsync("EnableVLan", NamedDevice(deviceName), ct);

    public Task DisableVLanAsync(string deviceName, CancellationToken ct = default) =>
        rpc.CallAsync("DisableVLan", NamedDevice(deviceName), ct);

    // CreateVLan/DeleteVLan/EnableVLan/DisableVLan all share the one-field RPC_CLIENT_CREATE_VLAN
    // request shape (just "DeviceName" - a plain Str, not a UniStr like account names).
    private static Pack NamedDevice(string deviceName)
    {
        var p = new Pack();
        p.AddStr("DeviceName", deviceName);
        return p;
    }

    public async Task<ClientAccountStatus> GetAccountStatusAsync(string accountName, CancellationToken ct = default)
    {
        var request = new Pack();
        request.AddUniStr("AccountName", accountName);
        var p = await rpc.CallAsync("GetAccountStatus", request, ct);

        return new ClientAccountStatus(
            p.GetStr("ServerName"),
            p.GetStr("ServerProductName"),
            (int)p.GetInt("ServerPort"),
            p.GetBool("Active"),
            p.GetBool("Connected"),
            (ClientSessionStatus)p.GetInt("SessionStatus"),
            p.GetStr("SessionName"),
            p.GetStr("ConnectionName"),
            p.GetStr("CipherName"),
            (int)p.GetInt("NumTcpConnections"),
            p.GetInt64("TotalSendSize"),
            p.GetInt64("TotalRecvSize"),
            FromUnixIfSet(p.GetInt64("CurrentConnectionEstablishTime")));
    }

    // VPN-Client-wide settings (CLIENT_CONFIG via SetClientConfig/GetClientConfig - InRpcClientConfig/
    // OutRpcClientConfig). These apply to the whole VPN Client service, not one saved connection: turning
    // remote management on/off, the keep-alive pinger, and (SoftEtherVPN_Stable only) TunnelCrack
    // protection.
    public async Task<ClientConfig> GetClientConfigAsync(CancellationToken ct = default)
    {
        var p = await rpc.CallAsync("GetClientConfig", null, ct);
        return new ClientConfig(
            p.GetBool("AllowRemoteConfig"),
            p.GetBool("UseKeepConnect"),
            p.GetStr("KeepConnectHost"),
            (int)p.GetInt("KeepConnectPort"),
            (ClientKeepConnectProtocol)p.GetInt("KeepConnectProtocol"),
            (int)p.GetInt("KeepConnectInterval"),
            p.GetBool("EnableTunnelCrackProtect"));
    }

    public Task SetClientConfigAsync(ClientConfig config, CancellationToken ct = default)
    {
        var p = new Pack();
        p.AddBool("AllowRemoteConfig", config.AllowRemoteConfig);
        p.AddBool("UseKeepConnect", config.UseKeepConnect);
        p.AddStr("KeepConnectHost", config.KeepConnectHost);
        p.AddInt("KeepConnectPort", (uint)config.KeepConnectPort);
        p.AddInt("KeepConnectProtocol", (uint)config.KeepConnectProtocol);
        p.AddInt("KeepConnectInterval", (uint)config.KeepConnectInterval);
        p.AddBool("EnableTunnelCrackProtect", config.EnableTunnelCrackProtect);
        return rpc.CallAsync("SetClientConfig", p, ct);
    }

    // The remote-management password itself (RPC_CLIENT_PASSWORD/RPC_CLIENT_PASSWORD_SETTING via
    // SetPassword/GetPasswordSetting) - separate from AllowRemoteConfig above (that's whether remote
    // management is allowed at all; this is the password that gates it, which this app itself needs to
    // already know to connect in the first place, so GetPasswordSetting only reports whether one is set).
    public async Task<ClientPasswordSetting> GetPasswordSettingAsync(CancellationToken ct = default)
    {
        var p = await rpc.CallAsync("GetPasswordSetting", null, ct);
        return new ClientPasswordSetting(p.GetBool("IsPasswordPresented"), p.GetBool("PasswordRemoteOnly"));
    }

    public Task SetPasswordAsync(string newPassword, bool remoteOnly, CancellationToken ct = default)
    {
        var p = new Pack();
        p.AddStr("Password", newPassword);
        p.AddBool("PasswordRemoteOnly", remoteOnly);
        return rpc.CallAsync("SetPassword", p, ct);
    }

    // CLIENT_OPTION fields (InRpcClientOption/OutRpcClientOption).
    private static void WriteClientOption(Pack p, ClientAccountInput a)
    {
        p.AddUniStr("AccountName", a.AccountName);
        p.AddStr("Hostname", a.Hostname);
        p.AddStr("ProxyName", a.ProxyHost);
        p.AddStr("ProxyUsername", a.ProxyUsername);
        p.AddStr("ProxyPassword", a.ProxyPassword);
        p.AddStr("CustomHttpHeader", "");
        p.AddStr("HubName", a.HubName);
        // Empty lets the VPN Client pick its own default adapter, same as leaving this unset in the
        // official client manager's "Virtual Network Adapter to Use" list.
        p.AddStr("DeviceName", a.DeviceName ?? "");
        p.AddInt("Port", (uint)a.Port);
        p.AddInt("PortUDP", 0);
        p.AddInt("ProxyType", (uint)a.ProxyType);
        p.AddInt("ProxyPort", (uint)a.ProxyPort);
        p.AddInt("NumRetry", ToWireRetry(a.NumRetry));
        p.AddInt("RetryInterval", (uint)a.RetryInterval);
        p.AddInt("MaxConnection", (uint)a.MaxConnection);
        p.AddBool("UseEncrypt", a.UseEncrypt);
        p.AddBool("UseCompress", a.UseCompress);
        p.AddBool("HalfConnection", a.HalfConnection);
        p.AddBool("NoRoutingTracking", false);
        p.AddInt("AdditionalConnectionInterval", 1);
        p.AddInt("ConnectionDisconnectSpan", 0);
        p.AddBool("HideStatusWindow", false);
        p.AddBool("HideNicInfoWindow", false);
        p.AddBool("RequireMonitorMode", false);
        p.AddBool("RequireBridgeRoutingMode", false);
        p.AddBool("DisableQoS", false);
        p.AddBool("FromAdminPack", false);
        p.AddBool("NoUdpAcceleration", false);
        p.AddData("HostUniqueKey", new byte[20]);
        // BindLocalIP is deliberately left unwritten: PackAddIp/PackGetIp serialize an IP as several
        // sub-elements (a "@ipv6_bool" flag, a 16-byte "@ipv6_array", an int for IPv4), not a simple
        // 4-byte blob, and this app never lets the user pick a source address anyway - the VPN Client
        // applies its own "any" default when the field is absent, same as sending 0.0.0.0 would.
        p.AddInt("BindLocalPort", 0);
        // "Disable NAT-T" in the official client manager has no dedicated PACK field findable in the
        // open-source tree (that checkbox's handler lives in the Windows-only GUI code, which isn't part
        // of the cross-platform source); it is NOT implemented here rather than guessed at. PortUDP=0
        // above (meaning "TCP only") is believed to be the closest equivalent per CLIENT_OPTION's own
        // comment, but this app doesn't yet expose a control for it either way.
    }

    // CLIENT_AUTH fields (InRpcClientAuth/OutRpcClientAuth). "Password" auth hashes the password with
    // SHA-0(password + uppercase(username)) exactly as HashPassword() in Account.c does, unless the
    // caller left PlainPassword blank and supplied ExistingHashedPassword (editing without retyping the
    // password) - then that stored hash is resent unchanged. "PlainPassword" sends the password itself
    // (the VPN Client hashes it before it goes on the wire to the VPN Server) - still only ever leaves
    // this device over the plain-TCP connection to the VPN Client, not further.
    private static void WriteClientAuth(Pack p, ClientAccountInput a)
    {
        p.AddInt("AuthType", (uint)a.AuthType);
        p.AddStr("Username", a.Username);

        switch (a.AuthType)
        {
            case ClientAuthType.Anonymous:
                break;
            case ClientAuthType.Password:
                var hashed = !string.IsNullOrEmpty(a.PlainPassword)
                    ? HashUserPassword(a.Username, a.PlainPassword)
                    : a.ExistingHashedPassword ?? throw new InvalidOperationException(
                        "A password is required (no existing credential to keep).");
                p.AddData("HashedPassword", hashed);
                break;
            case ClientAuthType.PlainPassword:
                p.AddStr("PlainPassword", a.PlainPassword ?? "");
                break;
            default:
                throw new NotSupportedException($"Authentication type {a.AuthType} is not supported yet.");
        }
    }

    private static byte[] HashUserPassword(string username, string password)
    {
        var bytes = new List<byte>();
        bytes.AddRange(System.Text.Encoding.UTF8.GetBytes(password));
        bytes.AddRange(System.Text.Encoding.UTF8.GetBytes(username.ToUpperInvariant()));
        return Sha0.Hash([.. bytes]);
    }

    private static uint ToWireRetry(int numRetry) => numRetry < 0 ? NumRetryInfinite : (uint)numRetry;

    private static int FromWireRetry(uint numRetry) => numRetry == NumRetryInfinite ? -1 : (int)numRetry;

    private static DateTime? FromUnixIfSet(ulong millisSince1970) =>
        millisSince1970 == 0 ? null : DateTimeOffset.FromUnixTimeMilliseconds((long)millisSince1970).UtcDateTime;
}
