using System.ComponentModel;
using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Widget;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;

namespace SoftEther.Droid.Screens;

[Activity(Label = "Add VPN Client", WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class AddClientActivity : BaseActivity
{
    private readonly AddClientViewModel _vm = new();

    protected override int ContentLayout => Resource.Layout.content_add_client;

    private string Text(int id) => Find<EditText>(id).Text?.Trim() ?? "";

    protected override void OnReady(Bundle? savedInstanceState)
    {
        SetTitleText("Add VPN Client");

        Find<Button>(Resource.Id.test_button).Click += (_, _) =>
            Launch(() => _vm.TestAsync(Text(Resource.Id.name_edit), Text(Resource.Id.host_edit),
                Text(Resource.Id.port_edit), Find<EditText>(Resource.Id.password_edit).Text));
        Find<Button>(Resource.Id.save_button).Click += (_, _) => Launch(SaveAsync);

        _vm.PropertyChanged += OnVmChanged;
    }

    protected override void OnDestroy()
    {
        _vm.PropertyChanged -= OnVmChanged;
        base.OnDestroy();
    }

    private async Task SaveAsync()
    {
        var saved = await _vm.SaveAsync(Text(Resource.Id.name_edit), Text(Resource.Id.host_edit),
            Text(Resource.Id.port_edit), Find<EditText>(Resource.Id.password_edit).Text);
        if (!saved) return;
        SetResult(Result.Ok);
        Finish();
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e) => RunOnUiThread(() =>
    {
        switch (e.PropertyName)
        {
            case nameof(AddClientViewModel.IsBusy):
                Progress.Visibility = _vm.IsBusy ? ViewStates.Visible : ViewStates.Invisible;
                Find<Button>(Resource.Id.save_button).Enabled = _vm.CanSave;
                break;
            case nameof(AddClientViewModel.Status):
                ShowBanner(_vm.Status);
                break;
            case nameof(AddClientViewModel.Tested):
                Find<Button>(Resource.Id.save_button).Enabled = _vm.CanSave;
                if (_vm.Tested) ShowMessage("Connected. You can save this VPN Client now.");
                break;
        }
    });
}
