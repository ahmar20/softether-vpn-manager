using System.Net.Http;
using System.Text;

namespace SoftEther.App.Core.VpnGate;

// Fetches and parses VPN Gate's public CSV server list. The CSV has no column for the SSL-VPN port - it
// is read out of the "remote <ip> <port> [proto]" line(s) inside each row's own bundled OpenVPN config
// (column 15, base64-encoded) instead, together with whichever "proto udp"/"proto tcp" directive applies
// to each one. This was confirmed by hand against the live vpngate.net site across several servers: the
// TCP-tagged port in that config always matched the SSL-VPN port the site itself showed for the same
// server, because SoftEther multiplexes SSL-VPN and OpenVPN-over-TCP on one listening port.
//
// A config can list more than one "remote" line (typically one UDP, one TCP, as OpenVPN fallback pairs),
// and some volunteer-run servers only ever offer a UDP one. Earlier code took whichever "remote" line
// came first regardless of its protocol and used that port as if it were always a TCP/SSL-VPN port - for
// a UDP-only config this produced a port that cannot work for a SoftEther connection (SoftEther's own
// protocol is TCP-only; see VpnGateServer.BestTcpPort). ExtractEndpoints below fixes that by tagging every
// port it finds with the protocol that actually applies to it, so callers can tell a confirmed TCP
// candidate apart from a UDP one that is only being shown for visibility.
public static class VpnGateCatalog
{
    private const string CsvUrl = "https://www.vpngate.net/api/iphone/";
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(20),
    };

    public static async Task<IReadOnlyList<VpnGateServer>> FetchAsync(CancellationToken ct = default)
    {
        var csv = await Http.GetStringAsync(CsvUrl, ct);
        return Parse(csv);
    }

    // Internal (not private) so a unit test can feed it a saved CSV sample without a network call.
    internal static IReadOnlyList<VpnGateServer> Parse(string csv)
    {
        var result = new List<VpnGateServer>();
        foreach (var rawLine in csv.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            // "*vpn_servers..." is the header marker line, "#HostName,IP,..." is the column-name line.
            if (line.Length == 0 || line[0] is '*' or '#') continue;

            var cols = line.Split(',');
            if (cols.Length < 15) continue;

            result.Add(new VpnGateServer(
                HostName: cols[0], IpAddress: cols[1],
                CountryLong: cols[5], CountryShort: cols[6],
                Score: ParseLong(cols[2]), PingMs: (int)ParseLong(cols[3]), SpeedBps: ParseLong(cols[4]),
                NumVpnSessions: (int)ParseLong(cols[7]), UptimeMs: ParseLong(cols[8]),
                TotalUsers: ParseLong(cols[9]), TotalTrafficBytes: ParseLong(cols[10]),
                Operator: cols.Length > 12 ? cols[12] : "", Message: cols.Length > 13 ? cols[13] : "",
                Endpoints: ExtractEndpoints(cols[14])));
        }
        return result;
    }

    // Walks the decoded OpenVPN config top to bottom, tracking the most recent "proto" directive as the
    // protocol that applies to any "remote" line that doesn't name its own (OpenVPN lets a remote line
    // override the ambient proto with a 3rd token: "remote host port tcp-client"). Only a straightforward
    // top-level config is handled - VPN Gate's generated files use a flat proto/remote structure, not
    // per-<connection> blocks with their own nested proto, and this does not attempt to parse those.
    // Distinct (port, protocol) pairs are returned in the order they appear; duplicates are dropped.
    internal static IReadOnlyList<VpnGateEndpoint> ExtractEndpoints(string base64Config)
    {
        if (string.IsNullOrWhiteSpace(base64Config)) return [];
        string decoded;
        try { decoded = Encoding.UTF8.GetString(Convert.FromBase64String(base64Config.Trim())); }
        catch (FormatException) { return []; }

        var endpoints = new List<VpnGateEndpoint>();
        // OpenVPN's own documented default transport when no "proto" directive is present at all.
        VpnGateTransport ambientProto = VpnGateTransport.Udp;

        foreach (var rawLine in decoded.Split('\n'))
        {
            var line = rawLine.Trim();
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;

            if (parts[0] == "proto" && parts.Length >= 2 && TryParseProto(parts[1], out var proto))
            {
                ambientProto = proto;
                continue;
            }

            if (parts[0] != "remote") continue;
            if (parts.Length < 3 || !int.TryParse(parts[2], out var port)) continue;

            var lineProto = parts.Length >= 4 && TryParseProto(parts[3], out var inline) ? inline : ambientProto;
            var endpoint = new VpnGateEndpoint(port, lineProto);
            if (!endpoints.Contains(endpoint)) endpoints.Add(endpoint);
        }
        return endpoints;
    }

    private static bool TryParseProto(string token, out VpnGateTransport proto)
    {
        switch (token.ToLowerInvariant())
        {
            case "tcp":
            case "tcp-client":
            case "tcp-server":
                proto = VpnGateTransport.Tcp;
                return true;
            case "udp":
            case "udp4":
            case "udp6":
                proto = VpnGateTransport.Udp;
                return true;
            default:
                proto = default;
                return false;
        }
    }

    private static long ParseLong(string s) => long.TryParse(s, out var v) ? v : 0;
}
