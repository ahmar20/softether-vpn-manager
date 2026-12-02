using SoftEther.App.Core.Storage;
using SoftEther.Rpc.Services;

namespace SoftEther.App.Core.ViewModels;

public sealed record AccessRuleRow(uint Id, string Title, string Subtitle)
{
    public static AccessRuleRow From(AccessRuleSummary r) => new(
        r.Id,
        $"#{r.Priority}  {(r.Discard ? "Discard" : "Pass")}" + (string.IsNullOrEmpty(r.Note) ? "" : $"  ({r.Note})") + (r.Active ? "" : "  [disabled]"),
        $"{r.SrcIp}/{r.SrcMask} -> {r.DestIp}/{r.DestMask}  proto {r.Protocol}");
}

public sealed record AccessRuleInput(string SrcIp, string SrcMask, string DestIp, string DestMask, uint Priority, bool Discard);

public sealed class AccessListViewModel(ServerProfile profile, string hubName) : HubScreenViewModel(profile, hubName)
{
    private IReadOnlyList<AccessRuleRow> _items = [];

    public IReadOnlyList<AccessRuleRow> Items { get => _items; private set => SetProperty(ref _items, value); }

    protected override async Task LoadAsync(ServerService service)
    {
        var rules = await service.ListAccessRulesAsync(HubName);
        Items = [.. rules.OrderBy(r => r.Priority).Select(AccessRuleRow.From)];
    }

    // SoftEther has only AddAccess / DeleteAccess, so a rule can be added or deleted but not edited in place.
    public Task<bool> AddRuleAsync(AccessRuleInput rule) =>
        WriteAsync(s => s.AddAccessRuleAsync(
            HubName, note: "", active: true, priority: rule.Priority, discard: rule.Discard,
            srcIp: rule.SrcIp, srcMask: rule.SrcMask, destIp: rule.DestIp, destMask: rule.DestMask,
            protocol: 0, srcPortStart: 0, srcPortEnd: 0, destPortStart: 0, destPortEnd: 0,
            srcUsername: "", destUsername: ""));

    public Task<bool> DeleteRuleAsync(uint id) => WriteAsync(s => s.DeleteAccessRuleAsync(HubName, id));
}
