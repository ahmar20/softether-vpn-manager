using Android.Animation;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Views;
using Android.Widget;
using AndroidX.AppCompat.App;
using Toolbar = AndroidX.AppCompat.Widget.Toolbar;
using AndroidX.SwipeRefreshLayout.Widget;
using Google.Android.Material.Snackbar;

namespace SoftEther.Droid.Ui;

// Shared window chrome (Resources/layout/activity_base.xml): transparent-status-bar toolbar, a progress bar
// for background work, an inline error banner, a scrolling body that holds the screen's own layout, an
// optional add button, pull-to-refresh and a skeleton placeholder.
public abstract class BaseActivity : AppCompatActivity
{
    protected const int ReqChild = 1001;
    private const int ReqPick = 1002;
    private const int ReqSave = 1003;

    private Action<byte[]>? _onPicked;
    private byte[]? _pendingSave;
    private Animator? _pulse;
    private View _skeleton = null!;
    private View _fab = null!;
    private TextView _banner = null!;

    protected Toolbar Toolbar { get; private set; } = null!;
    protected View Progress { get; private set; } = null!;
    protected LinearLayout Body { get; private set; } = null!;
    protected SwipeRefreshLayout Swipe { get; private set; } = null!;
    protected FrameLayout ContentHost { get; private set; } = null!;

    // The screen's own layout (a <merge> file in Resources/layout), inflated into the body.
    protected abstract int ContentLayout { get; }
    protected virtual int MenuLayout => 0;
    protected virtual bool PullToRefresh => false;
    protected virtual bool ShowBackButton => true;

    // Called once the chrome and the screen's layout exist. Screens wire up their views here.
    protected abstract void OnReady(Bundle? savedInstanceState);

    // Called when a screen opened with StartChild finished having changed something.
    protected virtual void OnChildChanged() { }

    // Toolbar menu clicks; compare against Resource.Id.menu_*.
    protected virtual void OnToolbarMenu(int id) { }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        SetContentView(Resource.Layout.activity_base);

        Toolbar = FindViewById<Toolbar>(Resource.Id.toolbar)!;
        Progress = FindViewById<View>(Resource.Id.progress)!;
        _banner = FindViewById<TextView>(Resource.Id.banner)!;
        Body = FindViewById<LinearLayout>(Resource.Id.body)!;
        Swipe = FindViewById<SwipeRefreshLayout>(Resource.Id.swipe)!;
        ContentHost = FindViewById<FrameLayout>(Resource.Id.content_host)!;
        _skeleton = FindViewById<View>(Resource.Id.skeleton)!;
        _fab = FindViewById<View>(Resource.Id.fab)!;

        Swipe.Enabled = PullToRefresh;
        if (ShowBackButton)
        {
            Toolbar.SetNavigationIcon(Resource.Drawable.ic_arrow_back);
            Toolbar.NavigationClick += (_, _) => Finish();
        }
        if (MenuLayout != 0) Toolbar.InflateMenu(MenuLayout);
        Toolbar.MenuItemClick += (_, e) => OnToolbarMenu(e.Item!.ItemId);

        if (ContentLayout != 0) LayoutInflater.Inflate(ContentLayout, Body, true);

        OnReady(savedInstanceState);
    }

    protected override void OnDestroy()
    {
        _pulse?.Cancel();
        base.OnDestroy();
    }

    protected void SetTitleText(string title) => Toolbar.Title = title;

    protected T Find<T>(int id) where T : View => FindViewById<T>(id)!;

    protected void ShowSkeleton()
    {
        if (_pulse is not null) return;
        Body.Visibility = ViewStates.Invisible;
        _skeleton.Visibility = ViewStates.Visible;

        var pulse = ObjectAnimator.OfFloat(_skeleton, "alpha", 0.45f, 1f)!;
        pulse.SetDuration(850);
        pulse.RepeatCount = ValueAnimator.Infinite;
        pulse.RepeatMode = ValueAnimatorRepeatMode.Reverse;
        pulse.Start();
        _pulse = pulse;
    }

    protected void HideSkeleton()
    {
        _pulse?.Cancel();
        _pulse = null;
        _skeleton.Alpha = 1f;
        _skeleton.Visibility = ViewStates.Gone;
        Body.Visibility = ViewStates.Visible;
    }

    protected void SetFab(Action onClick, string description)
    {
        _fab.Visibility = ViewStates.Visible;
        _fab.ContentDescription = description;
        _fab.Click += (_, _) => onClick();

        // The button pops in rather than appearing.
        _fab.ScaleX = 0f;
        _fab.ScaleY = 0f;
        _fab.Animate()!.ScaleX(1f).ScaleY(1f).SetDuration(260).SetStartDelay(180).Start();
    }

    protected void ShowBanner(string text)
    {
        _banner.Text = text;
        _banner.Visibility = string.IsNullOrEmpty(text) ? ViewStates.Gone : ViewStates.Visible;
    }

    protected void ShowMessage(string text) => Snackbar.Make(ContentHost, text, Snackbar.LengthLong)!.Show();

    // Runs async work from an event handler; a thrown exception becomes a message instead of a crash.
    protected async void Launch(Func<Task> work)
    {
        try { await work(); }
        catch (Exception ex) { ShowBanner(ex.Message); }
    }

    protected void StartChild(Intent intent) => StartActivityForResult(intent, ReqChild);

    // System file picker (Storage Access Framework): no storage permission needed.
    protected void PickFile(Action<byte[]> onBytes)
    {
        _onPicked = onBytes;
        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("*/*");
        StartActivityForResult(intent, ReqPick);
    }

    protected void SaveFile(string fileName, byte[] data)
    {
        _pendingSave = data;
        var intent = new Intent(Intent.ActionCreateDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("application/octet-stream");
        intent.PutExtra(Intent.ExtraTitle, fileName);
        StartActivityForResult(intent, ReqSave);
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);

        if (requestCode == ReqChild)
        {
            if (resultCode == Result.Ok) OnChildChanged();
            return;
        }

        if (resultCode != Result.Ok || data?.Data is not { } uri) return;

        try
        {
            if (requestCode == ReqPick && _onPicked is not null)
            {
                using var input = ContentResolver!.OpenInputStream(uri)!;
                using var buffer = new MemoryStream();
                input.CopyTo(buffer);
                _onPicked(buffer.ToArray());
            }
            else if (requestCode == ReqSave && _pendingSave is not null)
            {
                using var output = ContentResolver!.OpenOutputStream(uri)!;
                output.Write(_pendingSave, 0, _pendingSave.Length);
                ShowMessage("Saved.");
            }
        }
        catch (Exception ex)
        {
            ShowBanner($"File error: {ex.Message}");
        }
        finally
        {
            _onPicked = null;
            _pendingSave = null;
        }
    }
}
