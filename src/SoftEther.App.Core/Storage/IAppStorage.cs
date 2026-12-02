namespace SoftEther.App.Core.Storage;

// The only platform-specific piece the core needs: where to keep small settings and secrets.
// Android implements it with SharedPreferences + the Keystore, Windows with local settings +
// the credential locker (MAUI reference app: Preferences + SecureStorage).
public interface IAppStorage
{
    string? GetString(string key);
    void SetString(string key, string value);

    Task<string?> GetSecretAsync(string key);
    Task SetSecretAsync(string key, string value);
    void RemoveSecret(string key);
}
