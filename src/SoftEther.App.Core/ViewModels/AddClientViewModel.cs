using CommunityToolkit.Mvvm.ComponentModel;
using SoftEther.App.Core.Storage;
using SoftEther.Rpc.ClientProtocol;

namespace SoftEther.App.Core.ViewModels;

// Add a VPN Client to manage. Unlike adding a VPN Server, there is no certificate to probe first - the
// VPN Client's management protocol has no TLS at all (see ClientRpcTransport), so "Test and save" just
// opens the connection once (which also checks the password) and keeps it as the saved profile's live
// connection if it works.
public sealed class AddClientViewModel : ObservableObject
{
    private bool _isBusy;
    private string _status = "";
    private bool _tested;

    public bool IsBusy { get => _isBusy; private set { if (SetProperty(ref _isBusy, value)) OnPropertyChanged(nameof(CanSave)); } }

    public string Status
    {
        get => _status;
        private set { if (SetProperty(ref _status, value)) OnPropertyChanged(nameof(HasStatus)); }
    }

    public bool HasStatus => _status.Length > 0;
    public bool Tested { get => _tested; private set { if (SetProperty(ref _tested, value)) OnPropertyChanged(nameof(CanSave)); } }
    public bool CanSave => !IsBusy && Tested;

    public static int ParsePort(string? text) => int.TryParse(text, out var port) && port > 0 ? port : 9931;

    public async Task TestAsync(string? name, string? host, string? portText, string? password)
    {
        Status = "";
        Tested = false;

        host = host?.Trim();
        if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(password))
        {
            Status = "Enter a host and the VPN Client's management password.";
            return;
        }

        IsBusy = true;
        try
        {
            await using var transport = await ClientRpcTransport.ConnectAsync(host, ParsePort(portText), password);
            Tested = true;
        }
        catch (ClientRpcException ex)
        {
            Status = ex.Message;
        }
        catch (Exception ex)
        {
            Status = $"Couldn't reach the VPN Client: {ex.Message}";
        }
        finally { IsBusy = false; }
    }

    public async Task<bool> SaveAsync(string? name, string? host, string? portText, string? password)
    {
        if (!Tested) return false;

        name = name?.Trim();
        host = host?.Trim();
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(host) || string.IsNullOrEmpty(password))
        {
            Status = "Name, host and password are all required.";
            return false;
        }

        var profile = new ClientProfile { Name = name, Host = host, Port = ParsePort(portText) };

        IsBusy = true;
        try
        {
            ClientProfileStore.Upsert(profile);
            await ClientProfileStore.SetPasswordAsync(profile.Id, password);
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
