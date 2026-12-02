using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Views;
using Android.Widget;
using Google.Android.Material.Dialog;
using Google.Android.Material.TextField;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;
using SoftEther.Rpc.Services;

namespace SoftEther.Droid.Screens;

// Add or edit a user (content_user_edit.xml): identity, expiry, one of the six authentication types, and an
// optional security policy.
[Activity(Label = "User", WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class UserEditActivity : ScreenActivity
{
    public const string ExtraEdit = "edit";

    private static readonly string[] AuthNames =
        ["Anonymous", "Password", "User certificate", "Root certificate (common name)", "RADIUS", "NT domain"];

    private UserEditViewModel _vm = null!;
    private bool _populated;
    private DateTime? _expires;
    private byte[]? _certBytes;
    private int _authIndex = (int)ServerService.UserAuthType.Password;
    private string _groupName = "";
    private List<string> _groupNames = [];
    private string? _pendingGroupName;

    protected override int ContentLayout => Resource.Layout.content_user_edit;
    protected override int MenuLayout => 0;
    protected override bool PullToRefresh => false;

    protected override ScreenViewModel CreateViewModel() => _vm = new UserEditViewModel(Profile, HubName, UserEditHandoff.User);

    protected override void OnBuilt()
    {
        // The edit screen needs the user the hub screen loaded; without it (process was recreated) go back.
        if (Intent!.GetBooleanExtra(ExtraEdit, false) && UserEditHandoff.User is null)
        {
            Finish();
            return;
        }

        SetTitleText(_vm.IsEdit ? "Edit user" : "Add user");
        Toolbar.Subtitle = HubName;

        Find<Button>(Resource.Id.expires_button).Click += (_, _) => Dialogs.PickDate(this, _expires, picked =>
        {
            _expires = picked.Date.AddDays(1).AddSeconds(-1);   // valid through the end of the chosen day
            RefreshExpiry();
        });
        Find<Button>(Resource.Id.clear_expiry_button).Click += (_, _) =>
        {
            _expires = null;
            RefreshExpiry();
        };
        Find<Button>(Resource.Id.auth_button).Click += (_, _) =>
        {
            var builder = new MaterialAlertDialogBuilder(this);
            builder.SetTitle("Authentication");
            builder.SetSingleChoiceItems(AuthNames, _authIndex, (dialog, e) =>
            {
                _authIndex = e.Which;
                UpdateAuth();
                ((Android.Content.IDialogInterface?)dialog)?.Dismiss();
            });
            builder.Show();
        };
        Find<Button>(Resource.Id.cert_button).Click += (_, _) => PickFile(bytes =>
        {
            _certBytes = bytes;
            RefreshCert();
        });
        Find<CompoundButton>(Resource.Id.use_policy).CheckedChange += (_, e) => UpdatePolicyVisibility(e.IsChecked);
        Find<Button>(Resource.Id.group_button).Click += (_, _) => ShowGroupPicker();
        Find<Button>(Resource.Id.save_button).Click += (_, _) => Launch(SaveAsync);
    }

    // Picks up the result of "+ New group" (OpenScreen<GroupsActivity> via the group picker): the group
    // list reloads on resume regardless, but the name arrives here immediately so the button doesn't wait
    // on that reload to show what was just created.
    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        if (requestCode == ReqChild && resultCode == Result.Ok)
            _pendingGroupName = data?.GetStringExtra(GroupsActivity.ExtraCreatedName);
        base.OnActivityResult(requestCode, resultCode, data);
    }

    protected override void OnChildChanged()
    {
        base.OnChildChanged();
        if (_pendingGroupName is { } name)
        {
            _groupName = name;
            _pendingGroupName = null;
            RefreshGroupButton();
        }
    }

    // The form is filled once; later renders (status changes) must not overwrite what the user typed.
    protected override void Render()
    {
        _groupNames = [.. _vm.GroupNames];

        if (_populated) return;
        _populated = true;

        var existing = _vm.Existing;
        _groupName = existing?.GroupName ?? "";
        var policy = existing?.Policy ?? new ServerService.UserSecurityPolicy();
        _expires = existing?.ExpiresUtc is { } e && e.Year < 2100 ? e.ToLocalTime() : null;
        _authIndex = (int)(existing?.AuthType ?? ServerService.UserAuthType.Password);

        Set(Resource.Id.name_edit, existing?.Name ?? "");
        Find<EditText>(Resource.Id.name_edit).Enabled = existing is null;
        RefreshGroupButton();
        Set(Resource.Id.real_edit, existing?.RealName ?? "");
        Set(Resource.Id.note_edit, existing?.Note ?? "");
        Set(Resource.Id.root_cn_edit, existing?.RootCertCommonName ?? "");
        Set(Resource.Id.radius_edit, existing?.RadiusUsername ?? "");
        Set(Resource.Id.nt_edit, existing?.NtUsername ?? "");
        if (existing is not null)
            Find<TextInputLayout>(Resource.Id.password_layout).Hint = "New password (leave empty to keep)";

        Find<CompoundButton>(Resource.Id.use_policy).Checked = existing?.UsePolicy ?? false;
        Find<CompoundButton>(Resource.Id.allow).Checked = policy.AllowAccess;
        Set(Resource.Id.max_up_edit, policy.MaxUploadBps.ToString());
        Set(Resource.Id.max_down_edit, policy.MaxDownloadBps.ToString());
        Set(Resource.Id.max_conn_edit, policy.MaxConnection.ToString());
        Set(Resource.Id.timeout_edit, policy.TimeOutSeconds.ToString());
        Set(Resource.Id.multi_edit, policy.MultiLogins.ToString());
        Set(Resource.Id.vlan_edit, policy.VLanId.ToString());
        Find<CompoundButton>(Resource.Id.no_broadcast).Checked = policy.NoBroadcastLimiter;
        Find<CompoundButton>(Resource.Id.fix_pwd).Checked = policy.FixPassword;
        Find<CompoundButton>(Resource.Id.no_save_pwd).Checked = policy.NoSavePassword;
        Find<CompoundButton>(Resource.Id.check_mac).Checked = policy.CheckMac;
        Set(Resource.Id.max_mac_edit, policy.MaxMac.ToString());
        Find<CompoundButton>(Resource.Id.check_ip).Checked = policy.CheckIp;
        Set(Resource.Id.max_ip_edit, policy.MaxIp.ToString());

        RefreshExpiry();
        RefreshCert();
        UpdateAuth();
        UpdatePolicyVisibility(Find<CompoundButton>(Resource.Id.use_policy).Checked);
    }

    private void Set(int id, string text) => Find<EditText>(id).Text = text;
    private string Text(int id) => Find<EditText>(id).Text?.Trim() ?? "";
    private bool Checked(int id) => Find<CompoundButton>(id).Checked;

    private void Show(int id, bool visible) => Find<View>(id).Visibility = visible ? ViewStates.Visible : ViewStates.Gone;

    private void UpdatePolicyVisibility(bool on) => Show(Resource.Id.group_policy, on);

    private void UpdateAuth()
    {
        var type = (ServerService.UserAuthType)_authIndex;
        Find<Button>(Resource.Id.auth_button).Text = $"Authentication: {AuthNames[_authIndex]}";
        Show(Resource.Id.group_password, type == ServerService.UserAuthType.Password);
        Show(Resource.Id.group_cert, type == ServerService.UserAuthType.UserCert);
        Show(Resource.Id.group_root, type == ServerService.UserAuthType.RootCert);
        Show(Resource.Id.group_radius, type == ServerService.UserAuthType.Radius);
        Show(Resource.Id.group_nt, type == ServerService.UserAuthType.NtDomain);
    }

    private void RefreshExpiry() =>
        Find<Button>(Resource.Id.expires_button).Text = _expires is { } d ? $"Expires: {d:yyyy-MM-dd}" : "Expires: never";

    private void RefreshGroupButton() =>
        Find<Button>(Resource.Id.group_button).Text = _groupName.Length == 0 ? "Group: none" : $"Group: {_groupName}";

    // "(no group)" first, then every real group on the hub, then "+ New group" last - no free text, so a
    // mistyped name can no longer make CreateUser/SetUser fail with "group does not exist".
    private void ShowGroupPicker()
    {
        var items = new List<string> { "(no group)" };
        items.AddRange(_groupNames);
        items.Add("+ New group");
        Dialogs.Choose(this, "Group", [.. items], which =>
        {
            if (which == 0) { _groupName = ""; RefreshGroupButton(); }
            else if (which == items.Count - 1) OpenScreen<GroupsActivity>(HubName, i => i.PutExtra(GroupsActivity.ExtraAutoAdd, true));
            else { _groupName = _groupNames[which - 1]; RefreshGroupButton(); }
        });
    }

    private void RefreshCert() =>
        Find<Button>(Resource.Id.cert_button).Text = _certBytes is null ? "Choose certificate file" : $"Certificate chosen ({_certBytes.Length} bytes)";

    private bool TryUint(int id, out uint value)
    {
        var text = Text(id);
        if (text.Length == 0) { value = 0; return true; }
        return uint.TryParse(text, out value);
    }

    private async Task SaveAsync()
    {
        var model = new UserEditForm
        {
            Name = Text(Resource.Id.name_edit),
            GroupName = _groupName,
            RealName = Text(Resource.Id.real_edit),
            Note = Text(Resource.Id.note_edit),
            ExpiresLocal = _expires,
            AuthType = (ServerService.UserAuthType)_authIndex,
            Password = Find<EditText>(Resource.Id.password_edit).Text,
            UserCertData = _certBytes,
            RootCertCommonName = Text(Resource.Id.root_cn_edit),
            RadiusUsername = Text(Resource.Id.radius_edit),
            NtUsername = Text(Resource.Id.nt_edit),
            UsePolicy = Checked(Resource.Id.use_policy)
        };

        if (model.UsePolicy)
        {
            if (!TryUint(Resource.Id.max_up_edit, out var up) || !TryUint(Resource.Id.max_down_edit, out var down)
                || !TryUint(Resource.Id.max_conn_edit, out var conn) || !TryUint(Resource.Id.timeout_edit, out var timeout)
                || !TryUint(Resource.Id.multi_edit, out var multi) || !TryUint(Resource.Id.vlan_edit, out var vlan)
                || !TryUint(Resource.Id.max_mac_edit, out var maxMac) || !TryUint(Resource.Id.max_ip_edit, out var maxIp))
            {
                ShowBanner("Policy numbers must be whole numbers (0 or more).");
                return;
            }

            model.Policy = new ServerService.UserSecurityPolicy
            {
                AllowAccess = Checked(Resource.Id.allow),
                MaxUploadBps = up,
                MaxDownloadBps = down,
                MaxConnection = conn,
                TimeOutSeconds = timeout,
                MultiLogins = multi,
                VLanId = vlan,
                NoBroadcastLimiter = Checked(Resource.Id.no_broadcast),
                FixPassword = Checked(Resource.Id.fix_pwd),
                NoSavePassword = Checked(Resource.Id.no_save_pwd),
                CheckMac = Checked(Resource.Id.check_mac),
                CheckIp = Checked(Resource.Id.check_ip),
                MaxMac = maxMac,
                MaxIp = maxIp
            };
        }

        if (!await Changed(_vm.SaveAsync(model))) return;
        Finish();
    }
}
