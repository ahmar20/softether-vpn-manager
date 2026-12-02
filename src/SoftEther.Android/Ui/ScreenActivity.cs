using System.ComponentModel;
using Android.App;
using Android.Content;
using Android.Views;
using SoftEther.App.Core.Storage;
using SoftEther.App.Core.ViewModels;

namespace SoftEther.Droid.Ui;

// A screen bound to one ScreenViewModel for one saved server. This class owns everything the view models
// promise: skeleton placeholders on the first load, a progress bar for later refreshes, the inline error
// banner, and "only reload when something actually changed" (cancelling a dialog never reloads).
// The layout is inflated once; Render() only fills it with the current data.
public abstract class ScreenActivity : BaseActivity
{
    public const string ExtraProfileId = "profile_id";
    public const string ExtraHub = "hub";

    private bool _loadedOnce;
    private bool _reloadOnResume;
    private bool _renderQueued;
    private bool _revealed;

    protected ServerProfile Profile { get; private set; } = null!;
    protected ScreenViewModel Vm { get; private set; } = null!;
    protected string HubName => Intent?.GetStringExtra(ExtraHub) ?? "";

    protected override bool PullToRefresh => true;
    protected override int MenuLayout => Resource.Menu.menu_screen;

    protected abstract ScreenViewModel CreateViewModel();

    // Fills the screen's layout from the view model. Called whenever the view model's data changes.
    protected abstract void Render();

    // Optional hook to wire views, menus and the add button, after Profile and Vm exist.
    protected virtual void OnBuilt() { }

    protected override void OnReady(Android.OS.Bundle? savedInstanceState)
    {
        var id = Intent?.GetStringExtra(ExtraProfileId);
        var profile = ProfileStore.LoadAll().FirstOrDefault(p => p.Id.ToString() == id);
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
        SetResult(Result.Ok);   // bubbles up: the screen that opened this one reloads too
    }

    protected override void OnDestroy()
    {
        Vm?.PropertyChanged -= OnVmChanged;
        base.OnDestroy();
    }

    // Wraps a write: when it succeeded, the screen that opened this one is told to reload.
    protected async Task<bool> Changed(Task<bool> write)
    {
        var ok = await write;
        if (ok) SetResult(Result.Ok);
        return ok;
    }

    protected void OpenScreen<T>(string? hub = null, Action<Intent>? configure = null) where T : Activity
    {
        var intent = new Intent(this, typeof(T));
        intent.PutExtra(ExtraProfileId, Profile.Id.ToString());
        if (hub is not null) intent.PutExtra(ExtraHub, hub);
        configure?.Invoke(intent);
        StartChild(intent);
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e) => RunOnUiThread(() =>
    {
        switch (e.PropertyName)
        {
            case nameof(ScreenViewModel.IsBusy):
                Progress.Visibility = Vm.IsBusy && !Swipe.Refreshing ? ViewStates.Visible : ViewStates.Invisible;
                break;
            case nameof(ScreenViewModel.IsInitialLoading):
                if (Vm.IsInitialLoading) ShowSkeleton(); else QueueRender();
                break;
            case nameof(ScreenViewModel.Status):
            case nameof(ScreenViewModel.HasStatus):
                ShowBanner(Vm.Status);
                break;
            default:
                QueueRender();
                break;
        }
    });

    // Many properties change during one load; draw once after they have all settled.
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
