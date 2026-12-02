using Android.App;
using Android.Content.PM;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;

namespace SoftEther.Droid.Screens;

[Activity(Label = "TCP connections",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class ConnectionsActivity : ListScreenActivity
{
    private ConnectionsViewModel _vm = null!;

    protected override ScreenViewModel CreateViewModel() => _vm = new ConnectionsViewModel(Profile);

    protected override void OnBuilt() => SetTitleText("TCP connections");

    protected override void Render()
    {
        var list = PrepareList(_vm.Items.Count == 0, "No open connections");
        foreach (var item in _vm.Items)
        {
            var row = item;
            var view = UiKit.AddRow(list, row.Title, null,
                () => Dialogs.Confirm(this, "Disconnect?",
                    row.IsThisDevice
                        ? "This looks like your own connection to the server. Disconnecting it just makes the app reconnect."
                        : $"Close the connection from {row.Title}?",
                    "Disconnect", () => Launch(() => Changed(_vm.DisconnectAsync(row.Name)))));
            UiKit.AddChips(view, (row.Address, true), (row.ConnectedText, false));
            if (row.IsThisDevice) UiKit.TrailingText(view, "This device", good: true);
        }
    }
}
