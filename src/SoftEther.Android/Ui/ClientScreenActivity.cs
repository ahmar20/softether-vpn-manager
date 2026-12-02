using System.ComponentModel;
using Android.App;
using Android.Content;
using Android.Views;
using SoftEther.App.Core.Storage;
using SoftEther.App.Core.ViewModels;

namespace SoftEther.Droid.Ui;

// Same shape as ScreenActivity, for a screen bound to one ClientScreenViewModel (one saved VPN Client)
// instead of a server. Kept as a separate small class rather than a generic base, since the two profile
// types (ServerProfile/ClientProfile) are unrelated and a shared generic base would need two type
// parameters for no real benefit at this size.
public abstract class ClientScreenActivity : BaseActivity
{
    public const string ExtraProfileId = ScreenActivity.ExtraProfileId;

    private bool _loadedOnce;
    private bool _reloadOnResume;
    private bool _renderQueued;
    private bool _revealed;

    protected ClientProfile Profile { get; private set; } = null!;
    protected ClientScreenViewModel Vm { get; private set; } = null!;

    protected override bool PullToRefresh => true;
    protected override int MenuLayout => Resource.Menu.menu_screen;

    protected abstract ClientScreenViewModel CreateViewModel();
    protected abstract void Render();
    protected virtual void OnBuilt() { }

    protected override void OnReady(Android.OS.Bundle? savedInstanceState)
    {
        var id = Intent?.GetStringExtra(ExtraProfileId);
        var profile = ClientProfileStore.LoadAll().FirstOrDefault(p => p.Id.ToString() == id);
        if (profile is null)
        {
            Finish();
            return;
        }

        Profile = profile;
        Vm = CreateViewModel();
        Vm.PropertyChanged += OnVmChanged;

        Swipe.Refresh += (_, _) => Launch(async () =>
        {
            try { await Vm.RefreshAsync(); }
            finally { Swipe.Refreshing = false; }
        });

        OnBuilt();
        ShowSkeleton();
    }

    protected override void OnToolbarMenu(int id)
    {
        if (id == Resource.Id.menu_refresh) Launch(Vm.RefreshAsync);
    }

    protected override void OnResume()
    {
        base.OnResume();
        if (Vm is null) return;

        if (!_loadedOnce || _reloadOnResume)
        {
            _loadedOnce = true;
            _reloadOnResume = false;
            Launch(Vm.RefreshAsync);
        }
    }

    protected override void OnChildChanged()
    {
        _reloadOnResume = true;
        SetResult(Result.Ok);
    }

    protected override void OnDestroy()
    {
        Vm?.PropertyChanged -= OnVmChanged;
        base.OnDestroy();
    }

    protected async Task<bool> Changed(Task<bool> write)
    {
        var ok = await write;
        if (ok) SetResult(Result.Ok);
        return ok;
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e) => RunOnUiThread(() =>
    {
        switch (e.PropertyName)
        {
            case nameof(ClientScreenViewModel.IsBusy):
                Progress.Visibility = Vm.IsBusy && !Swipe.Refreshing ? ViewStates.Visible : ViewStates.Invisible;
                break;
            case nameof(ClientScreenViewModel.IsInitialLoading):
                if (Vm.IsInitialLoading) ShowSkeleton(); else QueueRender();
                break;
            case nameof(ClientScreenViewModel.Status):
            case nameof(ClientScreenViewModel.HasStatus):
                ShowBanner(Vm.Status);
                break;
            default:
                QueueRender();
                break;
        }
    });

    private void QueueRender()
    {
        if (_renderQueued) return;
        _renderQueued = true;
        Body.Post(() =>
        {
            _renderQueued = false;
            if (Vm.IsInitialLoading || !Vm.HasLoadedOnce) return;
            Redraw();
        });
    }

    protected void Redraw()
    {
        HideSkeleton();
        Render();

        if (!_revealed)
        {
            _revealed = true;
            UiKit.Reveal(Body);
        }
    }
}
