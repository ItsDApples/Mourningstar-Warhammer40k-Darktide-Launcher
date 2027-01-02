using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dmm.Core;

public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public static T? FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);
    public static string ToJson<T>(T value) => JsonSerializer.Serialize(value, Options);
}

public sealed class AppConfig
{
    public string? GameDir { get; set; }
    public string LauncherUpdateChannel { get; set; } = "stable";
    public int BackupMaxPerType { get; set; } = 10;
    public int BackupMaxTotalMb { get; set; } = 2048;
    public bool CleanupEnabled { get; set; } = false;
    public int CleanupIntervalDays { get; set; } = 7;
    public int BackupRetentionDays { get; set; } = 30;
    public int CacheRetentionDays { get; set; } = 14;
    public string LastCleanupAt { get; set; } = "";
}

public sealed class ModInfo
{
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Version { get; set; } = "";
    public string Author { get; set; } = "";
    public string Note { get; set; } = "";
    public string Description { get; set; } = "";
    public bool Enabled { get; set; }
    public int? Order { get; set; }
    public bool Missing { get; set; }
    public List<string> Dependencies { get; set; } = new();
    public List<string> RequiredDependencies { get; set; } = new();
    public List<string> SelfAfter { get; set; } = new();
    public List<string> SelfBefore { get; set; } = new();
}

public sealed class DependencyIssue
{
    public string Severity { get; set; } = "warn"; // error | warn
    public string Kind { get; set; } = "";         // missing | inactive | order | cycle
    public string Mod { get; set; } = "";
    public string Dependency { get; set; } = "";
    public string Message { get; set; } = "";
}

public sealed class LoadOrderEntry
{
    /// <summary>mod / disabled / comment / blank</summary>
    public string Kind { get; set; } = "blank";
    public string Raw { get; set; } = "";
    public string Name { get; set; } = "";
    public string Annotation { get; set; } = "";

    public bool IsModLike => Kind is "mod" or "disabled";
    public bool IsEnabled => Kind == "mod";

    public LoadOrderEntry Clone() => new()
    {
        Kind = Kind, Raw = Raw, Name = Name, Annotation = Annotation,
    };
}

public sealed class ProfileInfo
{
    public string Name { get; set; } = "";
    public List<string> Mods { get; set; } = new();
    public string Created { get; set; } = "";
    public int Count => Mods.Count;
}

public sealed class BackupInfo
{
    public string Id { get; set; } = "";
    public string Type { get; set; } = "";
    public string Created { get; set; } = "";
    public long SizeBytes { get; set; }
    public int ModCount { get; set; }
    public List<string> Mods { get; set; } = new();
}

public sealed class DmfState
{
    public bool GameDirValid { get; set; }
    public bool Installed { get; set; }
    public List<string> Missing { get; set; } = new();
    public bool AutopatchOff { get; set; }
    public string PayloadVersion { get; set; } = "";
    public bool PayloadAvailable { get; set; }
}

public sealed class LogLine
{
    public int N { get; set; }
    public string Level { get; set; } = "info";
    public string Text { get; set; } = "";
}

public sealed class GameProcessInfo
{
    public bool Running { get; set; }
    public int? LaunchedPid { get; set; }
    public int? LastExitCode { get; set; }
    public bool LikelyCrash { get; set; }
    public int? ProcessCount { get; set; }
}

public sealed class WorkspacePaths
{
    public string DataDir { get; }
    public string ConfigFile => Path.Combine(DataDir, "config.json");
    public string NotesFile => Path.Combine(DataDir, "mod_notes.json");
    public string LegacyNotesFile => Path.Combine(DataDir, "notes.json");
    public string ProfilesDir => Path.Combine(DataDir, "profiles");
    public string BackupsDir => Path.Combine(DataDir, "backups");
    public string ExportsDir => Path.Combine(DataDir, "exports");
    public string DmfBackupDir => Path.Combine(DataDir, "dmf_backups");

    public WorkspacePaths(string dataDir)
    {
        DataDir = Path.GetFullPath(dataDir);
    }
}

public static class Constants
{
    public const string AppName = "哀星启动器";
    public const string Version = "1.0.5";
    public const string Engine = "Tauri 2 + C#/.NET 8";
    public const string AppId = "1361210";
    public const string GameFolderName = "Warhammer 40,000 Darkside";
    public static readonly HashSet<string> SystemMods = new(StringComparer.OrdinalIgnoreCase) { "base", "dmf" };
    public static readonly string[] LaunchArgs = { "-eac-untrusted", "--bundle-dir", "../bundle", "--ini", "settings", "--lua-heap-mb-size", "2048" };
    public static readonly string[] DmfRequiredFiles =
    {
        "binaries/mod_loader",
        "bundle/9ba626afa44a3aa3.patch_999",
        "mods/base/mod_manager.lua",
        "mods/base/function/class.lua",
        "mods/base/function/hook.lua",
        "mods/base/function/require.lua",
        "tools/dtkit-patch.exe",
        "toggle_darktide_mods.bat",
    };
}
