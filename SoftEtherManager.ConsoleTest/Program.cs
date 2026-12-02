using SoftEther.Rpc.Services;
using SoftEther.Rpc.Transport;

Console.Write("Router IP or host: ");
var host = Console.ReadLine()?.Trim() ?? "";

Console.Write("Admin port [5555]: ");
var portInput = Console.ReadLine()?.Trim();
var port = string.IsNullOrEmpty(portInput) ? 5555 : int.Parse(portInput);

Console.Write("Admin password: ");
var password = ReadPassword();

var cert = await CertificateProbe.FetchAsync(host, port);
Console.WriteLine($"Server certificate: {cert.Subject}");
Console.WriteLine($"SHA-256: {cert.Sha256}");
Console.Write("Trust this server? (y/n) ");
if (Console.ReadLine()?.Trim().ToLowerInvariant() != "y") return;

using var rpc = new SoftEtherRpcClient(new ServerConnectionOptions
{
    Host = host,
    Port = port,
    AdminPassword = password,
    PinnedCertSha256 = cert.Sha256
});

var server = new ServerService(rpc);
var info = await server.GetSummaryAsync();
Console.WriteLine($"{info.ProductName} {info.Version} on {info.Os}");

foreach (var hub in await server.ListHubsAsync())
    Console.WriteLine($"Hub {hub.Name}: online={hub.Online}, users={hub.Users}, sessions={hub.Sessions}");

// Reads input without echoing it to the console, so the password isn't visible on screen.
static string ReadPassword()
{
    var pass = new System.Text.StringBuilder();
    ConsoleKeyInfo key;
    while ((key = Console.ReadKey(intercept: true)).Key != ConsoleKey.Enter)
    {
        if (key.Key == ConsoleKey.Backspace && pass.Length > 0)
        {
            pass.Remove(pass.Length - 1, 1);
            Console.Write("\b \b");
        }
        else if (!char.IsControl(key.KeyChar))
        {
            pass.Append(key.KeyChar);
            Console.Write("*");
        }
    }
    Console.WriteLine();
    return pass.ToString();
}
