using Android.App;
using Android.Content.PM;
using Android.Views;
using SoftEther.App.Core.Storage;
using SoftEther.App.Core.VpnGate;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;
using System.Linq;

namespace SoftEther.Droid.Screens;

// Lets the user browse VPN Gate's public server list and import one as a connection account on the VPN
// Client this was opened for. Launched with StartChild from ClientAccountsActivity (ExtraProfileId =
// the target ClientProfile), so a successful import bubbles back via OnChildChanged the same way any
// other change to that screen does - no extra plumbing needed to make the accounts list refresh.
//
// Deliberately not a ScreenActivity/ClientScreenActivity: both of those bind to one profile's own
// RPC-backed view model and reload it on every appear, which is wrong here - the VPN Gate list comes
// from the internet, not from the VPN Client, and should only be (re)fetched on an explicit pull-to-
// refresh or the first load.
[Activity(Label = "Browse VPN Gate",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class VpnGateBrowserActivity : BaseActivity
{
    public const string ExtraProfileId = ClientScreenActivity.ExtraProfileId;

    private ClientProfile _profile = null!;
    private VpnGateBrowserViewModel _vm = null!;
    private bool _loadedOnce;

    protected override int ContentLayout => Resource.Layout.content_list;
    protected override bool PullToRefresh => true;
    protected override int MenuLayout => Resource.Menu.menu_vpn_gate_browser;

    protected override void OnReady(Android.OS.Bundle? savedInstanceState)
    {
        var id = Intent?.GetStringExtra(ExtraProfileId);
        var profile = ClientProfileStore.LoadAll().FirstOrDefault(p => p.Id.ToString() == id);
        if (profile is null) { Finish(); return; }

        _profile = profile;
        _vm = new VpnGateBrowserViewModel(_profile);
        _vm.PropertyChanged += (_, e) => RunOnUiThread(() =>
        {
            switch (e.PropertyName)
            {
                case nameof(VpnGateBrowserViewModel.IsInitialLoading):
                    if (_vm.IsInitialLoading) ShowSkeleton();
                    break;
                case nameof(VpnGateBrowserViewModel.Status):
                case nameof(VpnGateBrowserViewModel.HasStatus):
                    ShowBanner(_vm.Status);
                    break;
                case nameof(VpnGateBrowserViewModel.IsBusy):
                    Progress.Visibility = _vm.IsBusy && !Swipe.Refreshing ? ViewStates.Visible : ViewStates.Invisible;
                    break;
            }
            if (_vm.HasLoadedOnce) Render();
        });

        SetTitleText("Browse VPN Gate");
        Toolbar.Subtitle = $"Importing into \"{_profile.Name}\"";

        Swipe.Refresh += (_, _) => Launch(async () =>
        {
            try { await _vm.RefreshAsync(); }
            finally { Swipe.Refreshing = false; }
        });

        ShowSkeleton();
        Launch(LoadOnceAsync);
    }

    protected override void OnToolbarMenu(int id)
    {
        if (id == Resource.Id.menu_refresh) Launch(_vm.RefreshAsync);
        else base.OnToolbarMenu(id);
    }

    private async Task LoadOnceAsync()
    {
        if (_loadedOnce) return;
        _loadedOnce = true;
        await _vm.RefreshAsync();
    }

    private void Render()
    {
        HideSkeleton();

        var card = Find<View>(Resource.Id.list_card);
        UiKit.ShowEmpty(card, Find<View>(Resource.Id.list_empty), _vm.Servers.Count == 0,
            "No servers loaded", "Pull down to refresh the list.");

        var list = UiKit.ResetCard(card);
        foreach (var item in _vm.Servers)
        {
            var server = item;
            var subtitle = $"{server.DisplayHost}:{server.BestTcpPort}";
            var row = UiKit.AddRow(list, $"{server.CountryLong} - {server.DisplayHost}", subtitle,
                onClick: () => ShowImportForm(server), chevron: true, monoSubtitle: true);
            UiKit.AddChips(row,
                ($"Score {server.Score:N0}", false),
                ($"{server.PingMs} ms", false),
                (FormatSpeed(server.SpeedBps), false),
                ($"{server.NumVpnSessions} sessions", false));
        }
    }

    private void ShowImportForm(VpnGateServer server)
    {
        var suggestedName = $"{server.CountryShort} - {server.HostName}";
        var portChoices = VpnGateBrowserViewModel.PortChoices(server);

        Dialogs.Form(this, "Import VPN Gate server",
            form => form
                .Note($"Host: {server.DisplayHost}\n" +
                      $"Hub: {VpnGateBrowserViewModel.HubName}  User: {VpnGateBrowserViewModel.Username}\n\n" +
                      "VPN Gate is a public, volunteer-run relay network - servers come and go, and a " +
                      "few don't accept a manual connection even with the right settings. If this one " +
                      "fails to connect after importing, try another.\n\n" +
                      "Only this server's TCP port(s) are offered below - SoftEther's own protocol is " +
                      "TCP-only.")
                .Text("name", "Connection name", suggestedName)
                .Choice("port", "Port", [.. portChoices.Select(c => c.Label)], 0),
            "Import",
            async form =>
            {
                var name = form.Get("name");
                if (name.Length == 0) return "Enter a connection name.";
                var port = portChoices[form.GetIndex("port")].Port;

                var ok = await _vm.ImportAsync(server, name, port);
                if (ok) { SetResult(Result.Ok); Finish(); }
                return ok ? null : _vm.Status;
            });
    }

    private static string FormatSpeed(long bitsPerSecond)
    {
        double b = bitsPerSecond;
        string[] units = ["bps", "Kbps", "Mbps", "Gbps"];
        var i = 0;
        while (b >= 1000 && i < units.Length - 1) { b /= 1000; i++; }
        return $"{b:0.#} {units[i]}";
    }
}
