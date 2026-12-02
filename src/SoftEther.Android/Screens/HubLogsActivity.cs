using System.Linq;
using Android.App;
using Android.Content.PM;
using Android.Views;
using Android.Widget;
using SoftEther.App.Core.ViewModels;
using SoftEther.Droid.Ui;

namespace SoftEther.Droid.Screens;

[Activity(Label = "Hub logs",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class HubLogsActivity : ScreenActivity
{
    private HubLogsViewModel _vm = null!;
    private string _logFilter = "";

    protected override int ContentLayout => Resource.Layout.content_hub_logs;

    protected override ScreenViewModel CreateViewModel() => _vm = new HubLogsViewModel(Profile, HubName);

    protected override void OnBuilt()
    {
        SetTitleText("Hub logs");
        Toolbar.Subtitle = HubName;
        Find<EditText>(Resource.Id.search_input).TextChanged += (_, e) => { _logFilter = e.Text?.ToString() ?? ""; Render(); };
    }

    protected override void Render()
    {
        var settings = UiKit.ResetCard(Find<View>(Resource.Id.logging_card));
        CompoundButton? security = null;
        CompoundButton? packet = null;

        void Apply() => Launch(async () =>
        {
            await _vm.SetLogSettingsAsync(security!.Checked, packet!.Checked);
            SetResult(Result.Ok);
        });

        security = UiKit.TrailingSwitch(
            UiKit.AddRow(settings, "Security log", "Logins, logouts and configuration changes"), _vm.SaveSecurityLog, _ => Apply());
        packet = UiKit.TrailingSwitch(
            UiKit.AddRow(settings, "Packet log", "Traffic passing through the hub"), _vm.SavePacketLog, _ => Apply());

        var filesCard = Find<View>(Resource.Id.files_card);
        UiKit.ShowEmpty(filesCard, Find<View>(Resource.Id.files_empty), _vm.Files.Count == 0, "No log files");
        var files = UiKit.ResetCard(filesCard);
        foreach (var file in _vm.Files)
        {
            var f = file;
            UiKit.AddRow(files, f.FilePath, f.SizeText, () => Launch(() => _vm.OpenLogFileAsync(f.FilePath)), chevron: true);
        }

        var logSection = Find<View>(Resource.Id.log_section);
        logSection.Visibility = _vm.LogText is null ? ViewStates.Gone : ViewStates.Visible;
        if (_vm.LogText is { } text)
        {
            var shown = string.IsNullOrEmpty(_logFilter)
                ? text
                : string.Join("\n", text.Split('\n').Where(line => line.Contains(_logFilter, StringComparison.OrdinalIgnoreCase)));
            Find<TextView>(Resource.Id.log_text).Text = shown.Length == 0 ? "(no lines match \"" + _logFilter + "\")" : shown;
        }
    }
}
