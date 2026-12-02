using SoftEther.App.Core.Storage;
using SoftEther.Rpc.Services;

namespace SoftEther.App.Core.ViewModels;

public sealed record GroupRow(string Name, string RealName, string Note, string Subtitle, string UsersText)
{
    public static GroupRow From(GroupSummary g) => new(
        g.Name, g.RealName, g.Note,
        string.IsNullOrEmpty(g.Note) ? g.RealName : g.Note,
        $"{g.NumUsers} users");
}

public sealed class GroupsViewModel(ServerProfile profile, string hubName) : HubScreenViewModel(profile, hubName)
{
    private IReadOnlyList<GroupRow> _items = [];

    public IReadOnlyList<GroupRow> Items { get => _items; private set => SetProperty(ref _items, value); }

    protected override async Task LoadAsync(ServerService service)
    {
        var groups = await service.ListGroupsAsync(HubName);
        Items = [.. groups.Select(GroupRow.From)];
    }

    public Task<bool> CreateAsync(string name, string realName, string note) =>
        WriteAsync(s => s.CreateGroupAsync(HubName, name, realName, note));

    public Task<bool> UpdateAsync(string name, string realName, string note) =>
        WriteAsync(s => s.SetGroupAsync(HubName, name, realName, note));

    public Task<bool> DeleteAsync(string name) => WriteAsync(s => s.DeleteGroupAsync(HubName, name));
}
