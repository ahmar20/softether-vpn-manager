using System.Linq;

namespace SoftEther.App.Core.VpnGate;

// SoftEther's own protocol (the "SSL-VPN" protocol this app's VPN Client speaks) is TCP/HTTPS-based only -
// CLIENT_ACCOUNT (see ClientAccountInput in SoftEther.Rpc) has no transport-protocol field at all, so a
// saved connection always dials its Port over TCP. A UDP-only port from an OpenVPN config therefore has
// no real chance of working for a SoftEther connection - it is kept in the list (rather than silently
// dropped) only so the user can see it and make their own call, not because it is expected to connect.
public enum VpnGateTransport { Tcp, Udp }

// One (port, protocol) pair found in a server's bundled OpenVPN config. See VpnGateCatalog.ExtractEndpoints
// for exactly how these are parsed and why more than one can exist per server.
public sealed record VpnGateEndpoint(int Port, VpnGateTransport Protocol);

// One entry from VPN Gate's public server list (https://www.vpngate.net/api/iphone/). The CSV has no
// column for the SSL-VPN port itself; Endpoints is read out of the server's own bundled OpenVPN config
// instead (see VpnGateCatalog's remarks).
public sealed record VpnGateServer(
    string HostName, string IpAddress, string CountryLong, string CountryShort,
    long Score, int PingMs, long SpeedBps, int NumVpnSessions, long UptimeMs,
    long TotalUsers, long TotalTrafficBytes, string Operator, string Message,
    IReadOnlyList<VpnGateEndpoint> Endpoints)
{
    public string DisplayHost => $"{HostName}.opengw.net";

    // The port to default an import form to: the first TCP-tagged endpoint found in the config, since
    // that is the only kind that can actually work for a SoftEther connection. Null when the config only
    // ever offered UDP endpoints - the caller should fall back to a labeled guess (443/992/5555) rather
    // than silently picking a UDP port and dialing it as if it were TCP (the bug this type replaces).
    public int? BestTcpPort => Endpoints.FirstOrDefault(e => e.Protocol == VpnGateTransport.Tcp)?.Port;
}
