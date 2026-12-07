using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Views;
using Google.Android.Material.Dialog;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;
using SoftEther.Rpc.ClientProtocol;
using System.Linq;

namespace SoftEther.Droid.Screens;

[Activity(Label = "VPN Client", WindowSoftInputMode = Android.Views.SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class ClientAccountsActivity : ClientScreenActivity
{
    private static readonly string[] ProxyTypeLabels = ["Direct (no proxy)", "HTTP proxy", "SOCKS proxy"];
    private static readonly string[] ReconnectModeLabels = ["Never", "A limited number of times", "Always (infinite)"];

    private ClientAccountsViewModel _vm = null!;

    protected override int ContentLayout => Resource.Layout.content_client_accounts;
    protected override int MenuLayout => Resource.Menu.menu_client_accounts;

    protected override ClientScreenViewModel CreateViewModel() => _vm = new ClientAccountsViewModel(Profile);

    protected override void OnBuilt()
    {
        SetTitleText(Profile.Name);
        Toolbar.Subtitle = $"{Profile.Host}:{Profile.Port}";
        SetFab(() => ShowForm(null), "Add connection");
    }

    protected override void OnToolbarMenu(int id)
    {
        if (id == Resource.Id.menu_browse_vpngate) OpenVpnGateBrowser();
        else if (id == Resource.Id.menu_vlans)
        {
            var intent = new Intent(this, typeof(ClientVLansActivity));
            intent.PutExtra(ExtraProfileId, Profile.Id.ToString());
            StartActivity(intent);
        }
        else if (id == Resource.Id.menu_client_settings)
        {
            var intent = new Intent(this, typeof(ClientSettingsActivity));
            intent.PutExtra(ExtraProfileId, Profile.Id.ToString());
            StartActivity(intent);
        }
        else if (id == Resource.Id.menu_forget_client)
            Dialogs.Confirm(this, "Forget this VPN Client?",
                $"\"{Profile.Name}\" and its saved password will be removed from this phone.", "Forget", () =>
                {
                    _vm.ForgetClient();
                    SetResult(Result.Ok);
                    Finish();
                });
        else base.OnToolbarMenu(id);
    }

    protected override void Render()
    {
        UiKit.SetStats(Find<View>(Resource.Id.stat_strip),
            ("Connected", $"{_vm.Accounts.Count(a => a.Connected)}/{_vm.Accounts.Count}"),
            ("Adapters", _vm.AdapterCount.ToString()));

        var card = Find<View>(Resource.Id.accounts_card);
        UiKit.ShowEmpty(card, Find<View>(Resource.Id.accounts_empty), _vm.Accounts.Count == 0,
            "No connections yet", "Tap + to add one.");

        var list = UiKit.ResetCard(card);
        foreach (var item in _vm.Accounts)
        {
            var a = item;
            // Tap opens the connection's live status (server, cipher, traffic); connecting/disconnecting
            // is its own switch so it never happens by accident on a tap meant to look at the connection.
            // LiveStatusText carries "Connecting…"/"Negotiating…"/"Authenticating…"/"Retrying…" while a
            // just-started connect is in flight (see ClientAccountsViewModel's background status poll) -
            // null the rest of the time, same as the row showing no subtitle today.
            var row = UiKit.AddRow(list, a.AccountName, a.LiveStatusText,
                onClick: () => ShowStatus(a.AccountName),
                onLongClick: () => ShowActions(a), online: a.Connected, pending: a.LiveStatusText is not null);
            UiKit.AddChips(row,
                ($"{a.UserName}@{a.ServerName}", true),
                ($"hub \"{a.HubName}\"", false),
                (a.DeviceName, false),
                (a.StartupAccount ? "Auto-connects" : "", false));
            UiKit.TrailingSwitch(row, a.Connected, isOn => Launch(async () =>
            {
                if (isOn == a.Connected) return;
                if (!await Changed(isOn ? _vm.ConnectAsync(a.AccountName) : _vm.DisconnectAsync(a.AccountName))) Redraw();
            }));
        }
    }

    private void ShowActions(ClientAccountRowVm a) => Dialogs.Choose(this, a.AccountName,
        ["Edit", "Delete"], which =>
        {
            switch (which)
            {
                case 0: ShowForm(a); break;
                case 1:
                    Dialogs.Confirm(this, "Delete connection?", $"Delete \"{a.AccountName}\"? This can't be undone.", "Delete",
                        () => Launch(() => Changed(_vm.DeleteAsync(a.AccountName))));
                    break;
            }
        });

    private void ShowStatus(string accountName) => Launch(async () =>
    {
        var status = await _vm.LoadStatusAsync(accountName);
        if (status is null) return;

        var text =
            $"Server: {status.ServerName}:{status.ServerPort}\n" +
            $"Product: {status.ServerProductName}\n" +
            $"Status: {status.SessionStatus}\n" +
            $"Connected: {(status.Connected ? "yes" : "no")}\n" +
            (status.Connected
                ? $"Cipher: {status.CipherName}\nTCP connections: {status.NumTcpConnections}\n" +
                  $"Sent: {FormatBytes(status.TotalSendBytes)}  Received: {FormatBytes(status.TotalRecvBytes)}"
                : "");

        new MaterialAlertDialogBuilder(this)!
            .SetTitle(accountName)!
            .SetMessage(text)!
            .SetPositiveButton("OK", (_, _) => { })!
            .Show();
    });

    private static string FormatBytes(ulong bytes)
    {
        double b = bytes;
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var i = 0;
        while (b >= 1024 && i < units.Length - 1) { b /= 1024; i++; }
        return $"{b:0.#} {units[i]}";
    }

    // Fetches the adapter list (always) and the account's full stored detail (when editing) before
    // showing the dialog, so the "Virtual adapter" picker and every other field can be pre-filled exactly
    // like the official client manager's own "Edit" dialog does.
    private void ShowForm(ClientAccountRowVm? existing) => Launch(async () =>
    {
        var adapters = await _vm.ListAdaptersAsync();
        var detail = existing is null ? null : await _vm.GetDetailAsync(existing.AccountName);
        ShowFormDialog(existing, adapters, detail);
    });

    private void ShowFormDialog(ClientAccountRowVm? existing, IReadOnlyList<ClientVLanRow> adapters, ClientAccountDetail? detail)
    {
        var adapterNames = new List<string> { "(Let the VPN Client choose)" };
        adapterNames.AddRange(adapters.Select(a => a.DeviceName));
        var adapterSelected = detail is { DeviceName.Length: > 0 }
            ? Math.Max(0, adapterNames.IndexOf(detail.DeviceName)) : 0;

        var authSelected = detail?.AuthType == ClientAuthType.PlainPassword ? 1 : 0;
        var proxySelected = (int)(detail?.ProxyType ?? ClientProxyType.Direct);
        var reconnectSelected = detail switch { null => 0, { NumRetry: 0 } => 0, { NumRetry: -1 } => 2, _ => 1 };

        Dialogs.Form(this, existing is null ? "Add connection" : "Edit connection",
            form =>
            {
                form.Text("name", "Connection name", existing?.AccountName ?? "", enabled: existing is null);
                if (existing is null) form.Button("Browse the VPN Gate list", () =>
                {
                    // The VPN Gate browser imports a chosen server automatically (see
                    // VpnGateBrowserViewModel.ImportAsync) - there is nothing left for this "Add
                    // connection" form to do afterward, so close it rather than leave it sitting
                    // behind the browser with stale, unused fields.
                    form.RequestClose();
                    OpenVpnGateBrowser();
                });
                form
                .Text("host", "VPN Server host", detail?.Hostname ?? existing?.ServerName ?? "", FieldKind.Uri)
                .Text("port", "VPN Server port", (detail?.Port ?? existing?.Port ?? 443).ToString(), FieldKind.Number)
                .Text("hub", "Virtual hub name", detail?.HubName ?? existing?.HubName ?? "")
                .Choice("adapter", "Virtual adapter", [.. adapterNames], adapterSelected)
                .Heading("User authentication")
                .Choice("authType", "Auth type", ["Standard password", "Plain-text password"], authSelected)
                .Text("user", "User name", detail?.Username ?? existing?.UserName ?? "")
                .Text("password", "Password",
                    detail?.AuthType == ClientAuthType.PlainPassword ? detail.PlainPassword ?? "" : "",
                    FieldKind.Password,
                    helper: existing is null ? null : "Leave blank to keep the current password.")
                .Switch("verifyCert", "Verify the server's certificate", detail?.CheckServerCert ?? false)
                .Switch("startup", "Connect automatically when the VPN Client starts", detail?.StartupAccount ?? existing?.StartupAccount ?? false)
                .Heading("Reconnection")
                .Choice("reconnectMode", "Auto-reconnect", ReconnectModeLabels, reconnectSelected)
                .Text("retryCount", "Retry count (if limited)", (detail?.NumRetry is > 0 ? detail.NumRetry : 3).ToString(), FieldKind.Number)
                .Text("retryInterval", "Retry interval (seconds)", (detail?.RetryInterval ?? 15).ToString(), FieldKind.Number)
                .Heading("Proxy")
                .Choice("proxyType", "Connect via", ProxyTypeLabels, proxySelected)
                .Text("proxyHost", "Proxy host", detail?.ProxyHost ?? "")
                .Text("proxyPort", "Proxy port", (detail?.ProxyPort ?? 0).ToString(), FieldKind.Number)
                .Text("proxyUser", "Proxy username", detail?.ProxyUsername ?? "")
                .Text("proxyPass", "Proxy password", detail?.ProxyPassword ?? "", FieldKind.Password);
            },
            "Save",
            async form =>
            {
                var name = existing?.AccountName ?? form.Get("name");
                if (name.Length == 0) return "Enter a connection name.";
                if (form.Get("host").Length == 0 || form.Get("hub").Length == 0 || form.Get("user").Length == 0)
                    return "Server host, hub name and user name are all required.";
                if (!int.TryParse(form.Get("port"), out var port) || port is <= 0 or > 65535) return "Enter a valid port.";

                var authType = form.Get("authType") == "1" ? ClientAuthType.PlainPassword : ClientAuthType.Password;
                var password = form.GetRaw("password");
                if (authType == ClientAuthType.Password && password.Length == 0 && detail?.HashedPassword is null)
                    return "Enter the user's password.";

                var adapterIndex = int.Parse(form.Get("adapter"));
                var deviceName = adapterIndex == 0 ? null : adapterNames[adapterIndex];

                var proxyType = (ClientProxyType)int.Parse(form.Get("proxyType"));
                if (!int.TryParse(form.Get("proxyPort"), out var proxyPort)) proxyPort = 0;

                var reconnectMode = int.Parse(form.Get("reconnectMode"));
                if (!int.TryParse(form.Get("retryCount"), out var retryCount) || retryCount < 1) retryCount = 3;
                var numRetry = reconnectMode switch { 0 => 0, 2 => -1, _ => retryCount };
                if (!int.TryParse(form.Get("retryInterval"), out var retryInterval) || retryInterval < 1) retryInterval = 15;

                var account = new ClientAccountInput(
                    name, form.Get("host"), port, form.Get("hub"),
                    authType, form.Get("user"), password.Length > 0 ? password : null,
                    UseEncrypt: detail?.UseEncrypt ?? true, UseCompress: detail?.UseCompress ?? true,
                    StartupAccount: form.GetBool("startup"),
                    CheckServerCert: form.GetBool("verifyCert"),
                    DeviceName: deviceName,
                    ProxyType: proxyType, ProxyHost: form.Get("proxyHost"), ProxyPort: proxyPort,
                    ProxyUsername: form.Get("proxyUser"), ProxyPassword: form.GetRaw("proxyPass"),
                    NumRetry: numRetry, RetryInterval: retryInterval,
                    ExistingHashedPassword: authType == ClientAuthType.Password ? detail?.HashedPassword : null);

                var ok = existing is null ? await Changed(_vm.CreateAsync(account)) : await Changed(_vm.UpdateAsync(account));
                return ok ? null : _vm.Status;
            });
    }

    // Opens the VPN Gate public-server browser for this VPN Client. Shared by the toolbar menu entry
    // and the "Add connection" form's neutral button, so browsing the list is reachable from wherever
    // the user happens to be adding a connection from.
    private void OpenVpnGateBrowser()
    {
        var intent = new Intent(this, typeof(VpnGateBrowserActivity));
        intent.PutExtra(ExtraProfileId, Profile.Id.ToString());
        StartChild(intent);
    }
}
