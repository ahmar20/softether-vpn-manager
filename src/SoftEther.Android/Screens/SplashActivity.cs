using Android.App;
using Android.Content;
using Android.OS;

namespace SoftEther.Droid.Screens;

// The app's own splash screen: a fixed navy background with the app icon (activity_splash.xml), identical
// in light and dark mode. Android 12+ shows its own system splash first; Theme.Splash makes that one the
// same navy, so the hand-off to this screen is seamless. Plain Activity, not BaseActivity - there is no
// chrome to wire up. NoHistory so it never reappears on Back from ServersActivity.
[Activity(Label = "@string/app_name", MainLauncher = true, Exported = true, NoHistory = true,
    Theme = "@style/Theme.Splash")]
public sealed class SplashActivity : Activity
{
    private const int ShowMillis = 800;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        SetContentView(Resource.Layout.activity_splash);

        new Handler(Looper.MainLooper!).PostDelayed(() =>
        {
            StartActivity(new Intent(this, typeof(ServersActivity)));
            Finish();
        }, ShowMillis);
    }
}
