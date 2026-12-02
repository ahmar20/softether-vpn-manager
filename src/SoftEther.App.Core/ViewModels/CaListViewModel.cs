using SoftEther.App.Core.Storage;
using SoftEther.Rpc.Services;

namespace SoftEther.App.Core.ViewModels;

public sealed record CaRow(uint Key, string Subject, string Subtitle)
{
    public static CaRow From(TrustedCaSummary c) => new(
        c.Key,
        string.IsNullOrEmpty(c.Subject) ? "(unknown subject)" : c.Subject,
        c.ExpiresUtc is { } exp ? $"Expires {exp:yyyy-MM-dd}" : "Issuer: " + c.Issuer);
}

public sealed class CaListViewModel(ServerProfile profile, string hubName) : HubScreenViewModel(profile, hubName)
{
    private IReadOnlyList<CaRow> _items = [];

    public IReadOnlyList<CaRow> Items { get => _items; private set => SetProperty(ref _items, value); }

    protected override async Task LoadAsync(ServerService service)
    {
        var cas = await service.ListTrustedCasAsync(HubName);
        Items = [.. cas.Select(CaRow.From)];
    }

    // The UI picks the certificate file and hands over its bytes.
    public Task<bool> AddAsync(byte[] certificate) => WriteAsync(s => s.AddTrustedCaAsync(HubName, certificate));

    public Task<bool> DeleteAsync(uint key) => WriteAsync(s => s.DeleteTrustedCaAsync(HubName, key));

    public void ReportError(string message) => Status = message;
}
