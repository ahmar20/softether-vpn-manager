using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Widget;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;

namespace SoftEther.Droid.Screens;

// Home: saved VPN Servers and saved VPN Clients, both on one page - two clearly separate sections (each
// with its own "+ Add" button) since they talk to two completely different, unrelated protocols. Purely
// local, so it reloads straight from storage whenever it appears.
[Activity(Label = "@string/app_name",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class ServersActivity : BaseActivity
{
    private readonly ServerListViewModel _serverVm = new();
    private readonly ClientListViewModel _clientVm = new();
    private bool _revealed;

    protected override int ContentLayout => Resource.Layout.content_servers;
    protected override bool PullToRefresh => true;
    protected override bool ShowBackButton => false;

    protected override void OnReady(Bundle? savedInstanceState)
    {
        SetTitleText(GetString(Resource.String.app_name));
        Find<Button>(Resource.Id.add_server_button).Click += (_, _) => StartChild(new Intent(this, typeof(AddServerActivity)));
        Find<Button>(Resource.Id.add_client_button).Click += (_, _) => StartChild(new Intent(this, typeof(AddClientActivity)));
        Swipe.Refresh += (_, _) =>
        {
            Redraw();
            Swipe.Refreshing = false;
        };
    }

    protected override void OnResume()
    {
        base.OnResume();

        if (ServerListViewModel.ShouldShowOnboarding)
        {
            StartActivity(new Intent(this, typeof(OnboardingActivity)));
            return;
        }
        Redraw();
    }

    protected override void OnChildChanged() => Redraw();

    private void Redraw()
    {
        _serverVm.Reload();
        _clientVm.Reload();

        var serverCard = Find<View>(Resource.Id.servers_card);
        var serverEmpty = Find<View>(Resource.Id.servers_empty);
        UiKit.ShowEmpty(serverCard, serverEmpty, _serverVm.Profiles.Count == 0, "No servers yet", "Tap + Add server above.");

        var serverList = UiKit.ResetCard(serverCard);
        foreach (var profile in _serverVm.Profiles)
        {
            var id = profile.Id.ToString();
            UiKit.AddRow(serverList, profile.Name, $"{profile.Host}:{profile.Port}",
                onClick: () =>
                {
                    var intent = new Intent(this, typeof(DashboardActivity));
                    intent.PutExtra(ScreenActivity.ExtraProfileId, id);
                    StartActivity(intent);
                },
                chevron: true, monoSubtitle: true);
        }

        var clientCard = Find<View>(Resource.Id.clients_card);
        var clientEmpty = Find<View>(Resource.Id.clients_empty);
        UiKit.ShowEmpty(clientCard, clientEmpty, _clientVm.Profiles.Count == 0, "No VPN Clients yet", "Tap + Add VPN Client above.");

        var clientList = UiKit.ResetCard(clientCard);
        foreach (var profile in _clientVm.Profiles)
        {
            var id = profile.Id.ToString();
            UiKit.AddRow(clientList, profile.Name, $"{profile.Host}:{profile.Port}",
                onClick: () =>
                {
                    var intent = new Intent(this, typeof(ClientAccountsActivity));
                    intent.PutExtra(ClientScreenActivity.ExtraProfileId, id);
                    StartActivity(intent);
                },
                chevron: true, monoSubtitle: true);
        }

        if (!_revealed)
        {
            _revealed = true;
            UiKit.Reveal(Body);
        }
    }
}
