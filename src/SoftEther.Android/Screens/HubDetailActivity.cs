using System.Text;
using System.Linq;
using Android.App;
using Android.Content.PM;
using Android.Views;
using Android.Widget;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;
using SoftEther.Rpc.Services;

namespace SoftEther.Droid.Screens;

[Activity(Label = "Hub", WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class HubDetailActivity : ScreenActivity
{
    private HubDetailViewModel _vm = null!;
    private string _userFilter = "";

    protected override int ContentLayout => Resource.Layout.content_hub_detail;
    protected override int MenuLayout => Resource.Menu.menu_hub_detail;

    protected override ScreenViewModel CreateViewModel() => _vm = new HubDetailViewModel(Profile, HubName);

    protected override void OnBuilt()
    {
        SetTitleText(HubName);
        Toolbar.Subtitle = Profile.Name;
        Find<Button>(Resource.Id.add_user_button).Click += (_, _) =>
        {
            UserEditHandoff.User = null;
            OpenScreen<UserEditActivity>(HubName);
        };
        Find<EditText>(Resource.Id.search_input).TextChanged += (_, e) => { _userFilter = e.Text?.ToString() ?? ""; Render(); };
    }

    protected override void OnToolbarMenu(int id)
    {
        if (id == Resource.Id.menu_edit_hub) ShowEditHub();
        else if (id == Resource.Id.menu_delete_hub) ShowDeleteHub();
        else base.OnToolbarMenu(id);
    }

    protected override void Render()
    {
        UiKit.SetStats(Find<View>(Resource.Id.stat_strip),
            ("Status", _vm.Online ? "Online" : "Offline"),
            ("Users", _vm.Users.Count.ToString()),
            ("Sessions", _vm.Sessions.Count.ToString()));

        // Hub state.
        var hub = UiKit.ResetCard(Find<View>(Resource.Id.hub_card));
        var onlineRow = UiKit.AddRow(hub, "Online", _vm.Online ? "Users can connect to this hub" : "Hub is offline");
        UiKit.TrailingSwitch(onlineRow, _vm.Online, isOn => Launch(async () =>
        {
            if (isOn == _vm.Online) return;
            if (!await Changed(_vm.SetOnlineAsync(isOn))) Redraw();   // failed: put the switch back
        }));
        var limitsRow = UiKit.AddRow(hub, "Limits",
            _vm.NoEnum ? "Hidden from anonymous hub list" : "Listed for anonymous users");
        UiKit.AddChips(limitsRow,
            ($"Max sessions: {(_vm.MaxSessions == 0 ? "unlimited" : _vm.MaxSessions.ToString())}", false));

        // Management screens.
        var manage = UiKit.ResetCard(Find<View>(Resource.Id.manage_card));
        void Add(string title, string subtitle, Action open) => UiKit.AddRow(manage, title, subtitle, open, chevron: true);

        Add("Groups", "Group users and share settings", () => OpenScreen<GroupsActivity>(HubName));
        Add("Access list", "Allow or discard traffic by address", () => OpenScreen<AccessListActivity>(HubName));
        Add("Trusted CAs", "Certificate authorities for certificate login", () => OpenScreen<CaListActivity>(HubName));
        if (_vm.ShowRadius) Add("RADIUS", "External password server", ShowRadius);
        Add("MAC / IP tables", "Devices currently seen on this hub", () => OpenScreen<MacIpTablesActivity>(HubName));
        if (_vm.ShowSecureNat) Add("SecureNAT", "Built-in NAT and DHCP", ShowSecureNat);
        if (_vm.ShowCascade) Add("Cascade links", "Link this hub to another server", () => OpenScreen<CascadeLinksActivity>(HubName));
        Add("Hub logs", "Security and packet logs", () => OpenScreen<HubLogsActivity>(HubName));

        // Sessions.
        Find<TextView>(Resource.Id.sessions_header).Text = _vm.SessionsHeader.ToUpperInvariant();
        var sessionsCard = Find<View>(Resource.Id.sessions_card);
        UiKit.ShowEmpty(sessionsCard, Find<View>(Resource.Id.sessions_empty), _vm.Sessions.Count == 0, "Nobody is connected");
        var sessions = UiKit.ResetCard(sessionsCard);
        foreach (var session in _vm.Sessions)
        {
            var s = session;
            var subtitle = string.Join("\n", new[] { s.ClientInfo, s.SinceText }.Where(t => !string.IsNullOrEmpty(t)));
            var sessionRow = UiKit.AddRow(sessions, s.Username, subtitle,
                () => Dialogs.Confirm(this, "Disconnect session?", $"Disconnect {s.Username}?", "Disconnect",
                    () => Launch(() => Changed(_vm.DisconnectSessionAsync(s.RawName)))));
            UiKit.AddChips(sessionRow, (s.TransferredText, false), (s.TcpText, false));
        }

        // Users.
        var usersCard = Find<View>(Resource.Id.users_card);
        var filteredUsers = string.IsNullOrEmpty(_userFilter)
            ? _vm.Users
            : [.. _vm.Users.Where(u => u.Name.Contains(_userFilter, StringComparison.OrdinalIgnoreCase))];
        UiKit.ShowEmpty(usersCard, Find<View>(Resource.Id.users_empty), filteredUsers.Count == 0,
            _vm.Users.Count == 0 ? "No users yet" : "No users match your search",
            _vm.Users.Count == 0 ? "Add one with the button above." : null);
        var users = UiKit.ResetCard(usersCard);
        foreach (var user in filteredUsers)
        {
            var u = user;
            var row = UiKit.AddRow(users, u.Name + u.DeniedSuffix, null,
                onClick: () => EditUser(u.Name),
                onLongClick: () => Dialogs.Choose(this, u.Name, ["Edit", "Delete"], which =>
                {
                    if (which == 0) EditUser(u.Name);
                    else Dialogs.Confirm(this, "Delete user?", $"Delete {u.Name}? This can't be undone.", "Delete",
                        () => Launch(() => Changed(_vm.DeleteUserAsync(u.Name))));
                }));
            UiKit.AddChips(row, (u.GroupText, false), (u.LastLoginText, false), (u.ExpiresText, false));
            UiKit.TrailingText(row, u.LoginsText);
        }
    }

    private void EditUser(string name) => Launch(async () =>
    {
        var detail = await _vm.LoadUserAsync(name);
        if (detail is null) return;
        UserEditHandoff.User = detail;
        OpenScreen<UserEditActivity>(HubName, i => i.PutExtra(UserEditActivity.ExtraEdit, true));
    });

    private void ShowEditHub() => Dialogs.Form(this, "Edit hub",
        form => form
            .Text("name", "Hub name", HubName, enabled: false)
            .Text("password", "New hub admin password (leave empty to keep)", kind: FieldKind.Password)
            .Text("max", "Max sessions (0 = unlimited)", _vm.MaxSessions.ToString(), FieldKind.Number)
            .Switch("noenum", "Hide from the hub list for anonymous users", _vm.NoEnum),
        "Save",
        async form =>
        {
            if (!uint.TryParse(form.Get("max").Length == 0 ? "0" : form.Get("max"), out var max)) return "Max sessions must be a whole number.";
            var password = form.GetRaw("password");
            var ok = await Changed(_vm.EditHubAsync(HubName, password.Length == 0 ? null : password, max, form.GetBool("noenum")));
            return ok ? null : _vm.Status;
        });

    // Deleting a hub removes its users and settings, so the user has to type its name.
    private void ShowDeleteHub() => Dialogs.Form(this, "Delete hub",
        form => form
            .Note($"This permanently deletes the hub \"{HubName}\" with all its users, groups and settings. Type the hub name to confirm.")
            .Text("confirm", "Hub name"),
        "Delete",
        async form =>
        {
            if (form.Get("confirm") != HubName) return "The name doesn't match.";
            if (!await Changed(_vm.DeleteHubAsync())) return _vm.Status;
            Finish();
            return null;
        });

    private void ShowRadius() => Launch(async () =>
    {
        var current = await _vm.LoadRadiusAsync();
        if (current is null) return;

        Dialogs.Form(this, "RADIUS",
            form => form
                .Note("Leave the server empty to turn RADIUS off for this hub.")
                .Text("server", "RADIUS server", current.ServerName, FieldKind.Uri)
                .Text("port", "Port", current.Port.ToString(), FieldKind.Number)
                .Text("secret", "Shared secret", current.Secret, FieldKind.Password)
                .Text("retry", "Retry interval (seconds)", current.RetryIntervalSeconds.ToString(), FieldKind.Number),
            "Save",
            async form =>
            {
                if (!int.TryParse(form.Get("port"), out var port) || port is <= 0 or > 65535) return "Enter a valid port.";
                if (!int.TryParse(form.Get("retry"), out var retry) || retry < 0) return "Enter a valid retry interval.";
                var settings = new RadiusSettings(form.Get("server"), port, form.GetRaw("secret"), retry);
                return await Changed(_vm.SaveRadiusAsync(settings)) ? null : _vm.Status;
            });
    });

    private void ShowSecureNat() => Launch(async () =>
    {
        var status = await _vm.LoadSecureNatStatusAsync();
        if (status is null)
        {
            Dialogs.Confirm(this, "SecureNAT is off", "Turn on SecureNAT for this hub? It gives connected clients NAT and DHCP.", "Turn on",
                () => Launch(() => Changed(_vm.SetSecureNatAsync(true))));
            return;
        }

        var text = new StringBuilder()
            .AppendLine($"Mode: {(status.KernelMode ? "kernel" : status.RawIpMode ? "raw IP" : "user")}")
            .AppendLine($"TCP sessions: {status.TcpSessions}")
            .AppendLine($"UDP sessions: {status.UdpSessions}")
            .AppendLine($"ICMP sessions: {status.IcmpSessions}")
            .AppendLine($"DNS sessions: {status.DnsSessions}")
            .Append($"DHCP clients: {status.DhcpClients}")
            .ToString();
        Dialogs.Confirm(this, "SecureNAT is on", text, "Turn off",
            () => Launch(() => Changed(_vm.SetSecureNatAsync(false))));
    });
}
