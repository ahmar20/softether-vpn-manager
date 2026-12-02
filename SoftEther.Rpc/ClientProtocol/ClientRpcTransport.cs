using System.Net.Sockets;
using System.Text;

namespace SoftEther.Rpc.ClientProtocol;

// Talks to a SoftEther VPN Client's admin interface (its "management port", default 9931 -
// GC_CLIENT_CONFIG_PORT in the SoftEtherVPN source). Unlike the VPN Server's admin API, the VPN Client
// has no JSON-RPC: this is the original binary protocol, and critically it is plain TCP - no TLS at any
// point. The connect handshake sends the admin password's SHA-0 hash in the clear, and every RPC call
// afterwards is unencrypted PACK data. This is fine for "localhost" (the usual case, e.g. vpncmd talking
// to the VPN Client service on the same machine) but means anyone who can see the TCP traffic between
// this app and the VPN Client's host can read the password hash and all traffic. Flagged to the user:
// only point this at a VPN Client whose management port is not exposed beyond a network you trust.
//
// Verified against src/Cedar/Client.c (CcConnectRpcEx) and src/Cedar/Remote.c in the SoftEtherVPN source:
//   1. Connect a plain TCP socket to host:port.
//   2. Send u32 rpc_mode = 1 (CLIENT_RPC_MODE_MANAGEMENT), big-endian.
//   3. Send the 20-byte SHA-0 hash of the admin password's raw bytes (NOT HashPassword - the client
//      management password has no username mixed in, just Sha0(password)).
//   4. Read a u32 big-endian result code: 0 = ok, 1 = bad password, 2 = remote management is disabled
//      on that VPN Client, anything else = treat as failure.
//   5. From here every call is: u32 big-endian length, that many PACK bytes; the response is the same
//      framing, with the PACK fields "error" (0 = ok) and "error_code" (SoftEther's ERR_* code) on failure.
public sealed class ClientRpcTransport : IAsyncDisposable
{
    private readonly TcpClient _tcp;
    private readonly NetworkStream _stream;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private ClientRpcTransport(TcpClient tcp, NetworkStream stream)
    {
        _tcp = tcp;
        _stream = stream;
    }

    public bool IsFaulted { get; private set; }

    public static async Task<ClientRpcTransport> ConnectAsync(string host, int port, string adminPassword, CancellationToken ct = default)
    {
        var tcp = new TcpClient();
        try
        {
            await tcp.ConnectAsync(host, port, ct);
            var stream = tcp.GetStream();

            await WriteU32Async(stream, 1 /* CLIENT_RPC_MODE_MANAGEMENT */, ct);
            await stream.WriteAsync(Sha0.Hash(Encoding.UTF8.GetBytes(adminPassword)), ct);
            await stream.FlushAsync(ct);

            var result = await ReadU32Async(stream, ct);
            if (result != 0)
            {
                tcp.Dispose();
                throw result switch
                {
                    1 => new ClientRpcException(result, "The VPN Client rejected the admin password."),
                    2 => new ClientRpcException(result, "Remote management is disabled on this VPN Client."),
                    _ => new ClientRpcException(result, $"The VPN Client refused the connection (code {result}).")
                };
            }

            return new ClientRpcTransport(tcp, stream);
        }
        catch
        {
            tcp.Dispose();
            throw;
        }
    }

    // Sends one call and returns its response PACK. Throws ClientRpcException if the VPN Client reports
    // an error for this call.
    public async Task<Pack> CallAsync(string functionName, Pack? request, CancellationToken ct = default)
    {
        request ??= new Pack();
        request.AddStr("function_name", functionName);

        await _lock.WaitAsync(ct);
        try
        {
            var body = request.ToBytes();
            await WriteU32Async(_stream, (uint)body.Length, ct);
            await _stream.WriteAsync(body, ct);
            await _stream.FlushAsync(ct);

            var size = await ReadU32Async(_stream, ct);
            var buffer = new byte[size];
            await ReadExactAsync(_stream, buffer, ct);

            var response = Pack.FromBytes(buffer);
            if (response.GetInt("error") != 0)
                throw new ClientRpcException(response.GetInt("error_code"), DescribeError(response.GetInt("error_code")));
            return response;
        }
        catch (Exception) when (MarkFaulted())
        {
            throw; // never reached - MarkFaulted always returns false
        }
        finally { _lock.Release(); }
    }

    private bool MarkFaulted()
    {
        IsFaulted = true;
        return false;
    }

    private static string DescribeError(uint code) => $"The VPN Client reported error {code}.";

    private static async Task WriteU32Async(Stream s, uint value, CancellationToken ct)
    {
        var buffer = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(buffer, value);
        await s.WriteAsync(buffer, ct);
    }

    private static async Task<uint> ReadU32Async(Stream s, CancellationToken ct)
    {
        var buffer = new byte[4];
        await ReadExactAsync(s, buffer, ct);
        return System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(buffer);
    }

    private static async Task ReadExactAsync(Stream s, byte[] buffer, CancellationToken ct)
    {
        var read = 0;
        while (read < buffer.Length)
        {
            var n = await s.ReadAsync(buffer.AsMemory(read), ct);
            if (n == 0) throw new EndOfStreamException("The VPN Client closed the connection.");
            read += n;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stream.DisposeAsync();
        _tcp.Dispose();
        _lock.Dispose();
    }
}
