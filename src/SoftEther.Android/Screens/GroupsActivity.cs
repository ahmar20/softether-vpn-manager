using Android.App;
using Android.Content;
using Android.Content.PM;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;

namespace SoftEther.Droid.Screens;

[Activity(Label = "Groups", WindowSoftInputMode = Android.Views.SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class GroupsActivity : ListScreenActivity
{
    // Set by UserEditActivity's group picker ("+ New group"): opens straight into the add-group form, and
    // a successful create hands the new name straight back instead of leaving the admin on the group list.
    public const string ExtraAutoAdd = "auto_add";
    public const string ExtraCreatedName = "created_name";

    private GroupsViewModel _vm = null!;
    private bool _autoAdd;

    protected override ScreenViewModel CreateViewModel() => _vm = new GroupsViewModel(Profile, HubName);

    protected override void OnBuilt()
    {
        SetTitleText("Groups");
        Toolbar.Subtitle = HubName;
        SetFab(() => ShowForm(null), "Add group");

        _autoAdd = Intent?.GetBooleanExtra(ExtraAutoAdd, false) ?? false;
        if (_autoAdd) ShowForm(null);
    }

    protected override void Render()
    {
        var list = PrepareList(_vm.Items.Count == 0, "No groups", "Tap + to add one.");
        foreach (var item in _vm.Items)
        {
            var g = item;
            var row = UiKit.AddRow(list, g.Name, g.Subtitle,
                onClick: () => ShowForm(g),
                onLongClick: () => Dialogs.Choose(this, g.Name, ["Edit", "Delete"], which =>
                {
                    if (which == 0) ShowForm(g);
                    else Dialogs.Confirm(this, "Delete group?", $"Delete {g.Name}? Its users stay, but leave the group.", "Delete",
                        () => Launch(() => Changed(_vm.DeleteAsync(g.Name))));
                }));
            UiKit.TrailingText(row, g.UsersText);
        }
    }

    private void ShowForm(GroupRow? existing) => Dialogs.Form(this, existing is null ? "Add group" : "Edit group",
        form => form
            .Text("name", "Group name", existing?.Name ?? "", enabled: existing is null)
            .Text("real", "Full name", existing?.RealName ?? "")
            .Text("note", "Note", existing?.Note ?? "", FieldKind.Multiline),
        "Save",
        async form =>
        {
            var name = form.Get("name");
            if (name.Length == 0) return "Enter a group name.";
            var ok = existing is null
                ? await Changed(_vm.CreateAsync(name, form.Get("real"), form.Get("note")))
                : await Changed(_vm.UpdateAsync(name, form.Get("real"), form.Get("note")));
            if (ok && existing is null && _autoAdd)
            {
                var result = new Intent();
                result.PutExtra(ExtraCreatedName, name);
                SetResult(Result.Ok, result);
                Finish();
                return null;
            }
            return ok ? null : _vm.Status;
        });
}
