using CommunityToolkit.Mvvm.ComponentModel;
using SoftEther.App.Core.Storage;
using SoftEther.Rpc.Services;
using SoftEther.Rpc.Transport;

namespace SoftEther.App.Core.ViewModels;

// Everything the Add/Edit user form collects, in one place so both UIs fill it the same way.
public sealed class UserEditForm
{
    public string Name { get; set; } = "";
    public string GroupName { get; set; } = "";
    public string RealName { get; set; } = "";
    public string Note { get; set; } = "";
    public DateTime? ExpiresLocal { get; set; }
    public ServerService.UserAuthType AuthType { get; set; } = ServerService.UserAuthType.Password;
    public string? Password { get; set; }
    public byte[]? UserCertData { get; set; }
    public string? RootCertCommonName { get; set; }
    public string? RadiusUsername { get; set; }
    public string? NtUsername { get; set; }
    public bool UsePolicy { get; set; }
    public ServerService.UserSecurityPolicy? Policy { get; set; }
}

// Add or edit one user. Pass the existing user's detail to edit; null to add. Validates, then saves.
public sealed class UserEditViewModel(ServerProfile profile, string hubName, ServerService.UserDetail? existing)
    : HubScreenViewModel(profile, hubName)
{
    private IReadOnlyList<string> _groupNames = [];

    public ServerService.UserDetail? Existing { get; } = existing;
    public bool IsEdit => Existing is not null;

    // The hub's groups, for the group picker - a free-text group name is what used to make the server
    // reject CreateUser/SetUser with "group does not exist" whenever it was mistyped.
    public IReadOnlyList<string> GroupNames { get => _groupNames; private set => SetProperty(ref _groupNames, value); }

    protected override async Task LoadAsync(ServerService service)
    {
        var groups = await service.ListGroupsAsync(HubName);
        GroupNames = [.. groups.Select(g => g.Name)];
    }

    // True when saved; on false, Status says why.
    public async Task<bool> SaveAsync(UserEditForm form)
    {
        var name = IsEdit ? Existing!.Name : form.Name.Trim();
        if (string.IsNullOrEmpty(name))
        {
            Status = "A user name is required.";
            return false;
        }

        if (form.AuthType == ServerService.UserAuthType.Password && !IsEdit && string.IsNullOrEmpty(form.Password))
        {
            Status = "A password is required for a new password-authenticated user.";
            return false;
        }

        if (form.AuthType == ServerService.UserAuthType.UserCert && form.UserCertData is null)
        {
            Status = "Choose a certificate file first.";
            return false;
        }

        var request = new ServerService.UserEditRequest
        {
            HubName = HubName,
            Name = name,
            GroupName = form.GroupName,
            RealName = form.RealName,
            Note = form.Note,
            ExpiresUtc = form.ExpiresLocal?.ToUniversalTime(),
            AuthType = form.AuthType,
            Password = string.IsNullOrEmpty(form.Password) ? null : form.Password,
            UserCertData = form.UserCertData,
            RootCertCommonName = form.RootCertCommonName,
            RadiusUsername = form.RadiusUsername,
            NtUsername = form.NtUsername,
            UsePolicy = form.UsePolicy,
            Policy = form.UsePolicy ? form.Policy : null
        };

        return await ActionAsync(s => IsEdit ? s.SetUserAsync(request) : s.CreateUserAsync(request));
    }
}
