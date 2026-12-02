using Android.App;
using Android.Content.PM;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;

namespace SoftEther.Droid.Screens;

[Activity(Label = "Cascade links", WindowSoftInputMode = Android.Views.SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class CascadeLinksActivity : ListScreenActivity
{
    private CascadeLinksViewModel _vm = null!;

    protected override ScreenViewModel CreateViewModel() => _vm = new CascadeLinksViewModel(Profile, HubName);

    protected override void OnBuilt()
    {
        SetTitleText("Cascade links");
        Toolbar.Subtitle = HubName;
        SetFab(ShowAdd, "Add cascade link");
    }

    protected override void Render()
    {
        var list = PrepareList(_vm.Items.Count == 0, "No cascade links", "Tap + to link this hub to a hub on another server.");
        foreach (var item in _vm.Items)
        {
            var link = item;
            var row = UiKit.AddRow(list, link.AccountName, link.Subtitle,
                onClick: () => Launch(() => Changed(_vm.SetOnlineAsync(link.AccountName, !link.Online))),
                onLongClick: () => Dialogs.Choose(this, link.AccountName, [link.ToggleText, "Delete"], which =>
                {
                    if (which == 0) Launch(() => Changed(_vm.SetOnlineAsync(link.AccountName, !link.Online)));
                    else Dialogs.Confirm(this, "Delete link?", link.AccountName, "Delete",
                        () => Launch(() => Changed(_vm.DeleteAsync(link.AccountName))));
                }), online: link.Online);
            UiKit.TrailingText(row, link.Online ? "Online" : "Offline", good: link.Online);
        }
    }

    private void ShowAdd() => Dialogs.Form(this, "Add cascade link",
        form => form
            .Text("account", "Link name")
            .Text("host", "Remote server host", kind: FieldKind.Uri)
            .Text("port", "Remote server port", "443", FieldKind.Number)
            .Text("hub", "Remote hub name")
            .Text("user", "User name on the remote hub")
            .Text("password", "Password", kind: FieldKind.Password),
        "Create",
        async form =>
        {
            if (form.Get("account").Length == 0 || form.Get("host").Length == 0 || form.Get("hub").Length == 0 || form.Get("user").Length == 0)
                return "Link name, host, remote hub and user name are all required.";
            if (!int.TryParse(form.Get("port"), out var port) || port is <= 0 or > 65535) return "Enter a valid port.";

            var link = new CascadeLinkInput(form.Get("account"), form.Get("host"), port, form.Get("hub"), form.Get("user"), form.GetRaw("password"));
            return await Changed(_vm.CreateAsync(link)) ? null : _vm.Status;
        });
}
