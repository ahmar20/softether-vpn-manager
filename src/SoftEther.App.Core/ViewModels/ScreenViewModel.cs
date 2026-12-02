using CommunityToolkit.Mvvm.ComponentModel;
using SoftEther.App.Core.Storage;
using SoftEther.Rpc.Services;
using SoftEther.Rpc.Transport;

namespace SoftEther.App.Core.ViewModels;

// Base for every screen that talks to one saved server. Owns the busy/loading/status state and the
// single error-handling path, so each screen's view model is just "what to load" and "what actions".
//
//   IsInitialLoading - first load only: UIs show skeleton placeholders instead of the content
//   IsBusy           - later refreshes and actions: UIs keep the content and show a spinner
//   Status           - inline error/info text; empty when there is nothing to say
public abstract class ScreenViewModel(ServerProfile profile) : ObservableObject
{
    private bool _isBusy;
    private bool _isInitialLoading;
    private bool _hasLoadedOnce;
    private string _status = "";

    public ServerProfile Profile { get; } = profile;

    public bool IsBusy { get => _isBusy; private set => SetProperty(ref _isBusy, value); }
    public bool IsInitialLoading { get => _isInitialLoading; private set => SetProperty(ref _isInitialLoading, value); }
    public bool HasLoadedOnce { get => _hasLoadedOnce; private set => SetProperty(ref _hasLoadedOnce, value); }

    public string Status
    {
        get => _status;
        protected set
        {
            if (SetProperty(ref _status, value))
                OnPropertyChanged(nameof(HasStatus));
        }
    }

    public bool HasStatus => _status.Length > 0;

    // Loads (or reloads) the screen's data. Safe to call repeatedly; UIs call it on appear and on pull-to-refresh.
    public async Task RefreshAsync()
    {
        if (!HasLoadedOnce) IsInitialLoading = true; else IsBusy = true;
        try
        {
            await TryAsync(LoadAsync);
        }
        finally
        {
            HasLoadedOnce = true;
            IsInitialLoading = false;
            IsBusy = false;
        }
    }

    protected abstract Task LoadAsync(ServerService service);

    // A change on the server: run it, then reload so the screen reflects it. Returns false if it failed.
    protected async Task<bool> WriteAsync(Func<ServerService, Task> action)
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

    // A call that does not need a reload afterwards (navigating away, a toggle the UI already shows, etc).
    protected async Task<bool> ActionAsync(Func<ServerService, Task> action)
    {
        IsBusy = true;
        try { return await TryAsync(action); }
        finally { IsBusy = false; }
    }

    // A read used to fill a dialog or detail screen (current settings, one user, ...). Null on failure.
    protected async Task<T?> QueryAsync<T>(Func<ServerService, Task<T>> query)
    {
        T? result = default;
        var ok = await ActionAsync(async s => result = await query(s));
        return ok ? result : default;
    }

    private async Task<bool> TryAsync(Func<ServerService, Task> action)
    {
        try
        {
            var connect = await ProfileConnector.ConnectAsync(Profile);
            if (!connect.Success)
            {
                Status = connect.Error ?? "Couldn't connect to the server.";
                return false;
            }

            await action(new ServerService(connect.Client!));
            Status = "";
            return true;
        }
        catch (RpcException ex)
        {
            Status = $"Server rejected the request: {ex.Message}";
            return false;
        }
        catch (Exception ex)
        {
            Status = $"Couldn't reach the server: {ex.Message}";
            return false;
        }
    }
}

// Base for screens that belong to one hub of a server.
public abstract class HubScreenViewModel(ServerProfile profile, string hubName) : ScreenViewModel(profile)
{
    public string HubName { get; } = hubName;
}
