// Preview-only mock for the Tauri bridge. Never shipped in the app.
(function () {
  const calls = [];
  window.__PREVIEW_CALLS__ = calls;
  let previewLoggedIn = true;
  window.__PREVIEW_SET_LOGGED_IN__ = (v) => { previewLoggedIn = !!v; };
  const M = (name, displayName, version, author, enabled, order, extra) => Object.assign({
    name, displayName, version, author, note: '', description: '',
    enabled, order, missing: false, dependencies: [],
  }, extra || {});
  const mods = [
    M('NumericUI', '数值界面增强', '3.8.2', 'Krauz', true, 1, { note: '战术界面 · 夜战专用 · 已按习惯调整血条显示', description: '把最需要的信息放在眼前：弹药、生命、冷却与状态一目了然。' }),
    M('Enhanced Weapon Info', '增强武器信息', '2.4.1', 'Ash', true, 2, { description: '为特提恩的行动提供更完整的武器数据面板。\n\n本条目为预览演示数据。' }),
    M('Scoreboard', '战绩面板', '4.1.0', 'kenton', true, 3, {}),
    M('Buff HUD Improvements', '增益栏优化', '1.9.6', 'Vek', true, 4, {}),
    M('Healthbars', '敌人血条', '1.7.2', 'Fightkana', true, 5, { note: '战术界面 · 夜战专用' }),
    M('Spidey Sense', '蜘蛛感应', '1.6.3', 'Lukas', true, 6, {}),
    M('Crosshair HUD', '准星界面', '1.4.8', 'Vex', true, 7, {}),
    M('Hub Hotkeys', '枢纽热键', '1.11.0', 'Mol', true, 8, {}),
    M('Tertium Explorer', '探索特提恩', '0.9.4', 'Nyx', false, null, {}),
    M('Stimms Pickup Icon', '药剂拾取图标', '1.2.0', 'Krauz', false, null, {}),
    M('ChatBlock', '聊天时格挡', '1.5.1', 'Wobin', false, null, {}),
    M('Ration Pack Pickups', '口粮包拾取提示', '1.0.7', 'Reg', false, null, { note: '夜战整合包 v4 · 让队友快速找到补给' }),
    M('BetterBots', '更聪明的队友', '2.1.4', 'Grimal', false, null, {}),
    M('AutoLoot', '自动拾取', '1.3.0', 'Krauz', false, null, {}),
    M('KeepSwinging', '连续轻击', '1.2.1', 'Wobin', false, null, {}),
    M('NoCorpses', '清除尸体', '1.4.0', 'Vek', false, null, { note: '帧数低的时候再开' }),
    M('Titanfall Blades', '泰坦陨落刀锋', '0.3.0', 'Local Author', false, null, { missing: true }),
    M('Dark Cache Collector', '暗色缓存收集', '1.0.0', 'Local Author', false, null, {}),
  ];
  const status = {
    app: '哀星启动器', version: '1.0.5', engine: 'Tauri 2 + C#/.NET 8', launcherUpdateChannel: 'stable',
    gameDir: 'D:\\SteamLibrary\\steamapps\\common\\Warhammer 40,000 Darkside', gameDirValid: true,
    modsDir: 'D:\\SteamLibrary\\steamapps\\common\\Warhammer 40,000 Darkside\\mods', total: 18, enabled: 8,
    gameRunning: false, simulatedGameRunning: false,
    dmf: { gameDirValid: true, installed: true, missing: [], autopatchOff: false, payloadVersion: 'Darktide Mod Loader 19', payloadAvailable: true },
    patch: { patched: true, toolExists: true, databaseExists: true },
    dataDir: 'C:\\Users\\Player\\AppData\\Roaming\\com.itsdapples.mourningstar', backups: 3, profiles: 2,
  };
  const profiles = [
    { name: '夜战 · 战术界面', mods: ['NumericUI', 'Enhanced Weapon Info', 'Scoreboard', 'Healthbars'], count: 4, created: '2026-12-28T21:10:00' },
    { name: '轻量 · 只留界面', mods: ['NumericUI', 'Crosshair HUD'], count: 2, created: '2026-12-27T19:32:00' },
  ];
  const backups = [
    { id: 'snapshot_20261229_210455_120', type: 'manual', created: '2026-12-29T21:04:55', sizeBytes: 42134567, modCount: 15 },
    { id: 'pack_backup_20261229_203112_004', type: 'pack', created: '2026-12-29T20:31:12', sizeBytes: 188743680, modCount: 14 },
    { id: 'dmf_backup_20261229_194020_310', type: 'dmf', created: '2026-12-29T19:40:20', sizeBytes: 923140, modCount: 0 },
  ];
  const nexusTracking = [
    { modId: 101, name: 'NumericUI', author: 'Krauz', version: '3.8.2', latestVersion: '3.9.0', updateAvailable: true, installedName: 'NumericUI', fileId: 5501, fileName: 'NumericUI 3.9.0', installedAt: '2026-12-28T20:10:00', lastChecked: '2026-12-30T21:50:00', pageUrl: 'https://www.nexusmods.com/warhammer40kdarktide/mods/101' },
    { modId: 102, name: 'Enhanced Weapon Info', author: 'Ash', version: '2.4.1', latestVersion: '2.4.1', updateAvailable: false, installedName: 'Enhanced Weapon Info', fileId: 5502, fileName: 'Enhanced Weapon Info 2.4.1', installedAt: '2026-12-28T20:15:00', lastChecked: '2026-12-30T21:50:00', pageUrl: 'https://www.nexusmods.com/warhammer40kdarktide/mods/102' },
  ];
  const installedUpdates = [
    { modName: 'NumericUI', displayName: '数值界面增强', localVersion: '3.8.2', latestVersion: '3.9.0', modId: 101, nexusName: 'NumericUI', author: 'Krauz', updatedAt: '2026-12-28T12:00:00Z', summary: '新增可自定义的韧性分段显示、手雷数量与技能冷却提示；修复 3.8.2 在 1440p 下偶尔重叠的问题。', status: 'update', updateAvailable: true, pageUrl: 'https://www.nexusmods.com/warhammer40kdarktide/mods/101' },
    { modName: 'Healthbars', displayName: '敌人血条', localVersion: '1.6.0', latestVersion: '1.7.2', modId: 105, nexusName: 'Healthbars', author: 'Fightkana', updatedAt: '2026-11-29T09:00:00Z', summary: '为精英与专家敌人新增可选的护甲类型颜色；降低战斗密集场景中的界面刷新开销。', status: 'update', updateAvailable: true, pageUrl: 'https://www.nexusmods.com/warhammer40kdarktide/mods/105' },
  ];
  const nexusNodes = [
    { modId: 101, name: 'NumericUI', summary: 'Customizable numeric HUD elements for health, toughness, ammo and abilities.', author: 'Krauz', version: '3.9.0', downloads: 482300, endorsements: 12840, fileSize: 184320, adultContent: false, pictureUrl: '', thumbnailUrl: '', modCategory: { name: 'User Interface' }, updatedAt: '2026-12-28T12:00:00Z', createdAt: '2024-03-01T10:00:00Z' },
    { modId: 102, name: 'Enhanced Weapon Info', summary: 'Adds detailed weapon statistics and inspect panels to the arsenal screen.', author: 'Ash', version: '2.4.1', downloads: 152340, endorsements: 4321, fileSize: 245760, adultContent: false, pictureUrl: '', thumbnailUrl: '', modCategory: { name: 'User Interface' }, updatedAt: '2026-12-20T12:00:00Z' },
    { modId: 103, name: 'Scoreboard', summary: 'Detailed post-mission statistics for every member of the strike team.', author: 'kenton', version: '4.1.0', downloads: 399120, endorsements: 9210, fileSize: 92160, adultContent: false, pictureUrl: '', thumbnailUrl: '', modCategory: { name: 'User Interface' }, updatedAt: '2026-12-18T08:00:00Z' },
    { modId: 104, name: 'BetterBots', summary: 'Improves bot pathing, combat awareness and revive behaviour.', author: 'Grimal', version: '2.1.4', downloads: 128900, endorsements: 3400, fileSize: 412672, adultContent: false, pictureUrl: '', thumbnailUrl: '', modCategory: { name: 'Gameplay' }, updatedAt: '2026-12-10T09:00:00Z' },
    { modId: 105, name: 'Healthbars', summary: 'Displays compact health bars above enemies and elites.', author: 'Fightkana', version: '1.7.2', downloads: 93750, endorsements: 2210, fileSize: 138240, adultContent: false, pictureUrl: '', thumbnailUrl: '', modCategory: { name: 'User Interface' }, updatedAt: '2026-11-29T09:00:00Z' },
    { modId: 106, name: 'Tertium Explorer', summary: 'Community map notes and collectible tracking for every mission zone.', author: 'Nyx', version: '0.9.4', downloads: 41200, endorsements: 880, fileSize: 655360, adultContent: false, pictureUrl: '', thumbnailUrl: '', modCategory: { name: 'Miscellaneous' }, updatedAt: '2026-11-12T09:00:00Z' },
  ];
  const logLines = [
    'info: Application started, build 1.7.2',
    'info: Loading mod framework from mods/base',
    'warning: Mod BetterBots version is older than game version',
    'info: Loaded NumericUI (3.8.2)',
    'error: [MOD][Scoreboard] attempt to index a nil value (field session)',
    'info: Loaded Enhanced Weapon Info (2.4.1)',
    'error: [MOD][Scoreboard] hook failed: trying to hook non-existent function',
    'warning: Texture stream budget exceeded, switching to fallback',
    'info: Mission started: Hab Dreyko',
  ];
  window.__DMM_INVOKE__ = async (method, params = {}) => {
    calls.push(method);
    if (method === 'ping') return { ok: true, name: status.app, version: status.version, engine: status.engine };
    if (method === 'status') return JSON.parse(JSON.stringify(status));
    if (method === 'get_mods') return { mods: JSON.parse(JSON.stringify(mods)) };
    if (method === 'get_profiles') return { profiles };
    if (method === 'my_mods_list') return { ok: true, names: ['NumericUI', 'BetterBots'], mods: [
      { name: 'NumericUI', inLib: true, deployed: true, enabled: true, sizeBytes: 482304, updated: '2026-12-30T21:40:00' },
      { name: 'BetterBots', inLib: true, deployed: true, enabled: false, sizeBytes: 1290240, updated: '2026-12-30T21:35:00' },
    ] };
    if (method === 'get_backups') return { backups };
    if (method === 'check_deps') return { ok: true, errors: 0, warnings: 0, total: 0, checkedMods: 8, issues: [] };
    if (method === 'analyze_logs') return {
      found: true, distro: 'Steam', total: logLines.length, errors: 2, warnings: 2, engineSwallowed: 0,
      modErrors: [{ mod: 'Scoreboard', count: 2, lastLine: 'error: [MOD][Scoreboard] hook failed' }],
      crashBlocks: [],
    };
    if (method === 'shader_status') return {
      ready: true, distro: 'Steam',
      builder: { path: 'D:\\SteamLibrary\\steamapps\\common\\Warhammer 40,000 Darkside\\shader_cache\\darktide_shader_cache_builder.exe', exists: true, size: 1843200, mtime: 1798000000 },
      input: { path: 'D:\\SteamLibrary\\steamapps\\common\\Warhammer 40,000 Darkside\\shader_cache\\bundled_shader_cache.hans', exists: true, size: 9321456, mtime: 1798000000 },
      output: { path: 'C:\\Users\\Player\\AppData\\Roaming\\Fatshark\\Darktide\\shader_cache.hans', exists: true, size: 34083112, mtime: 1798500000 },
    };
    if (method === 'profile_preview') return {
      ok: true, profile: params.name || '夜战 · 战术界面', currentCount: 8, targetCount: 4, hasChanges: true,
      added: ['Crosshair HUD'], removed: ['Scoreboard', 'Hub Hotkeys', 'Spidey Sense', 'Tertium Explorer', 'Buff HUD Improvements'],
      kept: ['NumericUI', 'Enhanced Weapon Info', 'Healthbars'], reordered: true, moved: ['Healthbars', 'NumericUI', 'Enhanced Weapon Info'], missingOnDisk: [],
    };
    if (method === 'nexus_state') return { ok: true, hasApiKey: previewLoggedIn, keySource: previewLoggedIn ? 'dpapi' : 'none', gameDomain: 'warhammer40kdarktide', autoCheckOnStart: true, autoInstallUpdates: false, excludeAdult: true, lastCheck: '2026-12-30T21:50:00', lastResult: '2 个更新可用', trackedCount: nexusTracking.length, updateCount: 2, tracking: nexusTracking };
    if (method === 'nexus_validate_key') return previewLoggedIn ? { ok: true, name: 'PreviewPlayer', isPremium: false, userId: '1' } : { ok: false, needKey: true, error: '尚未配置 Nexus API Key' };
    if (method === 'nexus_set_key') { previewLoggedIn = true; return { ok: true, keySource: 'dpapi' }; }
    if (method === 'nexus_clear_key') { previewLoggedIn = false; return { ok: true }; }
    if (method === 'nexus_take_nxm_links') return [];
    if (method === 'launch_official_launcher') return { ok: true, message: '已通过游戏原版启动器启动，请在启动器中确认语言设置…', pid: 4242 };
    if (method === 'performance_tools_state') return {
      ok: true, gameDirValid: true, gameRunning: false,
      frameGeneration: { sourceAvailable: true, installed: false, backupAvailable: false, backupOriginalExisted: false },
      optimization: { configExists: true, settingsExists: true, win32Exists: true, configOptimized: false, settingsOptimized: false, win32Optimized: false, applied: false, backupAvailable: false },
      frameGenSourceUrl: 'https://www.nexusmods.com/site/mods/757', backupDir: 'C:/Data/backups/performance',
    };
    if (method === 'frame_generation_install') return { ok: true, installed: true, changed: true, backupAvailable: true, message: '帧生成解锁已安装（测试）' };
    if (method === 'frame_generation_restore') return { ok: true, restored: true, message: '已还原原始 dbghelp.dll（测试）' };
    if (method === 'performance_optimization_apply') return { ok: true, changed: true, backupAvailable: true, message: '性能优化已应用（测试）' };
    if (method === 'performance_optimization_restore') return { ok: true, restored: true, message: '已还原原始配置（测试）' };
    if (method === 'launcher_update_download_cancel') return { ok: true, cancelled: true, message: '已取消启动器更新下载' };
    if (method === 'launcher_update_set_channel') return { ok: true, channel: params.channel === 'beta' ? 'beta' : 'stable' };
    if (method === 'nexus_download_official_start') return { ok: true, started: true, running: true, jobId: 1 };
    if (method === 'nexus_download_official_status') return { ok: true, jobId: 1, running: false, cancelled: false, percent: 100, downloaded: 1024, total: 1024, stage: '正在校验并安装 Mod…', result: { ok: true, message: '安装完成（测试）' }, error: '' };
    if (method === 'nexus_download_official_cancel') return { ok: true, cancelled: true, message: '已取消 Mod 下载' };
    const launcherCheckResult = {
      ok: true, currentVersion: status.version, latestVersion: status.version, available: false,
      name: `Mourningstar Launcher v${status.version}`, tag: `v${status.version}`,
      platform: 'windows', architecture: 'x64', channel: 'stable',
      publishedAt: '2027-01-01T00:00:00Z', releaseNotes: '', releaseNotesUrl: '', releaseUrl: '',
      download: { name: `Mourningstar_v${status.version}_x64-setup.exe`, size: 7571402, sha256: '0'.repeat(64), directUrl: 'https://github.com/ItsDApples/Mourningstar-Launcher/releases/download/v1.0.2/Mourningstar_v1.0.2_x64-setup.exe', acceleratedUrl: 'https://gh-proxy.com/https://github.com/ItsDApples/Mourningstar-Launcher/releases/download/v1.0.2/Mourningstar_v1.0.2_x64-setup.exe' },
      checkedAt: '2027-01-01T00:00:00Z', countryCode: 'US', useAccelerated: false, downloadRoute: 'direct',
    };
    if (method === 'launcher_update_check') return launcherCheckResult;
    if (method === 'launcher_update_check_start') return { ok: true, started: true, running: true, jobId: 1 };
    if (method === 'launcher_update_check_status') return { ok: true, jobId: 1, running: false, result: launcherCheckResult, error: null };
    if (method === 'export_diagnostics') {
      await new Promise((resolve) => setTimeout(resolve, 2200));
      return { ok: true, name: 'Mourningstar_diagnostics_20270101_170000.zip', path: 'C:\\Users\\Player\\AppData\\Roaming\\com.itsdapples.mourningstar\\exports\\Mourningstar_diagnostics_20270101_170000.zip' };
    }
    const previewStorageInfo = { ok: true, dataDir: 'C:\\Users\\Player\\AppData\\Roaming\\com.itsdapples.mourningstar', backupDir: 'C:\\Users\\Player\\AppData\\Roaming\\com.itsdapples.mourningstar\\backups', downloadsDir: 'C:\\Users\\Player\\AppData\\Roaming\\com.itsdapples.mourningstar\\downloads', exportsDir: 'C:\\Users\\Player\\AppData\\Roaming\\com.itsdapples.mourningstar\\exports', backupCount: 6, backupBytes: 186000000, downloadsBytes: 52000000, shaderCacheBytes: 8400000, exportsBytes: 24000000, lastCleanupAt: '2026-12-29T10:00:00', settings: { enabled: true, intervalDays: 7, backupRetentionDays: 30, cacheRetentionDays: 14, backupMaxPerType: 10, backupMaxTotalMb: 2048 } };
    if (method === 'storage_info' || method === 'storage_set_cleanup') return previewStorageInfo;
    if (method === 'storage_cleanup') return { ok: true, ran: true, backupsDeleted: 2, backupFreedBytes: 42000000, cacheDeleted: 0, cacheFreedBytes: 0, storage: previewStorageInfo };
    const installedCheckResult = { ok: true, checkedAt: '2027-01-01T10:20:00', totalMods: 18, matchedCount: 16, updateCount: installedUpdates.length, updates: installedUpdates, matched: installedUpdates, unmatched: [{ modName: 'Local Test Mod', localVersion: '0.1' }], failed: [], needKey: !previewLoggedIn };
    if (method === 'nexus_check_installed') return installedCheckResult;
    if (method === 'nexus_check_installed_start') return { ok: true, started: true, running: true, jobId: 1 };
    if (method === 'nexus_check_installed_status') return { ok: true, jobId: 1, running: false, result: installedCheckResult, error: null };
    if (method === 'nexus_search') return { ok: true, totalCount: 137, count: nexusNodes.length, offset: params.offset || 0, nodes: nexusNodes, sort: params.sort || 'downloads', direction: 'DESC', gameDomain: 'warhammer40kdarktide' };
    if (method === 'nexus_get_mod') return { ok: true, mod: { modId: params.modId, name: nexusNodes[0].name, summary: nexusNodes[0].summary, description: 'NumericUI gives you full control over your HUD.\n\n[b]Features[/b]\n- Health and toughness numbers\n- Magazine and reserve ammo counts\n- Ability cooldown timers\n- Fully customizable layout', author: 'Krauz', version: '3.9.0', downloads: 482300, endorsements: 12840, updatedAt: '2026-12-28T12:00:00Z', modCategory: { name: 'User Interface' } }, files: [
      { fileId: 5501, name: 'NumericUI 3.9.0', version: '3.9.0', category: 'MAIN', sizeInBytes: 184320, totalDownloads: 482300, date: '2026-12-28T12:00:00Z' },
      { fileId: 5490, name: 'NumericUI 3.8.2', version: '3.8.2', category: 'OLD_VERSION', sizeInBytes: 180224, totalDownloads: 12000, date: '2026-11-02T12:00:00Z' },
      { fileId: 5502, name: 'NumericUI Optional Presets', version: '1.2', category: 'OPTIONAL', sizeInBytes: 24576, totalDownloads: 8600, date: '2026-12-28T12:00:00Z' },
    ], descriptionText: 'NumericUI gives you full control over your HUD.\n\nFeatures\n- Health and toughness numbers\n- Magazine and reserve ammo counts\n- Ability cooldown timers\n- Fully customizable layout', pageUrl: 'https://www.nexusmods.com/warhammer40kdarktide/mods/101' };
    if (method === 'nexus_check_updates') return { ok: true, checkedCount: nexusTracking.length, trackCount: nexusTracking.length, updateCount: 1, updates: [nexusTracking[0]], tracking: nexusTracking, failed: [], lastCheck: '2026-12-30T22:00:00', message: '1 个更新可用' };
    if (method === 'read_logs') return {
      found: true, distro: 'Steam', path: 'C:\\Users\\Player\\AppData\\Roaming\\Fatshark\\Darktide\\console_logs\\console-2026-12-29-21.04.55.log',
      lines: logLines.map((text, i) => ({ n: i + 1, level: /error/i.test(text) ? 'error' : /warning/i.test(text) ? 'warn' : 'info', text })),
      errors: 2, warnings: 2, total: logLines.length,
    };
    if (method === 'set_note') return { ok: true };
    if (method === 'simulate_game') return { ok: true, running: !!params.running };
    if (method === 'detect_game_dir') return { ok: true, dir: status.gameDir, candidates: [{ source: 'Steam', path: status.gameDir, exists: true, valid: true }, { source: 'Steam', path: 'C:\\Program Files (x86)\\Steam\\steamapps\\common\\Warhammer 40,000 Darkside', exists: false, valid: false }] };
    return { ok: true };
  };
})();
