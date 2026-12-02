using System.ComponentModel;
using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Widget;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;

namespace SoftEther.Droid.Screens;

// Add a server: check its certificate first (no password is sent), show the fingerprint, and only after
// the user trusts it save the profile with that fingerprint pinned.
[Activity(Label = "Add server", WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class AddServerActivity : BaseActivity
{
    private readonly AddServerViewModel _vm = new();

    protected override int ContentLayout => Resource.Layout.content_add_server;

    private string Text(int id) => Find<EditText>(id).Text?.Trim() ?? "";

    protected override void OnReady(Bundle? savedInstanceState)
    {
        SetTitleText("Add server");

        Find<Button>(Resource.Id.check_button).Click += (_, _) =>
            Launch(() => _vm.CheckCertificateAsync(Text(Resource.Id.host_edit), Text(Resource.Id.port_edit)));
        Find<Button>(Resource.Id.trust_button).Click += (_, _) => Launch(SaveAsync);

        _vm.PropertyChanged += OnVmChanged;
    }

    protected override void OnDestroy()
    {
        _vm.PropertyChanged -= OnVmChanged;
        base.OnDestroy();
    }

    private async Task SaveAsync()
    {
        var saved = await _vm.TrustAndSaveAsync(Text(Resource.Id.name_edit), Text(Resource.Id.host_edit),
            Text(Resource.Id.port_edit), Find<EditText>(Resource.Id.password_edit).Text);
        if (!saved) return;
        SetResult(Result.Ok);
        Finish();
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e) => RunOnUiThread(() =>
    {
        switch (e.PropertyName)
        {
            case nameof(AddServerViewModel.IsBusy):
                Progress.Visibility = _vm.IsBusy ? ViewStates.Visible : ViewStates.Invisible;
                Find<Button>(Resource.Id.trust_button).Enabled = _vm.CanTrustAndSave;
                break;
            case nameof(AddServerViewModel.Status):
                ShowBanner(_vm.Status);
                break;
            case nameof(AddServerViewModel.ProbedCert):
                ShowCertificate();
                Find<Button>(Resource.Id.trust_button).Enabled = _vm.CanTrustAndSave;
                break;
        }
    });

    private void ShowCertificate()
    {
        var container = Find<View>(Resource.Id.cert_container);
        if (_vm.ProbedCert is not { } cert)
        {
            container.Visibility = ViewStates.Gone;
            return;
        }

        var list = UiKit.ResetCard(Find<View>(Resource.Id.cert_card));
        UiKit.AddRow(list, cert.Subject, "Subject");
        UiKit.AddRow(list, cert.Sha256, "SHA-256 fingerprint (this is what gets pinned)");
        UiKit.AddRow(list, cert.NotAfterUtc.ToLocalTime().ToString("yyyy-MM-dd"), "Valid until");

        container.Visibility = ViewStates.Visible;
        container.Alpha = 0f;
        container.Animate()!.Alpha(1f).SetDuration(250).Start();
    }
}
