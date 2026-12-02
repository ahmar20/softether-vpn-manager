using SoftEther.Rpc.Services;

namespace SoftEther.Droid.Screens;

// Passes the already-loaded user from the hub screen to the edit screen without flattening it into
// intent extras. Null means "add a new user".
internal static class UserEditHandoff
{
    public static ServerService.UserDetail? User { get; set; }
}
