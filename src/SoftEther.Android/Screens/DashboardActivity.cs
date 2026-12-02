using System.Text;
using System.Linq;
using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Android.Widget;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;
using SoftEther.Rpc.Services;

namespace SoftEther.Droid.Screens;

[Activity(Label = "Server", WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class DashboardActivity : ScreenActivity
{
    private DashboardViewModel _vm = null!;

    protected override int ContentLayout => Resource.Layout.content_dashboard;
    protected override int MenuLayout => Resource.Menu.menu_dashboard;

    protected override ScreenViewModel CreateViewModel() => _vm = new DashboardViewModel(Profile);

    protected override void OnBuilt()
    {
        // The saved name and address are known before anything loads, so they show immediately.
        SetTitleText(Profile.Name);
        Toolbar.Subtitle = $"{Profile.Host}:{Profile.Port}";
        Find<Button>(Resource.Id.add_hub_button).Click += (_, _) => ShowAddHub();
    }

    protected override void OnToolbarMenu(int id)
    {
        if (id == Resource.Id.menu_change_password) ShowChangePassword();
        else if (id == Resource.Id.menu_forget)
            Dialogs.Confirm(this, "Forget this server?",
                $"\"{Profile.Name}\" and its saved password will be removed from this phone. The server itself is not changed.",
                "Forget", () =>
                {
                    _vm.ForgetServer();
                    SetResult(Result.Ok);
                    Finish();
                });
        else base.OnToolbarMenu(id);
    }

    protected override void Render()
    {
        UiKit.SetStats(Find<View>(Resource.Id.stat_strip),
            ("Virtual hubs", _vm.Hubs.Count.ToString()),
            ("Online", _vm.Hubs.Count(h => h.Online).ToString()));

        var hasInfo = _vm.HasInfo;
        foreach (var id in new[] { Resource.Id.info_header, Resource.Id.info_card, Resource.Id.settings_header, Resource.Id.settings_card })
            Find<View>(id).Visibility = hasInfo ? ViewStates.Visible : ViewStates.Gone;

        if (hasInfo)
        {
            var info = UiKit.ResetCard(Find<View>(Resource.Id.info_card));
            UiKit.AddRow(info, _vm.ProductText, "Product");
            UiKit.AddRow(info, _vm.OsText, "Operating system");
            UiKit.AddRow(info, _vm.HostNameText, "Host name");
            UiKit.AddRow(info, _vm.RoleText, "Role");
            UiKit.AddCustom(info, BuildCapabilities(info));

            var settings = UiKit.ResetCard(Find<View>(Resource.Id.settings_card));
            UiKit.AddRow(settings, "Listeners", "TCP ports the server accepts connections on",
                () => OpenScreen<ListenersActivity>(), chevron: true);
            UiKit.AddRow(settings, "TCP connections", "Connections currently open to the server",
                () => OpenScreen<ConnectionsActivity>(), chevron: true);
            if (_vm.ShowOpenVpnSstp)
                UiKit.AddRow(settings, "OpenVPN / SSTP", "Protocol switches, ports and client config", ShowOpenVpnSstp, chevron: true);
            if (_vm.ShowDdns)
                UiKit.AddRow(settings, "Dynamic DNS", "Hostname and current addresses", ShowDdns, chevron: true);
        }

        var hubsCard = Find<View>(Resource.Id.hubs_card);
        UiKit.ShowEmpty(hubsCard, Find<View>(Resource.Id.hubs_empty), _vm.Hubs.Count == 0,
            "No virtual hubs", "Add one with the button above.");
        var hubs = UiKit.ResetCard(hubsCard);
        foreach (var hub in _vm.Hubs)
        {
            var name = hub.Name;
            var row = UiKit.AddRow(hubs, name, null,
                () => OpenScreen<HubDetailActivity>(name), chevron: true, online: hub.Online);
            UiKit.AddChips(row, (hub.UsersText, false), (hub.SessionsText, false));
            UiKit.TrailingText(row, hub.Online ? "Online" : "Offline", good: hub.Online);
        }
    }

    private View BuildCapabilities(LinearLayout parent)
    {
        var view = UiKit.Inflater(this).Inflate(Resource.Layout.item_capabilities, parent, false)!;
        var group = view.FindViewById<ViewGroup>(Resource.Id.cap_chips)!;
        foreach (var cap in _vm.CapChips)
        {
            var chip = UiKit.Inflater(this).Inflate(Resource.Layout.item_chip, group, false)!.JavaCast<TextView>();
            chip.Text = $"{cap.Icon} {cap.Name}";
            chip.Alpha = cap.Supported ? 1f : 0.5f;
            group.AddView(chip);
        }

        var toggle = view.FindViewById<Button>(Resource.Id.cap_toggle)!;
        toggle.Text = _vm.ShowUnavailableCaps ? "Hide unavailable" : "Show unavailable";
        toggle.Click += (_, _) => _vm.ShowUnavailableCaps = !_vm.ShowUnavailableCaps;
        return view;
    }

    private void ShowAddHub() => Dialogs.Form(this, "Add virtual hub",
        form => form
            .Text("name", "Hub name")
            .Text("password", "Hub admin password (optional)", kind: FieldKind.Password)
            .Text("max", "Max sessions (0 = unlimited)", "0", FieldKind.Number)
            .Switch("noenum", "Hide from the hub list for anonymous users"),
        "Create",
        async form =>
        {
            var name = form.Get("name");
            if (name.Length == 0) return "Enter a hub name.";
            if (!uint.TryParse(form.Get("max").Length == 0 ? "0" : form.Get("max"), out var max)) return "Max sessions must be a whole number.";

            var password = form.GetRaw("password");
            var ok = await Changed(_vm.CreateHubAsync(name, password.Length == 0 ? null : password, max, form.GetBool("noenum")));
            return ok ? null : _vm.Status;
        });

    private void ShowChangePassword() => Dialogs.Form(this, "Change admin password",
        form => form
            .Note("This changes the server's administrator password. The copy saved on this phone is updated too.")
            .Text("new", "New password", kind: FieldKind.Password)
            .Text("confirm", "Repeat new password", kind: FieldKind.Password),
        "Change",
        async form =>
        {
            var password = form.GetRaw("new");
            if (password.Length == 0) return "Enter a new password.";
            if (password != form.GetRaw("confirm")) return "The two passwords don't match.";
            return await _vm.ChangeAdminPasswordAsync(password) ? null : _vm.Status;
        });

    private void ShowOpenVpnSstp() => Launch(async () =>
    {
        var current = await _vm.LoadOpenVpnSstpAsync();
        if (current is null) return;

        Dialogs.Form(this, "OpenVPN / SSTP",
            form => form
                .Switch("openvpn", "OpenVPN", current.OpenVpnEnabled)
                .Text("ports", "OpenVPN UDP ports (comma separated)", current.OpenVpnPorts)
                .Switch("sstp", "SSTP", current.SstpEnabled),
            "Save",
            async form =>
            {
                var config = new OpenVpnSstpConfig(form.GetBool("openvpn"), form.Get("ports"), form.GetBool("sstp"));
                return await Changed(_vm.SaveOpenVpnSstpAsync(config)) ? null : _vm.Status;
            },
            neutral: "Client config", onNeutral: _ => GenerateClientConfig());
    });

    private void GenerateClientConfig() => Launch(async () =>
    {
        var sample = await _vm.GenerateOpenVpnConfigAsync();
        if (sample is null) return;
        if (sample.Content.Length == 0)
        {
            ShowBanner("The server returned an empty client config.");
            return;
        }
        SaveFile(sample.FileName, sample.Content);
    });

    private void ShowDdns() => Launch(async () =>
    {
        var status = await _vm.LoadDdnsStatusAsync();
        if (status is null) return;

        var summary = new StringBuilder();
        summary.AppendLine($"Address: {(string.IsNullOrEmpty(status.CurrentFqdn) ? "(none)" : status.CurrentFqdn)}");
        summary.AppendLine($"IPv4: {(string.IsNullOrEmpty(status.CurrentIPv4) ? "(none)" : status.CurrentIPv4)}");
        summary.Append($"IPv6: {(string.IsNullOrEmpty(status.CurrentIPv6) ? "(none)" : status.CurrentIPv6)}");
        if (!string.IsNullOrEmpty(status.LastErrorIPv4)) summary.Append($"\nIPv4 error: {status.LastErrorIPv4}");
        if (!string.IsNullOrEmpty(status.LastErrorIPv6)) summary.Append($"\nIPv6 error: {status.LastErrorIPv6}");

        Dialogs.Form(this, "Dynamic DNS",
            form => form
                .Note(summary.ToString())
                .Text("host", "Hostname", status.CurrentHostName),
            "Change hostname",
            async form =>
            {
                var host = form.Get("host");
                if (host.Length == 0) return "Enter a hostname.";
                return await Changed(_vm.ChangeDdnsHostnameAsync(host)) ? null : _vm.Status;
            });
    });
}
