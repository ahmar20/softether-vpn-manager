using Android.App;
using Android.Content;
using Android.OS;

namespace SoftEther.Droid.Screens;

// Cold-start splash: shown for an instant while the process starts (its background is drawn by the
// Theme.Splash window theme, so there is no flash of a blank white window first), then hands straight
// off to the real home screen. Plain Activity, not BaseActivity - there is no chrome to wire up here.
// NoHistory so it never reappears on Back from ServersActivity.
[Activity(Label = "@string/app_name", MainLauncher = true, Exported = true, NoHistory = true,
    Theme = "@style/Theme.Splash")]
public sealed class SplashActivity : Activity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        StartActivity(new Intent(this, typeof(ServersActivity)));
        Finish();
    }
}
