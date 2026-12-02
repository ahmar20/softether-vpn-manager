using CommunityToolkit.Mvvm.ComponentModel;
using SoftEther.App.Core.Storage;

namespace SoftEther.App.Core.ViewModels;

// Home screen for VPN Clients: saved VPN Client management connections. Purely local - no network.
public sealed class ClientListViewModel : ObservableObject
{
    private IReadOnlyList<ClientProfile> _profiles = [];

    public IReadOnlyList<ClientProfile> Profiles { get => _profiles; private set => SetProperty(ref _profiles, value); }

    public void Reload() => Profiles = ClientProfileStore.LoadAll();
}
