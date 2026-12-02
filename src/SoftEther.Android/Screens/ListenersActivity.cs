using Android.App;
using Android.Content.PM;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;

namespace SoftEther.Droid.Screens;

[Activity(Label = "Listeners", WindowSoftInputMode = Android.Views.SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class ListenersActivity : ListScreenActivity
{
    private ListenersViewModel _vm = null!;

    protected override ScreenViewModel CreateViewModel() => _vm = new ListenersViewModel(Profile);

    protected override void OnBuilt()
    {
        SetTitleText("Listeners");
        SetFab(ShowAdd, "Add listener");
    }

    protected override void Render()
    {
        var list = PrepareList(_vm.Items.Count == 0, "No listeners", "Tap + to add a TCP port.");
        foreach (var item in _vm.Items)
        {
            var row = item;
            var view = UiKit.AddRow(list, row.Title, row.IsAdminPort ? "Used by this app to manage the server" : null,
                onClick: () => Confirmed(row, row.Enabled ? "disable" : "enable", () => Changed(_vm.SetEnabledAsync(row.Port, !row.Enabled))),
                onLongClick: () => Dialogs.Choose(this, row.Title, [row.Enabled ? "Disable" : "Enable", "Delete"], which =>
                {
                    if (which == 0) Confirmed(row, row.Enabled ? "disable" : "enable", () => Changed(_vm.SetEnabledAsync(row.Port, !row.Enabled)));
                    else Confirmed(row, "delete", () => Changed(_vm.DeleteAsync(row.Port)));
                }), online: row.Enabled && !row.HasError);
            UiKit.TrailingText(view, row.StatusText, good: row.Enabled && !row.HasError);
        }
    }

    // Disabling or deleting the port this app connects through would lock it out, so that asks first.
    private void Confirmed(ListenerRow row, string verb, Func<Task> action)
    {
        if (!row.IsAdminPort)
        {
            Launch(action);
            return;
        }
        Dialogs.Confirm(this, $"Port {row.Port}",
            $"This is the port the app uses to manage the server. If you {verb} it you may not be able to reconnect. Continue?",
            char.ToUpper(verb[0]) + verb[1..], () => Launch(action));
    }

    private void ShowAdd() => Dialogs.Form(this, "Add listener",
        form => form.Text("port", "TCP port", kind: FieldKind.Number),
        "Add",
        async form => await Changed(_vm.AddAsync(form.Get("port"))) ? null : _vm.Status);
}
