namespace SoftEther.Rpc.ClientProtocol;

// Mirrors VpnRpcClientAuthType / CLIENT_AUTHTYPE_* in Cedar.h exactly - the underlying values are the
// same, so casting to/from int for AuthType is safe.
public enum ClientAuthType { Anonymous = 0, Password = 1, PlainPassword = 2, UserCert = 3, SecureDevice = 4, OpensslEngine = 5 }

public enum ClientSessionStatus { Connecting = 0, Negotiation = 1, Auth = 2, Established = 3, Retry = 4, Idle = 5 }

// Mirrors PROXY_DIRECT/PROXY_HTTP/PROXY_SOCKS in Cedar.h.
public enum ClientProxyType { Direct = 0, Http = 1, Socks = 2 }

// What CreateAccount/SetAccount need. Only Password and PlainPassword auth are exposed for now - the
// others (user certificate, secure device, OpenSSL engine) need file/device handling this app does not
// yet have a use case for, and are skipped rather than guessed at.
//
// NumRetry follows the real client's own convention (Client.c/CM.c): 0 disables auto-reconnect, the real
// INFINITE sentinel (0xFFFFFFFF) means "reconnect forever" - exposed here as -1, since a plain int is a
// much friendlier shape for a number field than the raw 32-bit constant.
//
// DeviceName is the virtual network adapter ("Virtual LAN card") this connection should use; null or
// empty lets the VPN Client pick its own default, same as leaving it unset in the official client.
//
// ExistingHashedPassword lets an edit keep a Password-auth account's stored credential unchanged: when
// PlainPassword is null/empty here and this is set, the existing 20-byte hash (from GetAccountAsync) is
// resent as-is instead of hashing an empty password - matching how the official client manager leaves a
// password field showing a dummy value on edit and only re-hashes if the user actually retypes it.
public sealed record ClientAccountInput(
    string AccountName, string Hostname, int Port, string HubName,
    ClientAuthType AuthType, string Username, string? PlainPassword,
    bool UseEncrypt = true, bool UseCompress = true, bool HalfConnection = false,
    int MaxConnection = 1, int NumRetry = 0, int RetryInterval = 15,
    bool StartupAccount = false, bool CheckServerCert = false,
    string? DeviceName = null,
    ClientProxyType ProxyType = ClientProxyType.Direct,
    string ProxyHost = "", int ProxyPort = 0, string ProxyUsername = "", string ProxyPassword = "",
    byte[]? ExistingHashedPassword = null);

public sealed record ClientAccountRow(
    string AccountName, string UserName, string ServerName, int Port, string HubName, string DeviceName,
    bool Active, bool StartupAccount, bool Connected, DateTime? LastConnectUtc);

// Full detail for one account, as GetAccount returns it - used to pre-fill the edit form. Mirrors
// ClientAccountInput's shape so the two convert into each other directly.
public sealed record ClientAccountDetail(
    string AccountName, string Hostname, int Port, string HubName, string DeviceName,
    ClientAuthType AuthType, string Username, byte[]? HashedPassword, string? PlainPassword,
    bool UseEncrypt, bool UseCompress, bool CheckServerCert, bool StartupAccount,
    int NumRetry, int RetryInterval,
    ClientProxyType ProxyType, string ProxyHost, int ProxyPort, string ProxyUsername, string ProxyPassword);

// A virtual network adapter ("Virtual LAN card") the VPN Client has created. Shared by the VPN Client
// across all its accounts - not owned by any one connection - so it is managed from its own screen.
public sealed record ClientVLanRow(string DeviceName, bool Enabled, string MacAddress, string Version);

public sealed record ClientAccountStatus(
    string ServerName, string ServerProductName, int ServerPort,
    bool Active, bool Connected, ClientSessionStatus SessionStatus,
    string SessionName, string ConnectionName, string CipherName,
    int NumTcpConnections, ulong TotalSendBytes, ulong TotalRecvBytes,
    DateTime? CurrentConnectionEstablishedUtc);

// VPN-Client-wide settings (CLIENT_CONFIG via SetClientConfig/GetClientConfig) - these apply to the whole
// VPN Client service, not to any one saved connection.
public sealed record ClientConfig(
    bool AllowRemoteConfig,
    bool UseKeepConnect, string KeepConnectHost, int KeepConnectPort,
    ClientKeepConnectProtocol KeepConnectProtocol, int KeepConnectInterval,
    bool EnableTunnelCrackProtect);

// Mirrors CONNECTION_TCP/CONNECTION_UDP in Cedar.h.
public enum ClientKeepConnectProtocol { Tcp = 0, Udp = 1 }

// Whether the VPN Client's remote-management password is set, and whether it's required for local
// (same-machine) access too (RPC_CLIENT_PASSWORD_SETTING via GetPasswordSetting).
public sealed record ClientPasswordSetting(bool IsPasswordPresented, bool PasswordRemoteOnly);
