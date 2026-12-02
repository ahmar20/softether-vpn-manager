using Android.App;
using Android.Runtime;
using AndroidX.AppCompat.App;
using SoftEther.App.Core.Storage;

namespace SoftEther.Droid.Infrastructure;

[Application(Label = "@string/app_name", Icon = "@mipmap/ic_launcher", RoundIcon = "@mipmap/ic_launcher_round",
    Theme = "@style/AppTheme", AllowBackup = false, SupportsRtl = true)]
public sealed class SoftEtherApp(IntPtr handle, JniHandleOwnership ownership) : Application(handle, ownership)
{
    public override void OnCreate()
    {
        base.OnCreate();
        // Dark-first, like the admin/ops tools this app is modeled on (UniFi, Synology DSM, Tailscale):
        // the app opens in dark regardless of the system setting, rather than inheriting light-by-default.
        // Both palettes are fully themed (Resources/values(-night)/colors.xml), so this is just which one
        // a first launch sees; it is not a permanent toggle, and Android still remembers if the user later
        // forces light mode for this app from system settings.
        AppCompatDelegate.DefaultNightMode = AppCompatDelegate.ModeNightYes;

        // Everything in Core reads profiles through this; it must be set before any screen starts.
        ProfileStore.Initialize(new AndroidAppStorage(this));
    }
}
