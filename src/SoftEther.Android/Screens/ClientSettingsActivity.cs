using Android.App;
using Android.Content.PM;
using Android.Views;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;
using SoftEther.Rpc.ClientProtocol;

namespace SoftEther.Droid.Screens;

// VPN-Client-wide settings (SetClientConfig/GetClientConfig/SetPassword/GetPasswordSetting): remote
// management, the keep-alive pinger, and TunnelCrack protection - all apply to the whole VPN Client
// service, not to one saved connection, unlike everything on the connections/adapters screens.
[Activity(Label = "VPN Client settings", ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class ClientSettingsActivity : ClientScreenActivity
{
    private ClientSettingsViewModel _vm = null!;

    protected override int ContentLayout => Resource.Layout.content_client_settings;

    protected override ClientScreenViewModel CreateViewModel() => _vm = new ClientSettingsViewModel(Profile);

    protected override void OnBuilt()
    {
        SetTitleText("VPN Client settings");
        Toolbar.Subtitle = Profile.Name;
    }

    protected override void Render()
    {
        var config = _vm.Config;
        var pw = _vm.PasswordSetting;
        if (config is null) return;

        var list = UiKit.ResetCard(Find<View>(Resource.Id.settings_card));

        var remoteRow = UiKit.AddRow(list, "Remote management", "Lets apps like this one manage the VPN Client over the network.", ShowRemoteManagementDialog, chevron: true, online: config.AllowRemoteConfig);
        UiKit.TrailingText(remoteRow, config.AllowRemoteConfig ? "Allowed" : "Blocked", good: config.AllowRemoteConfig);

        var pwRow = UiKit.AddRow(list, "Remote management password", "Required to connect to this VPN Client's admin RPC.", ShowPasswordDialog, chevron: true, online: pw?.IsPasswordPresented == true);
        UiKit.TrailingText(pwRow, pw?.IsPasswordPresented == true ? "Set" : "Not set", good: pw?.IsPasswordPresented == true);

        var keepRow = UiKit.AddRow(list, "Keep connection alive",
            config.UseKeepConnect ? $"Pings {config.KeepConnectHost}:{config.KeepConnectPort} every {config.KeepConnectInterval}s" : "Off",
            ShowKeepAliveDialog, chevron: true, online: config.UseKeepConnect);
        UiKit.TrailingText(keepRow, config.UseKeepConnect ? "On" : "Off", good: config.UseKeepConnect);

        var crackRow = UiKit.AddRow(list, "TunnelCrack protection",
            "Blocks local network traffic from leaking outside the VPN while connected. Only supported on some VPN Client versions.",
            ShowTunnelCrackDialog, chevron: true, online: config.EnableTunnelCrackProtect);
        UiKit.TrailingText(crackRow, config.EnableTunnelCrackProtect ? "On" : "Off", good: config.EnableTunnelCrackProtect);
    }

    private void ShowRemoteManagementDialog()
    {
        var config = _vm.Config;
        if (config is null) return;

        if (config.AllowRemoteConfig)
        {
            Dialogs.Confirm(this, "Block remote management?",
                "This app, and any other remote VPN Client Manager, will no longer be able to manage this " +
                "VPN Client over the network - including this app's own connection to it right now. You would " +
                "need to re-enable it from the VPN Client's own computer. Continue?",
                "Block", () => Launch(() => Changed(_vm.SaveConfigAsync(config with { AllowRemoteConfig = false }))));
        }
        else
        {
            Launch(() => Changed(_vm.SaveConfigAsync(config with { AllowRemoteConfig = true })));
        }
    }

    private void ShowPasswordDialog()
    {
        var pw = _vm.PasswordSetting;
        Dialogs.Form(this, "Remote management password",
            form => form
                .Note("Setting a new password here replaces the one this app (and anything else) uses to connect.")
                .Text("password", "New password", kind: FieldKind.Password)
                .Switch("remoteOnly", "Only require it for connections from another machine", pw?.PasswordRemoteOnly ?? true),
            "Save",
            async form =>
            {
                var password = form.GetRaw("password");
                if (password.Length == 0) return "Enter a new password.";
                var ok = await Changed(_vm.SetPasswordAsync(password, form.GetBool("remoteOnly")));
                return ok ? null : _vm.Status;
            });
    }

    private void ShowKeepAliveDialog()
    {
        var config = _vm.Config;
        if (config is null) return;

        Dialogs.Form(this, "Keep connection alive",
            form => form
                .Note("Sends small packets to a host on the Internet so the connection isn't dropped for being idle. No personal information is sent.")
                .Switch("enabled", "Use this function", config.UseKeepConnect)
                .Text("host", "Host name", config.KeepConnectHost.Length > 0 ? config.KeepConnectHost : "keepalive.softether.org")
                .Text("port", "Port number", (config.KeepConnectPort > 0 ? config.KeepConnectPort : 80).ToString(), FieldKind.Number)
                .Text("interval", "Interval (seconds)", (config.KeepConnectInterval > 0 ? config.KeepConnectInterval : 50).ToString(), FieldKind.Number)
                .Choice("protocol", "Protocol", ["TCP/IP", "UDP/IP"], (int)config.KeepConnectProtocol),
            "Save",
            async form =>
            {
                if (!int.TryParse(form.Get("port"), out var port) || port is <= 0 or > 65535) return "Enter a valid port.";
                if (!int.TryParse(form.Get("interval"), out var interval) || interval < 1) return "Enter a valid interval.";

                var updated = config with
                {
                    UseKeepConnect = form.GetBool("enabled"),
                    KeepConnectHost = form.Get("host"),
                    KeepConnectPort = port,
                    KeepConnectInterval = interval,
                    KeepConnectProtocol = (ClientKeepConnectProtocol)int.Parse(form.Get("protocol")),
                };
                var ok = await Changed(_vm.SaveConfigAsync(updated));
                return ok ? null : _vm.Status;
            });
    }

    private void ShowTunnelCrackDialog()
    {
        var config = _vm.Config;
        if (config is null) return;

        Dialogs.Confirm(this, config.EnableTunnelCrackProtect ? "Turn off TunnelCrack protection?" : "Turn on TunnelCrack protection?",
            "Prohibits local physical network communication while a VPN connection is active. Recommended when using untrusted public Wi-Fi. Not all VPN Client versions support this setting.",
            config.EnableTunnelCrackProtect ? "Turn off" : "Turn on",
            () => Launch(() => Changed(_vm.SaveConfigAsync(config with { EnableTunnelCrackProtect = !config.EnableTunnelCrackProtect }))));
    }
}
