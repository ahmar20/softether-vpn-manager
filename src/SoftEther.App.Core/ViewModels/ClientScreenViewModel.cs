using CommunityToolkit.Mvvm.ComponentModel;
using SoftEther.App.Core.Storage;
using SoftEther.Rpc.ClientProtocol;

namespace SoftEther.App.Core.ViewModels;

// Base for every screen that talks to one saved VPN Client. Mirrors ScreenViewModel (server side): same
// IsBusy/IsInitialLoading/Status contract, so the same Android UI chrome (ScreenActivity) works for both.
public abstract class ClientScreenViewModel(ClientProfile profile) : ObservableObject
{
    private bool _isBusy;
    private bool _isInitialLoading;
    private bool _hasLoadedOnce;
    private string _status = "";

    public ClientProfile Profile { get; } = profile;

    public bool IsBusy { get => _isBusy; private set => SetProperty(ref _isBusy, value); }
    public bool IsInitialLoading { get => _isInitialLoading; private set => SetProperty(ref _isInitialLoading, value); }
    public bool HasLoadedOnce { get => _hasLoadedOnce; private set => SetProperty(ref _hasLoadedOnce, value); }

    public string Status
    {
        get => _status;
        protected set { if (SetProperty(ref _status, value)) OnPropertyChanged(nameof(HasStatus)); }
    }

    public bool HasStatus => _status.Length > 0;

    public async Task RefreshAsync()
    {
        if (!HasLoadedOnce) IsInitialLoading = true; else IsBusy = true;
        try { await TryAsync(LoadAsync); }
        finally { HasLoadedOnce = true; IsInitialLoading = false; IsBusy = false; }
    }

    protected abstract Task LoadAsync(ClientRpcService service);

    protected async Task<bool> WriteAsync(Func<ClientRpcService, Task> action)
    {
        IsBusy = true;
        try
        {
            if (!await TryAsync(action)) return false;
            await TryAsync(LoadAsync);
            return true;
        }
        finally { IsBusy = false; }
    }

    protected async Task<bool> ActionAsync(Func<ClientRpcService, Task> action)
    {
        IsBusy = true;
        try { return await TryAsync(action); }
        finally { IsBusy = false; }
    }

    protected async Task<T?> QueryAsync<T>(Func<ClientRpcService, Task<T>> query)
    {
        T? result = default;
        var ok = await ActionAsync(async s => result = await query(s));
        return ok ? result : default;
    }

    private async Task<bool> TryAsync(Func<ClientRpcService, Task> action)
    {
        try
        {
            var connect = await ClientConnector.ConnectAsync(Profile);
            if (!connect.Success)
            {
                Status = connect.Error ?? "Couldn't connect to the VPN Client.";
                return false;
            }

            await action(new ClientRpcService(connect.Transport!));
            Status = "";
            return true;
        }
        catch (ClientRpcException ex)
        {
            Status = $"The VPN Client reported an error: {ex.Message}";
            return false;
        }
        catch (Exception ex)
        {
            Status = $"Couldn't reach the VPN Client: {ex.Message}";
            return false;
        }
    }
}
