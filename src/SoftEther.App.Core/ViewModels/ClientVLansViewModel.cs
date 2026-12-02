using SoftEther.App.Core.Storage;
using SoftEther.Rpc.ClientProtocol;

namespace SoftEther.App.Core.ViewModels;

// The VPN Client's virtual network adapters ("Virtual LAN cards") - a device-wide resource shared by
// every account on this VPN Client, so it gets its own screen rather than living under one connection.
public sealed class ClientVLansViewModel(ClientProfile profile) : ClientScreenViewModel(profile)
{
    private IReadOnlyList<ClientVLanRow> _adapters = [];

    public IReadOnlyList<ClientVLanRow> Adapters { get => _adapters; private set => SetProperty(ref _adapters, value); }

    protected override async Task LoadAsync(ClientRpcService service) => Adapters = await service.ListVLansAsync();

    public Task<bool> CreateAsync(string deviceName) => WriteAsync(s => s.CreateVLanAsync(deviceName));

    public Task<bool> DeleteAsync(string deviceName) => WriteAsync(s => s.DeleteVLanAsync(deviceName));

    public Task<bool> EnableAsync(string deviceName) => WriteAsync(s => s.EnableVLanAsync(deviceName));

    public Task<bool> DisableAsync(string deviceName) => WriteAsync(s => s.DisableVLanAsync(deviceName));
}
