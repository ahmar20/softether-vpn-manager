using System.Net;
using Android.App;
using Android.Content.PM;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;

namespace SoftEther.Droid.Screens;

[Activity(Label = "Access list", WindowSoftInputMode = Android.Views.SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class AccessListActivity : ListScreenActivity
{
    private AccessListViewModel _vm = null!;

    protected override ScreenViewModel CreateViewModel() => _vm = new AccessListViewModel(Profile, HubName);

    protected override void OnBuilt()
    {
        SetTitleText("Access list");
        Toolbar.Subtitle = HubName;
        SetFab(ShowAdd, "Add rule");
    }

    protected override void Render()
    {
        var list = PrepareList(_vm.Items.Count == 0, "No access rules", "Without rules every packet is allowed. Tap + to add one.");
        foreach (var item in _vm.Items)
        {
            var rule = item;
            UiKit.AddRow(list, rule.Title, rule.Subtitle,
                () => Dialogs.Confirm(this, "Delete rule?", rule.Title, "Delete",
                    () => Launch(() => Changed(_vm.DeleteRuleAsync(rule.Id)))));
        }
    }

    private void ShowAdd() => Dialogs.Form(this, "Add access rule",
        form => form
            .Note("A rule can be added or deleted but not edited; delete and re-add to change it. 0.0.0.0 with mask 0.0.0.0 means any address.")
            .Text("priority", "Priority (lower runs first)", (_vm.Items.Count + 1).ToString(), FieldKind.Number)
            .Choice("action", "Action", ["Pass", "Discard"])
            .Text("srcIp", "Source IP", "0.0.0.0", FieldKind.Uri)
            .Text("srcMask", "Source mask", "0.0.0.0", FieldKind.Uri)
            .Text("dstIp", "Destination IP", "0.0.0.0", FieldKind.Uri)
            .Text("dstMask", "Destination mask", "0.0.0.0", FieldKind.Uri),
        "Add",
        async form =>
        {
            if (!uint.TryParse(form.Get("priority"), out var priority)) return "Priority must be a whole number.";
            foreach (var (key, label) in new[] { ("srcIp", "Source IP"), ("srcMask", "Source mask"), ("dstIp", "Destination IP"), ("dstMask", "Destination mask") })
                if (!IPAddress.TryParse(form.Get(key), out _)) return $"{label} isn't a valid address.";

            var rule = new AccessRuleInput(form.Get("srcIp"), form.Get("srcMask"), form.Get("dstIp"), form.Get("dstMask"),
                priority, form.GetIndex("action") == 1);
            return await Changed(_vm.AddRuleAsync(rule)) ? null : _vm.Status;
        });
}
