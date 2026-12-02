using CommunityToolkit.Mvvm.ComponentModel;
using SoftEther.App.Core.Storage;

namespace SoftEther.App.Core.ViewModels;

// The home screen: saved servers. Purely local - no network.
public sealed class ServerListViewModel : ObservableObject
{
    private IReadOnlyList<ServerProfile> _profiles = [];

    public IReadOnlyList<ServerProfile> Profiles { get => _profiles; private set => SetProperty(ref _profiles, value); }

    public static bool ShouldShowOnboarding => !ProfileStore.HasSeenOnboarding;

    public static void MarkOnboardingSeen() => ProfileStore.HasSeenOnboarding = true;

    // Call whenever the screen appears so a server just added or forgotten shows up.
    public void Reload() => Profiles = ProfileStore.LoadAll();
}
