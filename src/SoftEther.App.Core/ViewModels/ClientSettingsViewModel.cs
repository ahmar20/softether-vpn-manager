using SoftEther.App.Core.Storage;
using SoftEther.Rpc.ClientProtocol;

namespace SoftEther.App.Core.ViewModels;

// VPN-Client-wide settings: remote management, the keep-alive pinger, and (SoftEtherVPN_Stable only)
// TunnelCrack protection - all apply to the whole VPN Client service, not to one saved connection, which
// is why this is its own screen/view model rather than living on ClientAccountsViewModel.
public sealed class ClientSettingsViewModel(ClientProfile profile) : ClientScreenViewModel(profile)
{
    private ClientConfig? _config;
    private ClientPasswordSetting? _passwordSetting;

    public ClientConfig? Config { get => _config; private set => SetProperty(ref _config, value); }
    public ClientPasswordSetting? PasswordSetting { get => _passwordSetting; private set => SetProperty(ref _passwordSetting, value); }

    protected override async Task LoadAsync(ClientRpcService service)
    {
        Config = await service.GetClientConfigAsync();
        PasswordSetting = await service.GetPasswordSettingAsync();
    }

    public Task<bool> SaveConfigAsync(ClientConfig config) => WriteAsync(s => s.SetClientConfigAsync(config));

    // remoteOnly: true requires the password only for connections from another machine, false requires it
    // even locally too (RPC_CLIENT_PASSWORD.PasswordRemoteOnly) - matches the official "Allow Remote
    // Management" dialog's own behaviour.
    public Task<bool> SetPasswordAsync(string newPassword, bool remoteOnly) =>
        WriteAsync(s => s.SetPasswordAsync(newPassword, remoteOnly));
}
