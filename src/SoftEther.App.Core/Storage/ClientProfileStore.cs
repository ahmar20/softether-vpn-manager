using System.Text.Json;

namespace SoftEther.App.Core.Storage;

public static class ClientProfileStore
{
    private const string ListKey = "client_profiles";

    private static IAppStorage Storage => ProfileStore.StorageOrThrow;

    public static List<ClientProfile> LoadAll()
    {
        var json = Storage.GetString(ListKey);
        if (string.IsNullOrEmpty(json)) return [];
        try { return JsonSerializer.Deserialize<List<ClientProfile>>(json) ?? []; }
        catch (JsonException) { return []; }
    }

    public static void SaveAll(List<ClientProfile> profiles) =>
        Storage.SetString(ListKey, JsonSerializer.Serialize(profiles));

    public static void Upsert(ClientProfile profile)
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
        ClientConnector.Forget(id);
    }

    public static Task<string?> GetPasswordAsync(Guid id) => Storage.GetSecretAsync(PasswordKey(id));
    public static Task SetPasswordAsync(Guid id, string password) => Storage.SetSecretAsync(PasswordKey(id), password);

    private static string PasswordKey(Guid id) => $"client_password_{id}";
}
