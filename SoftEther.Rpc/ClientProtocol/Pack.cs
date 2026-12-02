using System.Text;

namespace SoftEther.Rpc.ClientProtocol;

// SoftEther's binary "PACK" serialization, used by the VPN Client's raw-socket admin RPC (there is no
// JSON-RPC for the client, only for the server). Verified byte-for-byte against src/Mayaqua/Pack.c and
// src/Mayaqua/Memory.c (ReadBufInt/WriteBufInt/ReadBufStr/WriteBufStr) in the SoftEtherVPN source:
//
//   PACK    := u32 elementCount, element*
//   element := wireStr name, u32 type, u32 valueCount, value{valueCount}  (type picks the value's shape)
//   value   := type 0 (Int)    -> u32 big-endian
//              type 1 (Data)   -> u32 length, length raw bytes
//              type 2 (Str)    -> u32 length (no +1), length raw ASCII bytes
//              type 3 (UniStr) -> u32 utf8ByteLength+1, that many UTF-8 bytes INCLUDING a trailing 0x00
//              type 4 (Int64)  -> u64 big-endian
//   wireStr := u32 (charLength+1), charLength raw ASCII bytes   (element names only; a leftover C
//              null-terminator convention - the reader subtracts 1 from the length it read)
//
// All integers are big-endian (network byte order), matching Endian32/Endian64 on the little-endian
// hosts SoftEther actually ships on.
public sealed class Pack
{
    private const int TypeInt = 0;
    private const int TypeData = 1;
    private const int TypeStr = 2;
    private const int TypeUniStr = 3;
    private const int TypeInt64 = 4;

    private readonly List<(string Name, int Type, List<object> Values)> _elements = [];

    public void AddInt(string name, uint value) => Add(name, TypeInt, value);
    public void AddBool(string name, bool value) => Add(name, TypeInt, value ? 1u : 0u);
    public void AddInt64(string name, ulong value) => Add(name, TypeInt64, value);
    public void AddData(string name, byte[] value) => Add(name, TypeData, value);
    public void AddStr(string name, string value) => Add(name, TypeStr, value);
    public void AddUniStr(string name, string value) => Add(name, TypeUniStr, value);

    private void Add(string name, int type, object value)
    {
        var existing = _elements.FirstOrDefault(e => e.Name == name);
        if (existing.Values is not null && existing.Type == type) { existing.Values.Add(value); return; }
        _elements.Add((name, type, [value]));
    }

    public uint GetInt(string name, int index = 0) => Find(name, TypeInt, index) is uint v ? v : 0;
    public bool GetBool(string name, int index = 0) => GetInt(name, index) != 0;
    public ulong GetInt64(string name, int index = 0) => Find(name, TypeInt64, index) is ulong v ? v : 0;
    public byte[]? GetData(string name, int index = 0) => Find(name, TypeData, index) as byte[];
    public string GetStr(string name, int index = 0) => Find(name, TypeStr, index) as string ?? "";
    public string GetUniStr(string name, int index = 0) => Find(name, TypeUniStr, index) as string ?? "";

    public int Count(string name) => _elements.FirstOrDefault(e => e.Name == name).Values?.Count ?? 0;

    private object? Find(string name, int type, int index)
    {
        var e = _elements.FirstOrDefault(x => x.Name == name);
        if (e.Values is null || e.Type != type || index >= e.Values.Count) return null;
        return e.Values[index];
    }

    public byte[] ToBytes()
    {
        using var ms = new MemoryStream();
        WriteU32(ms, (uint)_elements.Count);
        foreach (var (name, type, values) in _elements)
        {
            WriteWireStr(ms, name);
            WriteU32(ms, (uint)type);
            WriteU32(ms, (uint)values.Count);
            foreach (var value in values) WriteValue(ms, type, value);
        }
        return ms.ToArray();
    }

    public static Pack FromBytes(byte[] data)
    {
        var pack = new Pack();
        using var ms = new MemoryStream(data);
        var count = ReadU32(ms);
        for (var i = 0; i < count; i++)
        {
            var name = ReadWireStr(ms);
            var type = (int)ReadU32(ms);
            var valueCount = ReadU32(ms);
            var values = new List<object>((int)valueCount);
            for (var j = 0; j < valueCount; j++) values.Add(ReadValue(ms, type));
            pack._elements.Add((name, type, values));
        }
        return pack;
    }

    private static void WriteValue(Stream s, int type, object value)
    {
        switch (type)
        {
            case TypeInt: WriteU32(s, (uint)value); break;
            case TypeInt64: WriteU64(s, (ulong)value); break;
            case TypeData:
                var data = (byte[])value;
                WriteU32(s, (uint)data.Length);
                s.Write(data);
                break;
            case TypeStr:
                var ascii = Encoding.ASCII.GetBytes((string)value);
                WriteU32(s, (uint)ascii.Length);
                s.Write(ascii);
                break;
            case TypeUniStr:
                // Wire length includes the trailing null byte the C implementation always appends.
                var utf8 = Encoding.UTF8.GetBytes((string)value);
                WriteU32(s, (uint)utf8.Length + 1);
                s.Write(utf8);
                s.WriteByte(0);
                break;
        }
    }

    private static object ReadValue(Stream s, int type) => type switch
    {
        TypeInt => ReadU32(s),
        TypeInt64 => ReadU64(s),
        TypeData => ReadBytes(s, (int)ReadU32(s)),
        TypeStr => Encoding.ASCII.GetString(ReadBytes(s, (int)ReadU32(s))),
        // Wire length includes a trailing null byte; strip it before UTF-8 decoding.
        TypeUniStr => DecodeUniStr(ReadBytes(s, (int)ReadU32(s))),
        _ => throw new InvalidDataException($"Unknown PACK value type {type}.")
    };

    private static string DecodeUniStr(byte[] bytes)
    {
        var length = bytes.Length > 0 && bytes[^1] == 0 ? bytes.Length - 1 : bytes.Length;
        return Encoding.UTF8.GetString(bytes, 0, length);
    }

    // Element-name strings use the +1/-1 convention from the C string-length wire format.
    private static void WriteWireStr(Stream s, string value)
    {
        var bytes = Encoding.ASCII.GetBytes(value);
        WriteU32(s, (uint)bytes.Length + 1);
        s.Write(bytes);
    }

    private static string ReadWireStr(Stream s)
    {
        var declared = (int)ReadU32(s);
        var length = declared > 0 ? declared - 1 : 0;
        return Encoding.ASCII.GetString(ReadBytes(s, length));
    }

    private static void WriteU32(Stream s, uint value)
    {
        Span<byte> b = stackalloc byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(b, value);
        s.Write(b);
    }

    private static void WriteU64(Stream s, ulong value)
    {
        Span<byte> b = stackalloc byte[8];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64BigEndian(b, value);
        s.Write(b);
    }

    private static uint ReadU32(Stream s) =>
        System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(ReadBytes(s, 4));

    private static ulong ReadU64(Stream s) =>
        System.Buffers.Binary.BinaryPrimitives.ReadUInt64BigEndian(ReadBytes(s, 8));

    private static byte[] ReadBytes(Stream s, int count)
    {
        if (count == 0) return [];
        var buffer = new byte[count];
        var read = 0;
        while (read < count)
        {
            var n = s.Read(buffer, read, count - read);
            if (n == 0) throw new EndOfStreamException("Unexpected end of PACK data.");
            read += n;
        }
        return buffer;
    }
}
