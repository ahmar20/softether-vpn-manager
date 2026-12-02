using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Widget;
using AndroidX.AppCompat.App;
using SoftEther.App.Core.ViewModels;

namespace SoftEther.Droid.Screens;

// First launch only: three short steps that fade into each other (activity_onboarding.xml). Skippable and
// never shown again.
[Activity(Label = "Welcome", ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class OnboardingActivity : AppCompatActivity
{
    private static readonly (string Title, string Text)[] Steps =
    [
        ("Manage your SoftEther VPN", "Add your VPN server by its address and admin password. The app talks to the server's own admin API; nothing goes through anyone else."),
        ("Your server is pinned", "The first time you connect you are shown the server's certificate fingerprint. The app only ever talks to a server whose fingerprint you approved."),
        ("Your password stays on this phone", "The admin password is encrypted with a key held by the Android Keystore. It is never stored in plain text and never sent anywhere but your server.")
    ];

    private int _step;
    private View _content = null!;
    private TextView _title = null!;
    private TextView _text = null!;
    private Button _next = null!;
    private View[] _dots = null!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        SetContentView(Resource.Layout.activity_onboarding);

        // Seen as soon as it is shown, so backing out of it never brings it back.
        ServerListViewModel.MarkOnboardingSeen();

        _content = FindViewById<View>(Resource.Id.onboarding_content)!;
        _title = FindViewById<TextView>(Resource.Id.onboarding_title)!;
        _text = FindViewById<TextView>(Resource.Id.onboarding_text)!;
        _next = FindViewById<Button>(Resource.Id.next_button)!;
        _dots =
        [
            FindViewById<View>(Resource.Id.dot_0)!,
            FindViewById<View>(Resource.Id.dot_1)!,
            FindViewById<View>(Resource.Id.dot_2)!
        ];

        FindViewById<Button>(Resource.Id.skip_button)!.Click += (_, _) => Finish();
        _next.Click += (_, _) => Advance();

        Show(animate: false);
    }

    private void Advance()
    {
        if (_step >= Steps.Length - 1)
        {
            Finish();
            return;
        }
        _step++;
        Show(animate: true);
    }

    private void Show(bool animate)
    {
        void Apply()
        {
            _title.Text = Steps[_step].Title;
            _text.Text = Steps[_step].Text;
            _next.Text = _step == Steps.Length - 1 ? "Get started" : "Next";
            for (var i = 0; i < _dots.Length; i++)
                _dots[i].Alpha = i == _step ? 1f : 0.3f;
        }

        if (!animate)
        {
            Apply();
            return;
        }

        _content.Animate()!.Alpha(0f).SetDuration(140).WithEndAction(new Java.Lang.Runnable(() =>
        {
            Apply();
            _content.Animate()!.Alpha(1f).SetDuration(220).Start();
        }))!.Start();
    }
}
