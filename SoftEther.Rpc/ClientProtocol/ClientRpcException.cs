namespace SoftEther.Rpc.ClientProtocol;

public sealed class ClientRpcException(uint errorCode, string message) : Exception(message)
{
    public uint ErrorCode { get; } = errorCode;
}
