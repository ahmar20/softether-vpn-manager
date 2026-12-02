using System.Text.Json;

namespace SoftEther.App.Core.Storage;

// Profile metadata (name, host, port, hub, pinned fingerprint) lives in plain app storage as one
// small JSON blob. Each profile's admin password is kept separately as a secret, keyed by the
// profile's id, so a password is never written into the metadata blob.
public static class ProfileStore
{
    private const string ListKey = "server_profiles";
    private static IAppStorage? _storage;

    // Each platform app calls this once at startup, before anything reads profiles.
    public static void Initialize(IAppStorage storage) => _storage = storage;

    private static IAppStorage Storage =>
        _storage ?? throw new InvalidOperationException("ProfileStore.Initialize must be called at app startup.");

    // Shared with ClientProfileStore, which keeps VPN Client profiles in the same underlying storage
    // under its own key, so only one Initialize call is needed at app startup.
    internal static IAppStorage StorageOrThrow => Storage;

    // First-launch onboarding is shown once per install.
    public static bool HasSeenOnboarding
    {
        get => Storage.GetString("HasSeenOnboarding") == "1";
        set => Storage.SetString("HasSeenOnboarding", value ? "1" : "0");
    }

    public static List<ServerProfile> LoadAll()
    {
        var json = Storage.GetString(ListKey);
        if (string.IsNullOrEmpty(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<ServerProfile>>(json) ?? [];
        }
        catch (JsonException)
        {
            // Corrupt or unreadable blob: treat as empty rather than crashing the app.
            return [];
        }
    }

    public static void SaveAll(List<ServerProfile> profiles) =>
        Storage.SetString(ListKey, JsonSerializer.Serialize(profiles));

    public static void Upsert(ServerProfile profile)
    {
        var all = LoadAll();
        var index = all.FindIndex(p => p.Id == profile.Id);
        if (index >= 0) all[index] = profile; else all.Add(profile);
        SaveAll(all);
    }

    public static void Delete(Guid id)
    {
        var all = LoadAll();
        all.RemoveAll(p => p.Id == id);
        SaveAll(all);
        Storage.RemoveSecret(PasswordKey(id));
        ProfileConnector.Forget(id);
    }

    public static Task<string?> GetPasswordAsync(Guid id) => Storage.GetSecretAsync(PasswordKey(id));

    public static Task SetPasswordAsync(Guid id, string password) => Storage.SetSecretAsync(PasswordKey(id), password);

    private static string PasswordKey(Guid id) => $"profile_{id}_password";
}
