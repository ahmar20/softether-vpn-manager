using CommunityToolkit.Mvvm.ComponentModel;
using SoftEther.App.Core.Storage;
using SoftEther.Rpc.Transport;

namespace SoftEther.App.Core.ViewModels;

// Add server: probe the server's TLS certificate, show it, and only after the user trusts it save the
// profile with that exact SHA-256 fingerprint pinned. The admin password is never sent during the probe.
public sealed class AddServerViewModel : ObservableObject
{
    private bool _isBusy;
    private string _status = "";
    private ServerCertificateInfo? _probedCert;

    public bool IsBusy { get => _isBusy; private set { if (SetProperty(ref _isBusy, value)) OnPropertyChanged(nameof(CanTrustAndSave)); } }

    public string Status
    {
        get => _status;
        private set { if (SetProperty(ref _status, value)) OnPropertyChanged(nameof(HasStatus)); }
    }

    public bool HasStatus => _status.Length > 0;

    // The certificate that was actually fetched; null until a probe succeeds.
    public ServerCertificateInfo? ProbedCert
    {
        get => _probedCert;
        private set { if (SetProperty(ref _probedCert, value)) { OnPropertyChanged(nameof(CanTrustAndSave)); } }
    }

    public bool CanTrustAndSave => !IsBusy && ProbedCert is not null;

    public static int ParsePort(string? text) => int.TryParse(text, out var port) && port > 0 ? port : 5555;

    public async Task CheckCertificateAsync(string? host, string? portText)
    {
        Status = "";
        ProbedCert = null;

        host = host?.Trim();
        if (string.IsNullOrEmpty(host))
        {
            Status = "Enter a host or IP address first.";
            return;
        }

        IsBusy = true;
        try
        {
            ProbedCert = await CertificateProbe.FetchAsync(host, ParsePort(portText));
        }
        catch (Exception ex)
        {
            Status = $"Couldn't reach the server: {ex.Message}";
        }
        finally { IsBusy = false; }
    }

    // Returns true when the profile was saved.
    public async Task<bool> TrustAndSaveAsync(string? name, string? host, string? portText, string? password)
    {
        if (ProbedCert is null) return false;

        name = name?.Trim();
        host = host?.Trim();
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(host) || string.IsNullOrEmpty(password))
        {
            Status = "Name, host and password are all required.";
            return false;
        }

        var profile = new ServerProfile
        {
            Name = name,
            Host = host,
            Port = ParsePort(portText),
            PinnedCertSha256 = ProbedCert.Sha256
        };

        IsBusy = true;
        try
        {
            ProfileStore.Upsert(profile);
            await ProfileStore.SetPasswordAsync(profile.Id, password);
            return true;
        }
        catch (Exception ex)
        {
            Status = $"Couldn't save: {ex.Message}";
            return false;
        }
        finally { IsBusy = false; }
    }
}
