using Android.App;
using Android.Content.PM;
using Android.Views;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;
using SoftEther.Rpc.ClientProtocol;

namespace SoftEther.Droid.Screens;

// Virtual network adapters ("Virtual LAN cards") the VPN Client has created - a device-wide resource
// shared by every saved connection on this VPN Client, same as the official client manager's own
// "Virtual Network Adapter" list, not something owned by one account.
[Activity(Label = "Network adapters", ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class ClientVLansActivity : ClientScreenActivity
{
    private ClientVLansViewModel _vm = null!;

    protected override int ContentLayout => Resource.Layout.content_client_vlans;

    protected override ClientScreenViewModel CreateViewModel() => _vm = new ClientVLansViewModel(Profile);

    protected override void OnBuilt()
    {
        SetTitleText("Network adapters");
        Toolbar.Subtitle = Profile.Name;
        SetFab(() => ShowCreateForm(), "Add adapter");
    }

    protected override void Render()
    {
        var card = Find<View>(Resource.Id.vlans_card);
        UiKit.ShowEmpty(card, Find<View>(Resource.Id.vlans_empty), _vm.Adapters.Count == 0,
            "No virtual adapters yet", "Tap + to create one.");

        var list = UiKit.ResetCard(card);
        foreach (var item in _vm.Adapters)
        {
            var a = item;
            var row = UiKit.AddRow(list, a.DeviceName, null,
                onClick: () => Launch(() => Changed(a.Enabled ? _vm.DisableAsync(a.DeviceName) : _vm.EnableAsync(a.DeviceName))),
                onLongClick: () => ShowActions(a), online: a.Enabled);
            UiKit.AddChips(row,
                (a.MacAddress.Length > 0 ? $"MAC {a.MacAddress}" : "", true),
                (a.Version, false));
            UiKit.TrailingText(row, a.Enabled ? "Enabled" : "Disabled", good: a.Enabled);
        }
    }

    private void ShowActions(ClientVLanRow a) => Dialogs.Choose(this, a.DeviceName,
        [a.Enabled ? "Disable" : "Enable", "Delete"], which =>
        {
            switch (which)
            {
                case 0:
                    Launch(() => Changed(a.Enabled ? _vm.DisableAsync(a.DeviceName) : _vm.EnableAsync(a.DeviceName)));
                    break;
                case 1:
                    Dialogs.Confirm(this, "Delete adapter?",
                        $"Delete the virtual adapter \"{a.DeviceName}\"? Any connection using it will stop working.",
                        "Delete", () => Launch(() => Changed(_vm.DeleteAsync(a.DeviceName))));
                    break;
            }
        });

    private void ShowCreateForm() => Dialogs.Form(this, "Add virtual adapter",
        form => form
            .Text("name", "Adapter name", "")
            .Note("Letters, numbers and underscores only, no spaces - this becomes the network adapter's device name."),
        "Create",
        async form =>
        {
            var name = form.Get("name");
            if (name.Length == 0) return "Enter a name for the adapter.";
            if (!name.All(c => char.IsLetterOrDigit(c) || c == '_')) return "Use only letters, numbers and underscores.";

            var ok = await Changed(_vm.CreateAsync(name));
            return ok ? null : _vm.Status;
        });
}
