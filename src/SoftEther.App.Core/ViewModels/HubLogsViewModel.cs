using SoftEther.App.Core.Storage;
using SoftEther.Rpc.Services;

namespace SoftEther.App.Core.ViewModels;

public sealed record LogFileRow(string FilePath, string SizeText)
{
    public static LogFileRow From(LogFileSummary f) => new(f.FilePath, $"{f.FileSizeBytes / 1024.0:F1} KB");
}

public sealed class HubLogsViewModel(ServerProfile profile, string hubName) : HubScreenViewModel(profile, hubName)
{
    private bool _saveSecurityLog;
    private bool _savePacketLog;
    private IReadOnlyList<LogFileRow> _files = [];
    private string? _logText;

    public bool SaveSecurityLog { get => _saveSecurityLog; private set => SetProperty(ref _saveSecurityLog, value); }
    public bool SavePacketLog { get => _savePacketLog; private set => SetProperty(ref _savePacketLog, value); }
    public IReadOnlyList<LogFileRow> Files { get => _files; private set => SetProperty(ref _files, value); }

    // Contents of the log file last opened; null until one is.
    public string? LogText { get => _logText; private set => SetProperty(ref _logText, value); }

    protected override async Task LoadAsync(ServerService service)
    {
        var settings = await service.GetHubLogAsync(HubName);
        SaveSecurityLog = settings.SaveSecurityLog;
        SavePacketLog = settings.SavePacketLog;

        var files = await service.ListLogFilesAsync();
        Files = [.. files
            .Where(f => f.FilePath.Contains(HubName, StringComparison.OrdinalIgnoreCase)
                     || f.FilePath.Contains("security", StringComparison.OrdinalIgnoreCase)
                     || f.FilePath.Contains("packet", StringComparison.OrdinalIgnoreCase))
            .Select(LogFileRow.From)];
    }

    public async Task SetLogSettingsAsync(bool saveSecurityLog, bool savePacketLog)
    {
        if (await ActionAsync(s => s.SetHubLogAsync(HubName, saveSecurityLog, savePacketLog)))
        {
            SaveSecurityLog = saveSecurityLog;
            SavePacketLog = savePacketLog;
        }
    }

    public async Task OpenLogFileAsync(string filePath)
    {
        var text = await QueryAsync(s => s.ReadLogFileTextAsync(filePath));
        if (text is not null)
            LogText = string.IsNullOrEmpty(text) ? "(empty)" : text;
    }
}
