using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dmm.Core;
using Xunit;

namespace Dmm.Core.Tests;

public sealed class WorkspaceTests : IDisposable
{
    private readonly string _root;
    private readonly string _data;
    private readonly string _game;
    private readonly Workspace _ws;

    public WorkspaceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "dmm_tests_" + Guid.NewGuid().ToString("N"));
        _data = Path.Combine(_root, "data");
        _game = Path.Combine(_root, "game");
        Directory.CreateDirectory(Path.Combine(_game, "mods"));
        Directory.CreateDirectory(Path.Combine(_game, "bundle"));
        Directory.CreateDirectory(Path.Combine(_game, "binaries", "plugins"));
        Directory.CreateDirectory(Path.Combine(_game, "tools"));
        File.WriteAllText(Path.Combine(_game, "bundle", "bundle_database.data"), "patch_999");
        Directory.CreateDirectory(Path.Combine(_game, "mods", "Alpha", "localization"));
        File.WriteAllText(Path.Combine(_game, "mods", "Alpha", "Alpha.mod"), "return { version = \"1.2.3\", author = \"Tester\", packages = { \"lib_x\", \"content/units/foo\" } }");
        File.WriteAllText(Path.Combine(_game, "mods", "Alpha", "localization", "Alpha_localization.lua"), "return { mod_name = { [\"zh-cn\"] = \"阿尔法\" }, mod_description = { en = \"Alpha description\" } }");
        Directory.CreateDirectory(Path.Combine(_game, "mods", "A La Mode"));
        File.WriteAllText(Path.Combine(_game, "mods", "A La Mode", "A La Mode.mod"), "return { version = \"0.1\", packages = {} }");
        Directory.CreateDirectory(Path.Combine(_game, "mods", "Beta"));
        File.WriteAllText(Path.Combine(_game, "mods", "Beta", "Beta.mod"), "return { version = \"2.0\", packages = {} }");
        Directory.CreateDirectory(Path.Combine(_game, "mods", "base"));
        Directory.CreateDirectory(Path.Combine(_game, "mods", "dmf"));
        File.WriteAllText(Path.Combine(_game, "mods", "mod_load_order.txt"),
            "-- 测试说明\nAlpha    团队包注释\n--A La Mode\n-- 独立注释\n");
        _ws = new Workspace(_data);
        Assert.True(_ws.SetGameDir(_game));
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_root)) Directory.Delete(_root, true); } catch { }
    }

    [Fact]
    public void Scan_ReadsMetadataNotesAndLongestNames()
    {
        var mods = _ws.ScanMods();
        var alpha = Assert.Single(mods, m => m.Name == "Alpha");
        Assert.True(alpha.Enabled);
        Assert.Equal(1, alpha.Order);
        Assert.Equal("阿尔法", alpha.DisplayName);
        Assert.Equal("Alpha description", alpha.Description);
        Assert.Equal("1.2.3", alpha.Version);
        Assert.Equal("Tester", alpha.Author);
        Assert.Equal("团队包注释", alpha.Note);
        var raw = _ws.RawLoadOrder();
        Assert.Contains("\nAlpha\n", "\n" + raw); // 启用行只有 Mod 名
        Assert.DoesNotContain("Alpha    团队包注释", raw);
        Assert.Contains("\"Alpha\": \"团队包注释\"", File.ReadAllText(Path.Combine(_data, "mod_notes.json"), Encoding.UTF8));
        Assert.Contains("lib_x", alpha.Dependencies);
        Assert.DoesNotContain(alpha.Dependencies, d => d.Contains('/'));
        var spaced = Assert.Single(mods, m => m.Name == "A La Mode");
        Assert.False(spaced.Enabled);
        Assert.DoesNotContain(mods, m => m.Name is "base" or "dmf");
    }

    [Fact]
    public void ScanMods_AndOrderOperations_TreatNamesCaseInsensitively()
    {
        var soloDir = Path.Combine(_game, "mods", "SoloPlay");
        Directory.CreateDirectory(soloDir);
        File.WriteAllText(Path.Combine(soloDir, "SoloPlay.mod"), "return { version = \"1.0\", packages = {} }");
        File.AppendAllText(Path.Combine(_game, "mods", "mod_load_order.txt"), "soloplay\n", new UTF8Encoding(false));

        var mods = _ws.ScanMods();
        var solo = Assert.Single(mods, m => m.Name.Equals("SoloPlay", StringComparison.OrdinalIgnoreCase));
        Assert.False(solo.Missing);
        Assert.True(solo.Enabled);
        Assert.DoesNotContain(mods, m => m.Missing && m.Name.Equals("soloplay", StringComparison.OrdinalIgnoreCase));

        Assert.True(_ws.ToggleModPersistent("SoloPlay"));
        var disabled = _ws.ReadLoadOrder().Where(e => e.IsModLike && e.Name.Equals("soloplay", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Single(disabled);
        Assert.Equal("disabled", disabled[0].Kind);

        Assert.True(_ws.ToggleModPersistent("SoloPlay"));
        _ws.SetLoadOrder(new List<string> { "SoloPlay" });
        var enabled = _ws.ReadLoadOrder().Where(e => e.IsModLike && e.Name.Equals("soloplay", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Single(enabled);
        Assert.Equal("mod", enabled[0].Kind);
    }

    [Fact]
    public void SetLoadOrder_PreservesCommentsDisabledAndAnnotations()
    {
        _ws.SetLoadOrder(new List<string> { "Beta", "Alpha" });
        var raw = _ws.RawLoadOrder();
        Assert.Contains("-- 测试说明", raw);
        Assert.Contains("-- 独立注释", raw);
        Assert.Contains("--A La Mode", raw);
        Assert.Contains("\nAlpha\n", "\n" + raw);
        Assert.DoesNotContain("Alpha    团队包注释", raw);
        Assert.Equal("团队包注释", _ws.ScanMods().Single(m => m.Name == "Alpha").Note);
        var enabled = Workspace.EnabledNames(_ws.ReadLoadOrder());
        Assert.Equal(new[] { "Beta", "Alpha" }, enabled);
    }

    [Fact]
    public void SetLoadOrder_CanonicalizesEnabledOrder()
    {
        _ws.SetLoadOrder(new List<string> { "Alpha", "A La Mode" });
        var enabled = Workspace.EnabledNames(_ws.ReadLoadOrder());
        Assert.Equal(new[] { "Alpha", "A La Mode" }, enabled);
        Assert.DoesNotContain("--Alpha", _ws.RawLoadOrder());
    }

    [Fact]
    public void Profiles_RoundTrip()
    {
        _ws.SetLoadOrder(new List<string> { "Beta" });
        var p = _ws.SaveProfile("打宝流");
        Assert.Equal(1, p.Count);
        _ws.SetLoadOrder(new List<string> { "Alpha" });
        var loaded = Assert.Single(_ws.GetProfiles());
        _ws.SetLoadOrder(loaded.Mods);
        Assert.Equal(new[] { "Beta" }, Workspace.EnabledNames(_ws.ReadLoadOrder()));
        Assert.True(_ws.DeleteProfile("打宝流"));
        Assert.Empty(_ws.GetProfiles());
    }

    [Fact]
    public void Backup_RestoreBringsBackRemovedMods()
    {
        _ws.SetLoadOrder(new List<string> { "Alpha" });
        var backup = _ws.CreateBackup("manual", "test");
        Assert.Equal(3, backup.ModCount);
        Directory.Delete(Path.Combine(_game, "mods", "Alpha"), true);
        Assert.DoesNotContain(_ws.ScanMods(), m => m.Name == "Alpha" && !m.Missing);
        var result = _ws.RestoreBackup(backup.Id);
        var json = JsonDefaults.ToJson(result);
        Assert.Contains("\"ok\": true", json);
        Assert.True(Directory.Exists(Path.Combine(_game, "mods", "Alpha")));
        Assert.Equal(new[] { "Alpha" }, Workspace.EnabledNames(_ws.ReadLoadOrder()));
    }

    [Fact]
    public void Dmf_DetectsAndInstallsFromPayload()
    {
        var payload = Path.Combine(_root, "payload");
        foreach (var rel in Constants.DmfRequiredFiles)
        {
            var path = Path.Combine(payload, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, rel.EndsWith(".exe") || rel.EndsWith(".dll") ? "placeholder" : "-- placeholder");
        }
        File.WriteAllText(Path.Combine(payload, "VERSION.txt"), "Darktide Mod Loader 19");
        Directory.CreateDirectory(Path.Combine(payload, "mods"));
        File.WriteAllText(Path.Combine(payload, "mods", "mod_load_order.txt"), "-- package default\n");
        _ws.PayloadDir = payload;
        Assert.False(_ws.GetDmfState().Installed);
        var res = _ws.InstallDmf();
        Assert.Contains("\"ok\": true", JsonDefaults.ToJson(res));
        var state = _ws.GetDmfState();
        Assert.True(state.Installed);
        Assert.Equal("Darktide Mod Loader 19", state.PayloadVersion);
        Assert.True(File.Exists(Path.Combine(_game, "binaries", "mod_loader")));
        Assert.True(File.Exists(Path.Combine(_game, "bundle", "9ba626afa44a3aa3.patch_999")));
        Assert.True(File.Exists(Path.Combine(_game, "toggle_darktide_mods.bat")));
        Assert.True(File.Exists(Path.Combine(_game, "mods", "base", "mod_manager.lua")));
        Assert.False(Directory.Exists(Path.Combine(_game, "mods", "dmf")));
        Assert.Contains("Alpha", _ws.RawLoadOrder());
    }

    [Fact]
    public void Dmf_UninstallRemovesAllComponentsAndPatchFilesButKeepsUserMods()
    {
        var payload = Path.Combine(_root, "payload-uninstall");
        foreach (var rel in Constants.DmfRequiredFiles)
        {
            var path = Path.Combine(payload, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, rel.EndsWith(".exe") || rel.EndsWith(".dll") ? "placeholder" : "-- placeholder");
        }
        File.WriteAllText(Path.Combine(payload, "VERSION.txt"), "Darktide Mod Loader 19");
        _ws.PayloadDir = payload;
        var db = Path.Combine(_game, "bundle", "bundle_database.data");
        File.WriteAllText(db, "vanilla database", Encoding.ASCII);
        Assert.Contains("\"ok\": true", JsonDefaults.ToJson(_ws.InstallDmf()));
        Directory.CreateDirectory(Path.Combine(_game, "mods", "dmf"));
        File.WriteAllText(Path.Combine(_game, "mods", "dmf", "extra_settings.dat"), "user dmf data");
        File.WriteAllText(Path.Combine(_game, "bundle", "9ba626afa44a3aa3.patch_999"), "leftover patch");

        var result = JsonDefaults.ToJson(_ws.UninstallDmf());
        Assert.Contains("\"ok\": true", result);
        Assert.False(Directory.Exists(Path.Combine(_game, "mods", "dmf")));
        Assert.False(Directory.Exists(Path.Combine(_game, "mods", "base")));
        Assert.False(File.Exists(Path.Combine(_game, "tools", "dtkit-patch.exe")));
        Assert.False(File.Exists(Path.Combine(_game, "binaries", "mod_loader")));
        Assert.False(File.Exists(Path.Combine(_game, "toggle_darktide_mods.bat")));
        Assert.False(File.Exists(Path.Combine(_game, "binaries", "plugins", "_dt_mod_autopatch.dll")));
        Assert.False(File.Exists(Path.Combine(_game, "bundle", "9ba626afa44a3aa3.patch_999")));
        Assert.Equal("vanilla database", File.ReadAllText(db));
        Assert.True(Directory.Exists(Path.Combine(_game, "mods", "Alpha")));
        Assert.False(_ws.GetDmfState().Installed);
    }

    [Fact]
    public void Import_ModsOnlyKeepsExistingOrderAndAddsNewModDisabled()
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            var e = zip.CreateEntry("mods/Gamma/Gamma.mod");
            using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write("return { version = \"3.0\", packages = {} }");
            var l = zip.CreateEntry("mods/mod_load_order.txt");
            using (var w = new StreamWriter(l.Open(), new UTF8Encoding(false))) w.Write("Gamma\n");
        }
        var res = _ws.ImportArchive("pack.zip", ms.ToArray(), "mods_only");
        Assert.Contains("\"ok\": true", JsonDefaults.ToJson(res));
        Assert.True(Directory.Exists(Path.Combine(_game, "mods", "Gamma")));
        var raw = _ws.RawLoadOrder();
        Assert.Contains("--Gamma", raw);
        Assert.Equal(new[] { "Alpha" }, Workspace.EnabledNames(_ws.ReadLoadOrder()));
    }

    [Fact]
    public void Export_CreatesReimportableZip()
    {
        _ws.SetLoadOrder(new List<string> { "Alpha" });
        var res = _ws.ExportPack("enabled");
        var json = JsonDefaults.ToJson(res);
        Assert.Contains("\"ok\": true", json);
        var file = Directory.EnumerateFiles(_ws.Paths.ExportsDir, "DMM_enabled_*.zip").Single();
        using var zip = ZipFile.OpenRead(file);
        Assert.Contains(zip.Entries, e => e.FullName.Contains("Alpha/Alpha.mod"));
        Assert.Contains(zip.Entries, e => e.FullName == "mod_load_order.txt");
        Assert.Contains(zip.Entries, e => e.FullName == "mod_notes.json");
        using (var orderReader = new StreamReader(zip.GetEntry("mod_load_order.txt")!.Open(), Encoding.UTF8))
        {
            var exportedOrder = orderReader.ReadToEnd();
            Assert.Contains("Alpha", exportedOrder);
            Assert.DoesNotContain("Alpha    团队包注释", exportedOrder);
        }
        using (var notesReader = new StreamReader(zip.GetEntry("mod_notes.json")!.Open(), Encoding.UTF8))
            Assert.Contains("团队包注释", notesReader.ReadToEnd());
    }

    [Fact]
    public void ExportAll_PreservesLoadOrderStatesAndRoundTripsThroughReplaceImport()
    {
        foreach (var n in new[] { "true_level", "teammate_tracker", "Zeta" })
        {
            var dir = Path.Combine(_game, "mods", n);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, n + ".mod"), "return { version = \"1.0\", packages = {} }");
        }
        File.WriteAllText(Path.Combine(_game, "mods", "mod_load_order.txt"),
            "true_level\nteammate_tracker\n--A La Mode\n--Beta\nAlpha\n");

        var res = JsonDefaults.ToJson(_ws.ExportPack("all"));
        Assert.Contains("\"ok\": true", res);
        var file = Directory.EnumerateFiles(_ws.Paths.ExportsDir, "DMM_all_*.zip").Single();
        string exportedOrder;
        using (var zip = ZipFile.OpenRead(file))
        using (var reader = new StreamReader(zip.GetEntry("mod_load_order.txt")!.Open(), Encoding.UTF8))
            exportedOrder = reader.ReadToEnd();
        Assert.True(exportedOrder.IndexOf("true_level", StringComparison.Ordinal) < exportedOrder.IndexOf("teammate_tracker", StringComparison.Ordinal));
        Assert.Contains("--A La Mode", exportedOrder);
        Assert.Contains("--Beta", exportedOrder);
        Assert.Contains("--Zeta", exportedOrder); // 未写入清单的已安装 Mod 在导出时补为停用行

        var game2 = Path.Combine(_root, "game2");
        var data2 = Path.Combine(_root, "data2");
        Directory.CreateDirectory(Path.Combine(game2, "mods"));
        Directory.CreateDirectory(Path.Combine(game2, "bundle"));
        Directory.CreateDirectory(Path.Combine(game2, "binaries", "plugins"));
        Directory.CreateDirectory(Path.Combine(game2, "tools"));
        File.WriteAllText(Path.Combine(game2, "bundle", "bundle_database.data"), "patch_999");
        var ws2 = new Workspace(data2);
        Assert.True(ws2.SetGameDir(game2));
        var imported = JsonDefaults.ToJson(ws2.ImportArchive(Path.GetFileName(file), File.ReadAllBytes(file), "auto", listMode: "replace", folderMode: "replace"));
        Assert.Contains("\"ok\": true", imported);
        var restored = ws2.ReadLoadOrder().Where(e => e.IsModLike).ToList();
        Assert.Equal(new[] { "true_level", "teammate_tracker", "A La Mode", "Beta", "Alpha", "Zeta" }, restored.Select(e => e.Name).ToArray());
        Assert.True(restored.Single(e => e.Name == "true_level").IsEnabled);
        Assert.True(restored.Single(e => e.Name == "Alpha").IsEnabled);
        Assert.False(restored.Single(e => e.Name == "A La Mode").IsEnabled);
        Assert.False(restored.Single(e => e.Name == "Beta").IsEnabled);
        Assert.False(restored.Single(e => e.Name == "Zeta").IsEnabled);
    }

    [Fact]
    public void Import_MergeList_KeepsLocalOrderAndOnlyAppendsNewPackMods()
    {
        foreach (var n in new[] { "true_level", "teammate_tracker" })
        {
            var dir = Path.Combine(_game, "mods", n);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, n + ".mod"), "return { version = \"1.0\", packages = {} }");
        }
        // 合并清单只追加本地没有的新 Mod，不自动重排或“修复”本地已有模组的顺序；顺序问题交给依赖检查提示用户手动处理。
        File.WriteAllText(Path.Combine(_game, "mods", "mod_load_order.txt"), "teammate_tracker\ntrue_level\nAlpha\n");
        var zip = MakePackZip(new[] { "true_level", "teammate_tracker", "Delta" }, "true_level\nteammate_tracker\nDelta\n");
        var res = JsonDefaults.ToJson(_ws.ImportArchive("pack.zip", zip, "auto", listMode: "merge", folderMode: "keep"));
        Assert.Contains("\"ok\": true", res);
        var names = _ws.ReadLoadOrder().Where(e => e.IsModLike).Select(e => e.Name).ToList();
        Assert.Equal(new[] { "teammate_tracker", "true_level", "Alpha", "Delta" }, names.ToArray());
        Assert.True(_ws.ReadLoadOrder().Single(e => e.Name == "true_level").IsEnabled);
        Assert.True(_ws.ReadLoadOrder().Single(e => e.Name == "Alpha").IsEnabled);
        Assert.True(_ws.ReadLoadOrder().Single(e => e.Name == "Delta").IsEnabled);
    }

    private void WriteTestMod(string name, string infoJson)
    {
        var dir = Path.Combine(_game, "mods", name);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, name + ".mod"), "return { version = \"1.0\", packages = {} }");
        File.WriteAllText(Path.Combine(dir, "info.json"), infoJson);
    }

    [Fact]
    public void CheckDependencies_ReportsMissingInactiveOrderAndCycle()
    {
        WriteTestMod("NeedMissing", "{\"dependencies\":{\"required\":[\"NotInstalled\"]}}");
        WriteTestMod("NeedInactive", "{\"dependencies\":{\"required\":[\"Beta\"]}}");
        WriteTestMod("BeforeAlpha", "{\"dependencies\":{\"self_after\":[\"Alpha\"]}}");
        WriteTestMod("CycleA", "{\"dependencies\":{\"self_after\":[\"CycleB\"]}}");
        WriteTestMod("CycleB", "{\"dependencies\":{\"self_after\":[\"CycleA\"]}}");
        _ws.SetLoadOrder(new List<string> { "NeedMissing", "NeedInactive", "BeforeAlpha", "Alpha", "CycleA", "CycleB" });
        var json = JsonDefaults.ToJson(_ws.CheckDependencies());
        Assert.Contains("\"ok\": false", json);
        Assert.Contains("missing", json);
        Assert.Contains("NotInstalled", json);
        Assert.Contains("inactive", json);
        Assert.Contains("order", json);
        Assert.Contains("cycle", json);
        Assert.Contains("循环依赖", json);
        using var doc = JsonDocument.Parse(json);
        Assert.True(doc.RootElement.GetProperty("errors").GetInt32() >= 2);
        Assert.True(doc.RootElement.GetProperty("warnings").GetInt32() >= 2);
    }

    [Fact]
    public void PreviewProfile_ComputesEnableDisableAndReorderDiff()
    {
        _ws.SetLoadOrder(new List<string> { "Alpha", "Beta" });
        _ws.SaveProfile("目标预设");
        _ws.SetLoadOrder(new List<string> { "Beta" });
        var json = JsonDefaults.ToJson(_ws.PreviewProfile("目标预设"));
        Assert.Contains("\"ok\": true", json);
        Assert.Contains("\"hasChanges\": true", json);
        Assert.Contains("Alpha", json);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal("目标预设", root.GetProperty("profile").GetString());
        Assert.Equal(new[] { "Alpha" }, root.GetProperty("added").EnumerateArray().Select(x => x.GetString()).ToArray());
        Assert.Empty(root.GetProperty("removed").EnumerateArray());
        Assert.Equal(2, root.GetProperty("targetCount").GetInt32());
    }

    [Fact]
    public void ExportDiagnostics_CreatesZipWithReports()
    {
        var res = _ws.ExportDiagnostics();
        var json = JsonDefaults.ToJson(res);
        Assert.Contains("\"ok\": true", json);
        var file = Directory.EnumerateFiles(_ws.Paths.ExportsDir, "DMM_diagnostics_*.zip").Single();
        using var zip = ZipFile.OpenRead(file);
        Assert.Contains(zip.Entries, e => e.FullName == "status.json");
        Assert.Contains(zip.Entries, e => e.FullName == "mods.json");
        Assert.Contains(zip.Entries, e => e.FullName == "diagnostics.json");
        Assert.Contains(zip.Entries, e => e.FullName == "system.txt");
    }

    [Fact]
    public void ShaderStatus_DetectsBuilderAndSupportsDryRun()
    {
        var shaderDir = Path.Combine(_game, "shader_cache");
        Directory.CreateDirectory(shaderDir);
        var status0 = JsonDefaults.ToJson(_ws.GetShaderStatus());
        Assert.Contains("\"ready\": false", status0);
        File.WriteAllText(Path.Combine(shaderDir, "darktide_shader_cache_builder.exe"), "placeholder");
        File.WriteAllText(Path.Combine(shaderDir, "bundled_shader_cache.hans"), "placeholder");
        var status1 = JsonDefaults.ToJson(_ws.GetShaderStatus());
        Assert.Contains("\"ready\": true", status1);
        var res = JsonDefaults.ToJson(_ws.BuildShaderCache(dryRun: true));
        Assert.Contains("\"ok\": true", res);
        Assert.Contains("dry_run", res);
    }

    [Fact]
    public void SetModNote_StoresSeparatelyAndOnlyDisabledLinesCarryInlineNotes()
    {
        var json = JsonDefaults.ToJson(_ws.SetModNote("Alpha", "新备注"));
        Assert.Contains("\"ok\": true", json);
        var alpha = _ws.ScanMods().Single(m => m.Name == "Alpha");
        Assert.True(alpha.Enabled);
        Assert.Equal("新备注", alpha.Note);
        var raw = _ws.RawLoadOrder();
        Assert.Contains("\nAlpha\n", "\n" + raw);
        Assert.DoesNotContain("Alpha    新备注", raw);
        Assert.DoesNotContain("团队包注释", raw);
        var notesPath = Path.Combine(_data, "mod_notes.json");
        Assert.Contains("\"Alpha\": \"新备注\"", File.ReadAllText(notesPath, Encoding.UTF8));
        Assert.Contains("-- 独立注释", raw);
        Assert.Contains("--A La Mode", raw);
        // 停用行（--）允许带备注，且保持停用
        _ws.SetModNote("A La Mode", "带空格备注");
        var spaced = _ws.ScanMods().Single(m => m.Name == "A La Mode");
        Assert.False(spaced.Enabled);
        Assert.Equal("带空格备注", spaced.Note);
        Assert.Contains("--A La Mode    带空格备注", _ws.RawLoadOrder());
        // 不在清单中的已安装 Mod：只写备注库，不为了承载备注凭空添加加载清单行
        _ws.SetModNote("Beta", "仅备注");
        var beta = _ws.ScanMods().Single(m => m.Name == "Beta");
        Assert.False(beta.Enabled);
        Assert.Equal("仅备注", beta.Note);
        Assert.DoesNotContain("--Beta", _ws.RawLoadOrder());
        Assert.Contains("\"Beta\": \"仅备注\"", File.ReadAllText(notesPath, Encoding.UTF8));
        // 启用、排序后启用行依然只有 Mod 名，备注从独立备注库继续生效
        _ws.SetLoadOrder(new List<string> { "Beta", "Alpha" });
        var mods = _ws.ScanMods();
        Assert.Equal("仅备注", mods.Single(m => m.Name == "Beta").Note);
        Assert.Equal("新备注", mods.Single(m => m.Name == "Alpha").Note);
        Assert.Equal("带空格备注", mods.Single(m => m.Name == "A La Mode").Note);
        Assert.True(mods.Single(m => m.Name == "Beta").Enabled);
        raw = _ws.RawLoadOrder();
        Assert.Contains("\nBeta\nAlpha\n", "\n" + raw);
        Assert.DoesNotContain("Beta    仅备注", raw);
        Assert.DoesNotContain("Alpha    新备注", raw);
        // 清空备注只更新独立备注库，不动启停状态
        _ws.SetModNote("Alpha", "");
        Assert.Equal("", _ws.ScanMods().Single(m => m.Name == "Alpha").Note);
        Assert.True(_ws.ScanMods().Single(m => m.Name == "Alpha").Enabled);
        Assert.DoesNotContain("\"Alpha\"", File.ReadAllText(notesPath, Encoding.UTF8));
    }

    [Fact]
    public void LegacyPersonalNotes_MigrateIntoStoreAndEnabledLinesStayClean()
    {
        _ws.SetModNote("Alpha", "");
        var legacyPath = Path.Combine(_data, "notes.json");
        var legacy = new Dictionary<string, string> { ["Alpha"] = "旧个人备注", ["Beta"] = "Beta备注", ["Ghost"] = "不存在" };
        File.WriteAllText(legacyPath, JsonDefaults.ToJson(legacy), new UTF8Encoding(false));
        var ws2 = new Workspace(_data);
        var mods = ws2.ScanMods();
        var alpha = mods.Single(m => m.Name == "Alpha");
        Assert.Equal("旧个人备注", alpha.Note);
        Assert.True(alpha.Enabled);
        var beta = mods.Single(m => m.Name == "Beta");
        Assert.Equal("Beta备注", beta.Note);
        Assert.False(beta.Enabled);
        Assert.DoesNotContain(mods, m => m.Name == "Ghost");
        var raw = ws2.RawLoadOrder();
        Assert.Contains("\nAlpha\n", "\n" + raw);
        Assert.DoesNotContain("Alpha    旧个人备注", raw);
        Assert.DoesNotContain("--Beta", raw);
        Assert.Contains("-- 独立注释", raw);
        var notesRaw = File.ReadAllText(Path.Combine(_data, "mod_notes.json"), Encoding.UTF8);
        Assert.Contains("\"Alpha\": \"旧个人备注\"", notesRaw);
        Assert.Contains("\"Beta\": \"Beta备注\"", notesRaw);
        Assert.False(File.Exists(legacyPath));
        Assert.True(File.Exists(legacyPath + ".migrated.bak"));
        // 已有行尾备注不被旧 notes.json 覆盖，旧文件同样归档
        File.WriteAllText(legacyPath, JsonDefaults.ToJson(new Dictionary<string, string> { ["Alpha"] = "不应覆盖" }), new UTF8Encoding(false));
        var ws3 = new Workspace(_data);
        Assert.Equal("旧个人备注", ws3.ScanMods().Single(m => m.Name == "Alpha").Note);
        Assert.False(File.Exists(legacyPath));
    }

    [Fact]
    public void MyMods_AddUpdateDeployRemove_RoundTrip()
    {
        var alphaDir = Path.Combine(_game, "mods", "Alpha");
        var libraryDir = Path.Combine(_data, "my_mods", "Alpha");
        var added = JsonDefaults.ToJson(_ws.AddMyMod("Alpha"));
        Assert.Contains("\"ok\": true", added);
        Assert.True(Directory.Exists(libraryDir));
        Assert.True(File.Exists(Path.Combine(libraryDir, "Alpha.mod")));
        var state0 = JsonDefaults.ToJson(_ws.GetMyModsState());
        Assert.Contains("\"inLib\": true", state0);
        Assert.Contains("\"deployed\": true", state0);
        // 游戏目录里继续开发：新增文件尚未进库；部署库副本会还原到上次已知良好状态并备份当前版本
        var experiment = Path.Combine(alphaDir, "experiment.lua");
        File.WriteAllText(experiment, "return 'wip'");
        var deployed = JsonDefaults.ToJson(_ws.DeployMyMod("Alpha"));
        Assert.Contains("\"ok\": true", deployed);
        Assert.False(File.Exists(experiment));
        Assert.True(Directory.GetFiles(_ws.Paths.BackupsDir, "Alpha.mod", SearchOption.AllDirectories).Any());
        // 更新库副本后，新增文件进入库；再次部署后存在且内容一致
        File.WriteAllText(experiment, "return 'ready'");
        Assert.Contains("\"ok\": true", JsonDefaults.ToJson(_ws.StoreMyMod("Alpha")));
        Assert.Equal("return 'ready'", File.ReadAllText(Path.Combine(libraryDir, "experiment.lua")));
        Assert.Contains("\"ok\": true", JsonDefaults.ToJson(_ws.DeployMyMod("Alpha")));
        Assert.Equal("return 'ready'", File.ReadAllText(experiment));
        // 移出库只删库副本和标记，不动游戏目录
        Assert.Contains("\"ok\": true", JsonDefaults.ToJson(_ws.RemoveMyMod("Alpha")));
        Assert.False(Directory.Exists(libraryDir));
        Assert.True(Directory.Exists(alphaDir));
        Assert.Contains("\"ok\": false", JsonDefaults.ToJson(_ws.StoreMyMod("Alpha")));
    }

    [Fact]
    public void ImportReplace_SyncsMyModsBeforeRemovingGameMods()
    {
        Assert.Contains("\"ok\": true", JsonDefaults.ToJson(_ws.AddMyMod("Alpha")));
        File.WriteAllText(Path.Combine(_game, "mods", "Alpha", "wip.lua"), "wip");
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            var e = zip.CreateEntry("mods/Gamma/Gamma.mod");
            using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write("return { version = \"3.0\", packages = {} }");
            var l = zip.CreateEntry("mods/mod_load_order.txt");
            using (var w = new StreamWriter(l.Open(), new UTF8Encoding(false))) w.Write("Gamma\n");
        }
        var res = JsonDefaults.ToJson(_ws.ImportArchive("pack.zip", ms.ToArray(), "replace"));
        Assert.Contains("\"ok\": true", res);
        Assert.False(Directory.Exists(Path.Combine(_game, "mods", "Alpha")));
        Assert.Equal("wip", File.ReadAllText(Path.Combine(_data, "my_mods", "Alpha", "wip.lua")));
        Assert.True(Directory.Exists(Path.Combine(_game, "mods", "Gamma")));
    }

    [Fact]
    public void Import_MergeList_KeepsLocalStatesAndOnlyAddsMissingPackMods()
    {
        // 启动器：Alpha 启用、A La Mode 停用（清单 --）、Beta 已安装但未启用（无清单行）；
        // 整合包：Alpha 停用、A La Mode 启用、Delta 新 Mod；Beta 不在包里。
        var zip = MakePackZip(new[] { "Alpha", "A La Mode", "Delta" }, "--Alpha\nA La Mode\nDelta\n");
        var res = JsonDefaults.ToJson(_ws.ImportArchive("pack.zip", zip, "auto", listMode: "merge", folderMode: "merge"));
        Assert.Contains("\"ok\": true", res);
        var enabled = Workspace.EnabledNames(_ws.ReadLoadOrder());
        Assert.Contains("Alpha", enabled);       // A：本机启用不被包内停用覆盖
        Assert.DoesNotContain("A La Mode", enabled); // B：本机停用不被包内启用覆盖
        Assert.DoesNotContain("Beta", enabled);  // C：本机已有、停用状态不变
        Assert.Contains("Delta", enabled);       // D：本地没有的新 Mod 从包内追加并启用
        var mods = _ws.ScanMods();
        Assert.True(mods.Single(m => m.Name == "Alpha").Enabled);
        Assert.False(mods.Single(m => m.Name == "A La Mode").Enabled);
        Assert.False(mods.Single(m => m.Name == "Beta").Enabled);
        Assert.True(mods.Single(m => m.Name == "Delta").Enabled);
        Assert.True(Directory.Exists(Path.Combine(_game, "mods", "Beta")));
        Assert.True(Directory.Exists(Path.Combine(_game, "mods", "Delta")));
    }

    [Fact]
    public void RevealFile_RejectsPathsOutsideExportsAndMissingFiles()
    {
        var outside = Path.Combine(_game, "not-an-export.txt");
        File.WriteAllText(outside, "x");
        var res1 = JsonDefaults.ToJson(_ws.RevealFile(outside));
        Assert.Contains("\"ok\": false", res1);
        Assert.Contains("只允许打开导出目录", res1);
        var missing = Path.Combine(_data, "exports", "missing-diagnostics.zip");
        var res2 = JsonDefaults.ToJson(_ws.RevealFile(missing));
        Assert.Contains("\"ok\": false", res2);
        Assert.Contains("文件不存在", res2);
    }

    [Fact]
    public void PerformanceTools_BackupApplyAndRestoreFrameGenerationAndOptimization()
    {
        var configPath = Path.Combine(_game, "launcher", "Launcher.exe.config");
        var appSettings = Path.Combine(_game, "bundle", "application_settings");
        var settingsPath = Path.Combine(appSettings, "settings_common.ini");
        var win32Path = Path.Combine(appSettings, "win32_settings.ini");
        Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);
        Directory.CreateDirectory(appSettings);
        var originalConfig = "<?xml version=\"1.0\"?>\r\n<configuration>\r\n  <applicationSettings>\r\n    <setting name=\"ExeArgs\" serializeAs=\"String\">\r\n      <value>--bundle-dir ../bundle --ini settings</value>\r\n    </setting>\r\n  </applicationSettings>\r\n</configuration>\r\n";
        var originalSettings = "feedback_streamer_settings = {\r\n\tfeedback_buffer_size = 4\r\n\tmax_age_out_tiles_per_frame = 64\r\n\tmax_streaming_tiles_per_frame = 64\r\n\tmax_texture_pool_size = 1024\r\n\tmax_write_feedback_threshold = 0.009\r\n\tmin_write_feedback_threshold = 0.005\r\n\tstaging_buffer_size = 4\r\n\tthreaded_streamer = true\r\n\ttile_age_out_time_ms = 5000\r\n\ttile_staging_buffer_size = 4\r\n}\r\n\r\nstreaming_buffer_size = 32\r\nstreaming_max_open_streams = 50\r\nstreaming_texture_pool_size = 400\r\nsurface_properties = \"application_settings/global\"\r\ntexture_streamer_settings = {\r\n\tstreaming_buffer_size = 64\r\n\tstreaming_texture_pool_size = 512\r\n}\r\n";
        var originalWin32 = "video_settings = {\r\n\t\tfullscreen = false\r\n}\r\nstreaming_texture_pool_size = 512\r\n";
        File.WriteAllText(configPath, originalConfig, new UTF8Encoding(false));
        File.WriteAllText(settingsPath, originalSettings, new UTF8Encoding(false));
        File.WriteAllText(win32Path, originalWin32, new UTF8Encoding(false));
        var frameDll = Path.Combine(_game, "binaries", "dbghelp.dll");
        var originalDll = Encoding.ASCII.GetBytes("ORIGINAL-DBGHELP");
        var patchedDll = Encoding.ASCII.GetBytes("PATCHED-DBGHELP");
        File.WriteAllBytes(frameDll, originalDll);
        var sourceDll = Path.Combine(_root, "bundled-dbghelp.dll");
        File.WriteAllBytes(sourceDll, patchedDll);
        _ws.DbgHelpSourceOverride = sourceDll;

        var initial = JsonDefaults.ToJson(_ws.GetPerformanceToolsState());
        Assert.Contains("\"sourceAvailable\": true", initial);
        Assert.Contains("\"installed\": false", initial);
        var frameApply = JsonDefaults.ToJson(_ws.ApplyFrameGenerationUnlock());
        Assert.Contains("\"ok\": true", frameApply);
        Assert.Equal(patchedDll, File.ReadAllBytes(frameDll));
        var afterFrame = JsonDefaults.ToJson(_ws.GetPerformanceToolsState());
        Assert.Contains("\"installed\": true", afterFrame);
        Assert.Contains("\"backupAvailable\": true", afterFrame);
        var frameRestore = JsonDefaults.ToJson(_ws.RestoreFrameGenerationUnlock());
        Assert.Contains("\"ok\": true", frameRestore);
        Assert.Equal(originalDll, File.ReadAllBytes(frameDll));

        var optApply = JsonDefaults.ToJson(_ws.ApplyOptimizationTweaks());
        Assert.Contains("\"ok\": true", optApply);
        var newConfig = File.ReadAllText(configPath, Encoding.UTF8);
        Assert.Contains("--bundle-dir ../bundle --ini settings --lua-heap-mb-size 2048", newConfig);
        var newSettings = File.ReadAllText(settingsPath, Encoding.UTF8);
        Assert.Contains("\tmax_age_out_tiles_per_frame = 16\r\n", newSettings);
        Assert.Contains("\tmax_streaming_tiles_per_frame = 16\r\n", newSettings);
        Assert.Contains("\ttile_staging_buffer_size = 128\r\n", newSettings);
        Assert.Contains("streaming_max_open_streams = 32\r\n", newSettings);
        Assert.DoesNotContain("streaming_texture_pool_size = 400", newSettings);
        Assert.DoesNotContain("streaming_texture_pool_size = 512", newSettings);
        Assert.Contains("streaming_texture_pool_size = 1024\r\n", newSettings);
        Assert.Contains("\tstreaming_texture_pool_size = 1024\r\n", newSettings);
        var newWin32 = File.ReadAllText(win32Path, Encoding.UTF8);
        Assert.Contains("\t\tfullscreen = true\r\n", newWin32);
        Assert.Contains("streaming_texture_pool_size = 1024\r\n", newWin32);
        var afterOpt = JsonDefaults.ToJson(_ws.GetPerformanceToolsState());
        Assert.Contains("\"applied\": true", afterOpt);
        Assert.Contains("\"backupAvailable\": true", afterOpt);
        var optRestore = JsonDefaults.ToJson(_ws.RestoreOptimizationTweaks());
        Assert.Contains("\"ok\": true", optRestore);
        Assert.Equal(originalConfig, File.ReadAllText(configPath, Encoding.UTF8));
        Assert.Equal(originalSettings, File.ReadAllText(settingsPath, Encoding.UTF8));
        Assert.Equal(originalWin32, File.ReadAllText(win32Path, Encoding.UTF8));
    }

    [Fact]
    public void StorageCleanup_RemovesExpiredBackupsAndDownloadsButKeepsRecent()
    {
        var backups = Path.Combine(_data, "backups");
        var oldBackup = Path.Combine(backups, "snapshot_20250101_000000_000");
        var newBackup = Path.Combine(backups, "snapshot_20261231_000000_000");
        Directory.CreateDirectory(oldBackup); File.WriteAllText(Path.Combine(oldBackup, "a.txt"), "old");
        Directory.CreateDirectory(newBackup); File.WriteAllText(Path.Combine(newBackup, "a.txt"), "new");
        Directory.SetLastWriteTimeUtc(oldBackup, DateTime.UtcNow.AddDays(-100));
        Directory.SetLastWriteTimeUtc(Path.Combine(oldBackup, "a.txt"), DateTime.UtcNow.AddDays(-100));
        var downloads = Path.Combine(_data, "downloads");
        Directory.CreateDirectory(downloads);
        var oldZip = Path.Combine(downloads, "old.zip"); var newZip = Path.Combine(downloads, "recent.zip"); var part = Path.Combine(downloads, "active.part");
        File.WriteAllText(oldZip, "old"); File.WriteAllText(newZip, "new"); File.WriteAllText(part, "part");
        File.SetLastWriteTimeUtc(oldZip, DateTime.UtcNow.AddDays(-100));
        File.SetLastWriteTimeUtc(newZip, DateTime.UtcNow.AddHours(-1));
        File.SetLastWriteTimeUtc(part, DateTime.UtcNow.AddDays(-100));
        _ws.SetCleanupSettings(true, 7, 30, 14, 10, 2048);
        var res = JsonDefaults.ToJson(_ws.RunStorageCleanup(true, true, false, false));
        Assert.Contains("\"ok\": true", res);
        Assert.False(Directory.Exists(oldBackup));
        Assert.True(Directory.Exists(newBackup));
        Assert.False(File.Exists(oldZip));
        Assert.True(File.Exists(newZip));
        Assert.True(File.Exists(part));
        Assert.Contains("\"backupsDeleted\": 1", res);
        Assert.Contains("\"cacheDeleted\": 1", res);
        Assert.Contains("\"backupDir\"", res);
    }

    [Fact]
    public void StorageCleanup_EnforcesMaxPerTypeAndManualAggressiveCacheClear()
    {
        var backups = Path.Combine(_data, "backups");
        for (var i = 0; i < 3; i++)
        {
            var dir = Path.Combine(backups, $"snapshot_2026120{i}_000000_000");
            Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "a.txt"), "x");
            Directory.SetLastWriteTimeUtc(dir, DateTime.UtcNow.AddDays(-i));
        }
        var downloads = Path.Combine(_data, "downloads");
        Directory.CreateDirectory(downloads);
        var zip = Path.Combine(downloads, "cached.zip"); File.WriteAllText(zip, "cache");
        File.SetLastWriteTimeUtc(zip, DateTime.UtcNow.AddHours(-2));
        _ws.SetCleanupSettings(false, 7, 30, 14, 1, 2048);
        var backupOnly = JsonDefaults.ToJson(_ws.RunStorageCleanup(true, false));
        Assert.Contains("\"backupsDeleted\": 2", backupOnly);
        Assert.True(File.Exists(zip));
        var cacheOnly = JsonDefaults.ToJson(_ws.RunStorageCleanup(false, true, true, false));
        Assert.Contains("\"cacheDeleted\": 1", cacheOnly);
        Assert.False(File.Exists(zip));
    }

    [Fact]
    public void LaunchOfficialLauncher_WithoutLauncherExecutable_ReturnsClearError()
    {
        var res = JsonDefaults.ToJson(_ws.LaunchOfficialLauncher());
        Assert.Contains("\"ok\": false", res);
        Assert.Contains("launcher\\\\Launcher.exe", res);
    }

    private static byte[] MakePackZip(string[] modNames, string? order)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            foreach (var n in modNames)
            {
                var e = zip.CreateEntry($"mods/{n}/{n}.mod");
                using var w = new StreamWriter(e.Open(), new UTF8Encoding(false));
                w.Write("return { version = \"9.0\", packages = {} }");
            }
            if (order != null)
            {
                var l = zip.CreateEntry("mods/mod_load_order.txt");
                using var w = new StreamWriter(l.Open(), new UTF8Encoding(false));
                w.Write(order);
            }
        }
        return ms.ToArray();
    }

    [Fact]
    public void Import_IndependentModes_ReplaceListKeepFolders()
    {
        var zip = MakePackZip(new[] { "Gamma" }, "Beta\nGamma\n");
        var res = JsonDefaults.ToJson(_ws.ImportArchive("pack.zip", zip, "auto", listMode: "replace", folderMode: "keep"));
        Assert.Contains("\"ok\": true", res);
        Assert.Contains("\"listMode\": \"replace\"", res);
        Assert.Contains("\"folderMode\": \"keep\"", res);
        Assert.Contains("\"folderChanged\": false", res);
        Assert.Contains("\"listChanged\": true", res);
        Assert.Contains("Gamma", res);
        // 清单被包内清单替换；文件夹保持原有
        Assert.DoesNotContain("测试说明", _ws.RawLoadOrder());
        Assert.Equal(new[] { "Beta", "Gamma" }, Workspace.EnabledNames(_ws.ReadLoadOrder()));
        Assert.False(Directory.Exists(Path.Combine(_game, "mods", "Gamma")));
        Assert.True(Directory.Exists(Path.Combine(_game, "mods", "Alpha")));
        Assert.True(Directory.Exists(Path.Combine(_game, "mods", "A La Mode")));
        Assert.True(Directory.Exists(Path.Combine(_game, "mods", "Beta")));
        // 返回 warnings 提醒清单引用但磁盘没有的 Gamma
        Assert.Contains("在 mods 目录中不存在", res);
    }

    [Fact]
    public void Import_IndependentModes_KeepListReplaceFolders()
    {
        var before = _ws.RawLoadOrder();
        var zip = MakePackZip(new[] { "Delta" }, "Delta\n");
        var res = JsonDefaults.ToJson(_ws.ImportArchive("pack.zip", zip, "auto", listMode: "keep", folderMode: "replace"));
        Assert.Contains("\"ok\": true", res);
        Assert.Contains("\"listMode\": \"keep\"", res);
        Assert.Contains("\"folderMode\": \"replace\"", res);
        Assert.Contains("\"folderChanged\": true", res);
        Assert.Contains("\"listChanged\": false", res);
        Assert.Equal(before, _ws.RawLoadOrder()); // 加载清单字节级保持不变
        Assert.Equal(new[] { "Alpha" }, Workspace.EnabledNames(_ws.ReadLoadOrder()));
        Assert.False(Directory.Exists(Path.Combine(_game, "mods", "Alpha")));
        Assert.False(Directory.Exists(Path.Combine(_game, "mods", "Beta")));
        Assert.True(Directory.Exists(Path.Combine(_game, "mods", "Delta")));
        Assert.Contains("Alpha", res); // warnings 提到原清单中的 Alpha 已不存在
    }

    [Fact]
    public void Import_IndependentModes_MergeListKeepFolders()
    {
        var zip = MakePackZip(new[] { "Epsilon", "Beta" }, "Epsilon    新条目备注\n--Beta    包内停用备注\n");
        var res = JsonDefaults.ToJson(_ws.ImportArchive("pack.zip", zip, "auto", listMode: "merge", folderMode: "keep"));
        Assert.Contains("\"ok\": true", res);
        Assert.Contains("\"listMode\": \"merge\"", res);
        Assert.Contains("\"folderMode\": \"keep\"", res);
        Assert.Contains("\"folderChanged\": false", res);
        var raw = _ws.RawLoadOrder();
        Assert.Contains("-- 测试说明", raw); // 原独立注释保留
        Assert.Contains("-- 独立注释", raw);
        Assert.Contains("\nAlpha\n", "\n" + raw); // 启用行不带备注
        Assert.Contains("\nEpsilon\n", "\n" + raw);
        Assert.DoesNotContain("Alpha    团队包注释", raw);
        Assert.DoesNotContain("Epsilon    新条目备注", raw);
        Assert.Contains("--Beta    包内停用备注", raw);
        var mods = _ws.ScanMods();
        Assert.Equal("团队包注释", mods.Single(m => m.Name == "Alpha").Note); // 本地备注保留在独立备注库
        Assert.Equal("新条目备注", mods.Single(m => m.Name == "Epsilon").Note); // 包内启用行备注被导入备注库
        Assert.Equal("包内停用备注", mods.Single(m => m.Name == "Beta").Note);
        var enabled = Workspace.EnabledNames(_ws.ReadLoadOrder());
        Assert.Contains("Epsilon", enabled);
        Assert.DoesNotContain("Beta", enabled);
        Assert.False(Directory.Exists(Path.Combine(_game, "mods", "Epsilon"))); // 文件夹保留原有，不复制 Epsilon
        Assert.True(Directory.Exists(Path.Combine(_game, "mods", "Alpha")));
        Assert.Contains("Epsilon", res); // warnings 提到清单新增的 Epsilon 未安装
    }

    [Fact]
    public async Task LauncherUpdate_CheckAndDownload_ValidatesSchemaShaAndSize()
    {
        var bytes = Encoding.UTF8.GetBytes("fake-mourningstar-installer");
        var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var api = JsonDefaults.ToJson(new
        {
            schemaVersion = 1,
            version = "9.9.9",
            tag = "v9.9.9",
            name = "Mourningstar Launcher v9.9.9",
            channel = "stable",
            platform = "windows",
            architecture = "x64",
            publishedAt = "2027-01-01T00:00:00Z",
            releaseUrl = "https://github.com/ItsDApples/Mourningstar-Launcher/releases/tag/v9.9.9",
            releaseNotes = "Test release notes",
            releaseNotesUrl = "https://example.test/releases",
            generatedAt = "2027-01-01T00:00:00Z",
            download = new
            {
                name = "Mourningstar_v9.9.9_x64-setup.exe",
                size = bytes.Length,
                sha256 = sha,
                directUrl = "https://github.com/ItsDApples/Mourningstar-Launcher/releases/download/v9.9.9/Mourningstar_v9.9.9_x64-setup.exe",
                acceleratedUrl = "https://gh-proxy.com/https://github.com/ItsDApples/Mourningstar-Launcher/releases/download/v9.9.9/Mourningstar_v9.9.9_x64-setup.exe",
            },
        });
        _ws.UpdateHandler = new FakeLauncherUpdateHandler(api, bytes);
        _ws.UpdateCountryCodeOverride = "CN";
        var checkedJson = JsonDefaults.ToJson(_ws.CheckLauncherUpdate());
        Assert.Contains("\"ok\": true", checkedJson);
        Assert.Contains("\"available\": true", checkedJson);
        Assert.Contains("\"latestVersion\": \"9.9.9\"", checkedJson);
        Assert.Contains("\"countryCode\": \"CN\"", checkedJson);
        Assert.Contains("\"useAccelerated\": true", checkedJson);
        Assert.Contains("\"downloadRoute\": \"accelerated\"", checkedJson);
        Assert.Contains("\"hunshUrl\": \"https://gh.api.99988866.xyz/https://github.com/", checkedJson);
        var started = JsonDefaults.ToJson(_ws.StartLauncherUpdateDownload(false));
        Assert.Contains("\"started\": true", started);
        string statusJson = "";
        for (var i = 0; i < 100; i++)
        {
            await Task.Delay(20);
            statusJson = JsonDefaults.ToJson(_ws.GetLauncherUpdateDownloadStatus());
            if (statusJson.Contains("\"running\": false")) break;
        }
        Assert.Contains("\"running\": false", statusJson);
        Assert.Contains("\"ready\": true", statusJson);
        Assert.Contains("\"error\": \"\"", statusJson);
        Assert.Contains("\"sha256\": \"" + sha + "\"", statusJson);
        Assert.True(File.Exists(Path.Combine(_data, "updates", "Mourningstar_v9.9.9_x64-setup.exe")));
    }

    [Fact]
    public async Task LauncherUpdate_DownloadSpeedTestUsesFastestRoute()
    {
        var bytes = Encoding.UTF8.GetBytes("fast-route-installer-payload");
        var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var api = JsonDefaults.ToJson(new
        {
            schemaVersion = 1,
            version = "9.9.9",
            tag = "v9.9.9",
            name = "Mourningstar Launcher v9.9.9",
            channel = "stable",
            platform = "windows",
            architecture = "x64",
            publishedAt = "2027-01-01T00:00:00Z",
            releaseUrl = "https://github.com/ItsDApples/Mourningstar-Launcher/releases/tag/v9.9.9",
            releaseNotes = "Test release notes",
            releaseNotesUrl = "https://example.test/releases",
            generatedAt = "2027-01-01T00:00:00Z",
            download = new
            {
                name = "Mourningstar_v9.9.9_x64-setup.exe",
                size = bytes.Length,
                sha256 = sha,
                directUrl = "https://github.com/ItsDApples/Mourningstar-Launcher/releases/download/v9.9.9/Mourningstar_v9.9.9_x64-setup.exe",
                acceleratedUrl = "https://gh-proxy.com/https://github.com/ItsDApples/Mourningstar-Launcher/releases/download/v9.9.9/Mourningstar_v9.9.9_x64-setup.exe",
            },
        });
        _ws.UpdateHandler = new FakeLauncherUpdateHandler(api, bytes, "/api/v1/stable/latest.json", "gh.api.99988866.xyz", 250);
        _ws.UpdateCountryCodeOverride = "US";
        Assert.Contains("\"ok\": true", JsonDefaults.ToJson(_ws.CheckLauncherUpdate()));
        Assert.Contains("\"started\": true", JsonDefaults.ToJson(_ws.StartLauncherUpdateDownload()));
        string statusJson = "";
        for (var i = 0; i < 200; i++)
        {
            await Task.Delay(20);
            statusJson = JsonDefaults.ToJson(_ws.GetLauncherUpdateDownloadStatus());
            if (statusJson.Contains("\"running\": false")) break;
        }
        Assert.Contains("\"ready\": true", statusJson);
        Assert.Contains("\"lastUrl\": \"https://gh.api.99988866.xyz/https://github.com/", statusJson);
    }

    [Fact]
    public void LauncherUpdate_BetaChannelUsesBetaApiAndHandlesEmptyBeta()
    {
        var bytes = Encoding.UTF8.GetBytes("fake-beta-installer");
        var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var api = JsonDefaults.ToJson(new
        {
            schemaVersion = 1,
            version = "9.9.9-beta.1",
            tag = "v9.9.9-beta.1",
            name = "Mourningstar Launcher v9.9.9-beta.1",
            channel = "beta",
            platform = "windows",
            architecture = "x64",
            publishedAt = "2027-01-01T00:00:00Z",
            releaseUrl = "https://github.com/ItsDApples/Mourningstar-Launcher/releases/tag/v9.9.9-beta.1",
            releaseNotes = "Beta release notes",
            releaseNotesUrl = "https://github.com/ItsDApples/Mourningstar-Launcher/releases/tag/v9.9.9-beta.1",
            generatedAt = "2027-01-01T00:00:00Z",
            download = new
            {
                name = "Mourningstar_v9.9.9-beta.1_x64-setup.exe",
                size = bytes.Length,
                sha256 = sha,
                directUrl = "https://github.com/ItsDApples/Mourningstar-Launcher/releases/download/v9.9.9-beta.1/Mourningstar_v9.9.9-beta.1_x64-setup.exe",
                acceleratedUrl = "https://gh-proxy.com/https://github.com/ItsDApples/Mourningstar-Launcher/releases/download/v9.9.9-beta.1/Mourningstar_v9.9.9-beta.1_x64-setup.exe",
            },
        });
        _ws.UpdateHandler = new FakeLauncherUpdateHandler(api, bytes, "/api/v1/beta/latest.json");
        _ws.UpdateCountryCodeOverride = "US";
        var checkedJson = JsonDefaults.ToJson(_ws.CheckLauncherUpdate("beta"));
        Assert.Contains("\"ok\": true", checkedJson);
        Assert.Contains("\"available\": true", checkedJson);
        Assert.Contains("\"channel\": \"beta\"", checkedJson);
        Assert.Contains("\"latestVersion\": \"9.9.9-beta.1\"", checkedJson);

        Assert.Contains("\"ok\": true", JsonDefaults.ToJson(_ws.SetLauncherUpdateChannel("beta")));
        Assert.Equal("beta", _ws.LauncherUpdateChannel);
        Assert.Contains("\"ok\": false", JsonDefaults.ToJson(_ws.SetLauncherUpdateChannel("nightly")));

        var empty = "{\"schemaVersion\":1,\"channel\":\"beta\",\"generatedAt\":\"2027-01-01T00:00:00Z\",\"latest\":null}";
        _ws.UpdateHandler = new FakeLauncherUpdateHandler(empty, bytes, "/api/v1/beta/latest.json");
        var emptyJson = JsonDefaults.ToJson(_ws.CheckLauncherUpdate());
        Assert.Contains("\"ok\": true", emptyJson);
        Assert.Contains("\"available\": false", emptyJson);
        Assert.Contains("\"latestVersion\": \"\"", emptyJson);
        Assert.Contains("\"channel\": \"beta\"", emptyJson);
    }

    [Fact]
    public void LauncherUpdate_VersionComparisonTreatsPrereleaseAsOlderThanStable()
    {
        var method = typeof(Workspace).GetMethod("CompareLauncherVersions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        Assert.NotNull(method);
        int Compare(string a, string b) => (int)method!.Invoke(null, new object?[] { a, b })!;

        Assert.True(Compare("1.0.4", "1.0.4-a") > 0);
        Assert.True(Compare("1.0.4-a", "1.0.4") < 0);
        Assert.Equal(0, Compare("1.0.4", "1.0.4"));
        Assert.True(Compare("1.0.4-beta.2", "1.0.4-beta.1") > 0);
        Assert.True(Compare("1.0.4-alpha.2", "1.0.4-beta.1") < 0);
        Assert.True(Compare("1.0.4-rc.1", "1.0.4-beta.9") > 0);
        Assert.True(Compare("1.0.5-beta.1", "1.0.4") > 0);
        Assert.True(Compare("1.0.4-beta.1", "1.0.4") < 0);
        Assert.True(Compare("1.0.4-hotfix", "1.0.4-a") > 0);
    }

    private sealed class FakeLauncherUpdateHandler : HttpMessageHandler
    {
        private readonly string _api;
        private readonly byte[] _bytes;
        private readonly string _apiPath;
        private readonly string _fastHost;
        private readonly int _slowDelayMs;
        public FakeLauncherUpdateHandler(string api, byte[] bytes, string apiPath = "/api/v1/stable/latest.json", string fastHost = "", int slowDelayMs = 0)
        {
            _api = api; _bytes = bytes; _apiPath = apiPath; _fastHost = fastHost; _slowDelayMs = slowDelayMs;
        }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            if (url.EndsWith(_apiPath, StringComparison.OrdinalIgnoreCase))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(_api, Encoding.UTF8, "application/json") };
            if (_slowDelayMs > 0 && !request.RequestUri.Host.Equals(_fastHost, StringComparison.OrdinalIgnoreCase))
                await Task.Delay(_slowDelayMs, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_bytes) };
        }
    }
}
