using Android.Content;
using Android.Security.Keystore;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;
using SoftEther.App.Core.Storage;

namespace SoftEther.Droid.Infrastructure;

// Settings live in plain SharedPreferences. Secrets (admin passwords) are encrypted with an AES-256-GCM
// key that is generated inside the Android Keystore and never leaves it; only the ciphertext is stored.
public sealed class AndroidAppStorage(Context context) : IAppStorage
{
    private const string KeyAlias = "softether_manager_secrets";
    private const string Provider = "AndroidKeyStore";
    private const string Transformation = "AES/GCM/NoPadding";
    private const string SecretPrefix = "secret_";

    private readonly ISharedPreferences _prefs = context.GetSharedPreferences("softether_manager", FileCreationMode.Private)!;

    public string? GetString(string key) => _prefs.GetString(key, null);

    public void SetString(string key, string value)
    {
        var editor = _prefs.Edit()!;
        editor.PutString(key, value);
        editor.Apply();
    }

    public Task<string?> GetSecretAsync(string key) => Task.Run(() =>
    {
        var stored = _prefs.GetString(SecretPrefix + key, null);
        if (string.IsNullOrEmpty(stored)) return (string?)null;

        try
        {
            var blob = Convert.FromBase64String(stored);
            var iv = blob.AsSpan(0, 12).ToArray();
            var cipherText = blob.AsSpan(12).ToArray();

            var cipher = Cipher.GetInstance(Transformation)!;
            cipher.Init(CipherMode.DecryptMode, GetOrCreateKey(), new GCMParameterSpec(128, iv));
            return System.Text.Encoding.UTF8.GetString(cipher.DoFinal(cipherText)!);
        }
        catch (Exception)
        {
            // Key lost (e.g. restored to another device) or data corrupt: behave as "no password saved".
            return null;
        }
    });

    public Task SetSecretAsync(string key, string value) => Task.Run(() =>
    {
        var cipher = Cipher.GetInstance(Transformation)!;
        cipher.Init(CipherMode.EncryptMode, GetOrCreateKey());
        var iv = cipher.GetIV()!;
        var cipherText = cipher.DoFinal(System.Text.Encoding.UTF8.GetBytes(value))!;

        var blob = new byte[iv.Length + cipherText.Length];
        iv.CopyTo(blob, 0);
        cipherText.CopyTo(blob, iv.Length);

        var editor = _prefs.Edit()!;
        editor.PutString(SecretPrefix + key, Convert.ToBase64String(blob));
        editor.Commit();
    });

    public void RemoveSecret(string key)
    {
        var editor = _prefs.Edit()!;
        editor.Remove(SecretPrefix + key);
        editor.Apply();
    }

    private static IKey GetOrCreateKey()
    {
        var store = KeyStore.GetInstance(Provider)!;
        store.Load(null);

        if (store.GetKey(KeyAlias, null) is { } existing)
            return existing;

        var generator = KeyGenerator.GetInstance(KeyProperties.KeyAlgorithmAes, Provider)!;
        var spec = new KeyGenParameterSpec.Builder(KeyAlias, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
            .SetBlockModes(KeyProperties.BlockModeGcm)!
            .SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone)!
            .SetKeySize(256)!
            .Build()!;
        generator.Init(spec);
        return generator.GenerateKey()!;
    }
}
