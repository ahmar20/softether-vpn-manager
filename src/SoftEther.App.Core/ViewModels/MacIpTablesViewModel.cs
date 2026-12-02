using SoftEther.App.Core.Storage;
using SoftEther.Rpc.Services;

namespace SoftEther.App.Core.ViewModels;

public sealed record TableRow(string Primary, string Secondary)
{
    public static TableRow From(MacTableEntry m) =>
        new($"{m.MacAddress}  (session: {m.SessionName})", m.VlanId == 0 ? "" : $"VLAN {m.VlanId}");

    public static TableRow From(IpTableEntry i) =>
        new($"{i.IpAddress}  (session: {i.SessionName})", i.DhcpAllocated ? "DHCP" : "Static");
}

public enum HubTable { Mac, Ip }

public sealed class MacIpTablesViewModel(ServerProfile profile, string hubName) : HubScreenViewModel(profile, hubName)
{
    private HubTable _selectedTable = HubTable.Mac;
    private IReadOnlyList<TableRow> _rows = [];

    public HubTable SelectedTable { get => _selectedTable; private set => SetProperty(ref _selectedTable, value); }
    public IReadOnlyList<TableRow> Rows { get => _rows; private set => SetProperty(ref _rows, value); }

    protected override async Task LoadAsync(ServerService service)
    {
        Rows = SelectedTable == HubTable.Ip
            ? [.. (await service.ListIpTableAsync(HubName)).Select(TableRow.From)]
            : [.. (await service.ListMacTableAsync(HubName)).Select(TableRow.From)];
    }

    public Task SelectTableAsync(HubTable table)
    {
        SelectedTable = table;
        return RefreshAsync();
    }
}
