using Android.App;
using Android.Content.PM;
using Android.Widget;
using Google.Android.Material.Button;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;

namespace SoftEther.Droid.Screens;

[Activity(Label = "MAC / IP tables",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class MacIpTablesActivity : ListScreenActivity
{
    private MacIpTablesViewModel _vm = null!;

    protected override int ContentLayout => Resource.Layout.content_mac_ip;

    protected override ScreenViewModel CreateViewModel() => _vm = new MacIpTablesViewModel(Profile, HubName);

    protected override void OnBuilt()
    {
        SetTitleText("MAC / IP tables");
        Toolbar.Subtitle = HubName;
        Find<Button>(Resource.Id.tab_mac).Click += (_, _) => Launch(() => _vm.SelectTableAsync(HubTable.Mac));
        Find<Button>(Resource.Id.tab_ip).Click += (_, _) => Launch(() => _vm.SelectTableAsync(HubTable.Ip));
    }

    protected override void Render()
    {
        Find<MaterialButtonToggleGroup>(Resource.Id.table_toggle)
            .Check(_vm.SelectedTable == HubTable.Mac ? Resource.Id.tab_mac : Resource.Id.tab_ip);

        var list = PrepareList(_vm.Rows.Count == 0, "Nothing seen yet", "Entries appear while devices are connected.");
        foreach (var row in _vm.Rows)
            UiKit.AddRow(list, row.Primary, string.IsNullOrEmpty(row.Secondary) ? null : row.Secondary, monoTitle: true);
    }
}
