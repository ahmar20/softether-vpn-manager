using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace SoftEther.Rpc.Transport;

public sealed record ServerCertificateInfo(string Sha256, string Subject, DateTime NotAfterUtc);

public static class CertificateProbe
{
    public static string Normalize(string fingerprint) =>
        fingerprint.Replace(":", "").Replace(" ", "").ToUpperInvariant();

    public static async Task<ServerCertificateInfo> FetchAsync(
        string host, int port, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(10));

        using var tcp = new TcpClient();
        await tcp.ConnectAsync(host, port, cts.Token).ConfigureAwait(false);

        X509Certificate2? seen = null;
        using var ssl = new SslStream(tcp.GetStream(), false, (_, cert, _, _) =>
        {
            if (cert is not null) seen = new X509Certificate2(cert);
            return true; // accepted only to read it; the app asks the user before trusting
        });

        await ssl.AuthenticateAsClientAsync(
            new SslClientAuthenticationOptions { TargetHost = host },
            cts.Token).ConfigureAwait(false);

        if (seen is null)
            throw new InvalidOperationException("The server did not present a certificate.");

        return new ServerCertificateInfo(
            seen.GetCertHashString(HashAlgorithmName.SHA256),
            seen.Subject,
            seen.NotAfter.ToUniversalTime());
    }
}
