using Android.App;
using Android.Content.PM;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;

namespace SoftEther.Droid.Screens;

[Activity(Label = "Trusted CAs",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class CaListActivity : ListScreenActivity
{
    private CaListViewModel _vm = null!;

    protected override ScreenViewModel CreateViewModel() => _vm = new CaListViewModel(Profile, HubName);

    protected override void OnBuilt()
    {
        SetTitleText("Trusted CAs");
        Toolbar.Subtitle = HubName;
        SetFab(() => PickFile(bytes => Launch(() => Changed(_vm.AddAsync(bytes)))), "Add certificate authority");
    }

    protected override void Render()
    {
        var list = PrepareList(_vm.Items.Count == 0, "No trusted CAs", "Tap + and choose a certificate file (.cer, .crt or .pem).");
        foreach (var item in _vm.Items)
        {
            var ca = item;
            UiKit.AddRow(list, ca.Subject, ca.Subtitle,
                () => Dialogs.Confirm(this, "Remove CA?", ca.Subject, "Remove",
                    () => Launch(() => Changed(_vm.DeleteAsync(ca.Key)))));
        }
    }
}
