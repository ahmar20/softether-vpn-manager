namespace SoftEther.Rpc.ClientProtocol;

// SoftEther's VPN Client admin RPC hashes the admin password (and user passwords) with genuine SHA-0,
// not SHA-1: the message-schedule expansion step skips the left-rotate-by-1 that SHA-1 added. Verified
// against src/Mayaqua/Encrypt.c (MY_SHA0_Transform) in the SoftEtherVPN source - .NET has no built-in
// SHA-0, so it is reimplemented here exactly.
internal static class Sha0
{
    public const int DigestSize = 20;

    public static byte[] Hash(byte[] data)
    {
        uint[] state = [0x67452301, 0xEFCDAB89, 0x98BADCFE, 0x10325476, 0xC3D2E1F0];

        var padded = Pad(data);

        for (var offset = 0; offset < padded.Length; offset += 64)
            Transform(state, padded, offset);

        var digest = new byte[DigestSize];
        for (var i = 0; i < 5; i++)
        {
            digest[i * 4] = (byte)(state[i] >> 24);
            digest[i * 4 + 1] = (byte)(state[i] >> 16);
            digest[i * 4 + 2] = (byte)(state[i] >> 8);
            digest[i * 4 + 3] = (byte)state[i];
        }
        return digest;
    }

    private static byte[] Pad(byte[] data)
    {
        var bitLength = (ulong)data.Length * 8;
        var paddedLength = ((data.Length + 8) / 64 + 1) * 64;
        var result = new byte[paddedLength];
        Array.Copy(data, result, data.Length);
        result[data.Length] = 0x80;
        for (var i = 0; i < 8; i++)
            result[paddedLength - 1 - i] = (byte)(bitLength >> (i * 8));
        return result;
    }

    private static void Transform(uint[] state, byte[] block, int offset)
    {
        var w = new uint[80];
        for (var t = 0; t < 16; t++)
        {
            var i = offset + t * 4;
            w[t] = ((uint)block[i] << 24) | ((uint)block[i + 1] << 16) | ((uint)block[i + 2] << 8) | block[i + 3];
        }
        // Genuine SHA-0: no rotation of the XOR'd words (SHA-1 rotates this by 1 bit).
        for (var t = 16; t < 80; t++)
            w[t] = w[t - 3] ^ w[t - 8] ^ w[t - 14] ^ w[t - 16];

        uint a = state[0], b = state[1], c = state[2], d = state[3], e = state[4];
        for (var t = 0; t < 80; t++)
        {
            uint f, k;
            if (t < 20) { f = (b & c) | (~b & d); k = 0x5A827999; }
            else if (t < 40) { f = b ^ c ^ d; k = 0x6ED9EBA1; }
            else if (t < 60) { f = (b & c) | (b & d) | (c & d); k = 0x8F1BBCDC; }
            else { f = b ^ c ^ d; k = 0xCA62C1D6; }

            var temp = RotateLeft(a, 5) + f + e + k + w[t];
            e = d; d = c; c = RotateLeft(b, 30); b = a; a = temp;
        }

        state[0] += a; state[1] += b; state[2] += c; state[3] += d; state[4] += e;
    }

    private static uint RotateLeft(uint value, int bits) => (value << bits) | (value >> (32 - bits));
}
