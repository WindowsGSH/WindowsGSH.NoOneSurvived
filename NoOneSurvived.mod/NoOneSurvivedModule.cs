using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;
using WindowsGSH.Core.Modules;
using WindowsGSH.Core.Query;
using WindowsGSH.Core.Readiness;
using WindowsGSH.Core.Servers;

namespace WindowsGSH.Modules.NoOneSurvived;

public sealed class NoOneSurvivedModule :
    IGameServerModule,
    IManifestBackedModule,
    IModuleExistingServerImportCapability,
    IModuleGracefulStopCapability,
    IModulePortCapability,
    IModuleReadinessCapability
{
    private const string ConfigRelativePath = "WRSH/Saved/Config/WindowsServer/Game.ini";
    private const string ServerSection = "ServerSetting";
    private const string GameSection = "GameSettings";

    private ModuleManifest? _manifest;
    private string _moduleDirectory = AppContext.BaseDirectory;

    private ModuleManifest Manifest => _manifest ??= ModuleManifest.Load(Path.Combine(_moduleDirectory, "module.json"));

    public string Id => Manifest.Id;
    public string Name => Manifest.Name;
    public string Version => Manifest.Version;
    public ModuleCapabilities Capabilities => Manifest.ToCapabilities(supportsQuery: true, supportsRcon: false);
    public SteamInstallDefinition? SteamInstall => Manifest.ToSteamInstall();
    public ModuleRuntimeDefinition Runtime => Manifest.ToRuntime();

    public void Configure(ModuleManifest manifest, string moduleDirectory)
    {
        _manifest = manifest;
        _moduleDirectory = moduleDirectory;
    }

    public bool CanImport(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var installPath = ResolveExistingInstallPath(path);
        return File.Exists(Path.Combine(installPath, Runtime.StartPath));
    }

    public async Task<ModuleExistingServerImportProbe> PreviewImportAsync(
        string path,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sourcePath = Path.GetFullPath(path);
        var installPath = ResolveExistingInstallPath(sourcePath);
        var probeInstance = new ServerInstance(
            Id: Path.GetFileName(sourcePath),
            Name: Name,
            ModuleId: Id,
            ServerFolder: sourcePath,
            InstallPath: installPath,
            ConfigPath: Path.Combine(installPath, ConfigRelativePath),
            Settings: new Dictionary<string, object?>());

        var settings = new Dictionary<string, object?>(
            await ReadConfigFileSettingsAsync(probeInstance, cancellationToken),
            StringComparer.OrdinalIgnoreCase);
        var warnings = new List<string>();
        if (!File.Exists(GetConfigPath(probeInstance)))
        {
            warnings.Add("Game.ini was not found. WindowsGSH will use module defaults for missing values.");
        }

        return new ModuleExistingServerImportProbe(
            SourceName: GetSetting(settings, "server.name", Path.GetFileName(sourcePath)),
            InstallPath: installPath,
            Settings: settings,
            Warnings: warnings);
    }

    public IReadOnlyList<ConfigFieldDefinition> GetConfigFields() => Manifest.ToConfigFields();
    public IReadOnlyList<ServerPortDefinition> GetPorts() => Manifest.ToPorts();
    public IReadOnlyList<ServerAddonDefinition> GetAddonDefinitions() => Manifest.ToAddons();
    public IReadOnlyList<ServerBackupTargetDefinition> GetBackupTargets() => Manifest.ToBackupTargets();

    public Task<IReadOnlyList<ReadinessCheckResult>> CheckReadinessAsync(ServerInstance instance, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var checks = new List<ReadinessCheckResult>();
        var executablePath = Path.Combine(instance.InstallPath, Runtime.StartPath);
        checks.Add(File.Exists(executablePath)
            ? ReadinessCheckResult.Pass("No One Survived executable", $"Found: {executablePath}")
            : ReadinessCheckResult.Fail("No One Survived executable", $"Missing {Runtime.StartPath}. Run install/update with SteamCMD app {SteamInstall?.AppId}."));

        var configPath = GetConfigPath(instance);
        checks.Add(File.Exists(configPath)
            ? ReadinessCheckResult.Pass("No One Survived configuration", $"Found: {configPath}")
            : ReadinessCheckResult.Info("No One Survived configuration", "Game.ini will be created before the first start."));

        if (GetBool(instance, "server.needPassword", false) && string.IsNullOrWhiteSpace(GetSetting(instance, "server.password", "")))
        {
            checks.Add(ReadinessCheckResult.Fail("Join password", "Password protection is enabled but the join password is empty."));
        }

        return Task.FromResult<IReadOnlyList<ReadinessCheckResult>>(checks);
    }

    public ServerAddonStatus GetAddonStatus(ServerInstance instance, string addonId) =>
        new(addonId, IsInstalled: false, IsEnabled: false, StatusText: "No addons defined");

    public Task InstallAddonAsync(ServerInstance instance, string addonId, CancellationToken cancellationToken) =>
        throw new NotSupportedException("No One Survived module does not define addons.");

    public Task RemoveAddonAsync(ServerInstance instance, string addonId, CancellationToken cancellationToken) =>
        throw new NotSupportedException("No One Survived module does not define addons.");

    public string GetServerName(IReadOnlyDictionary<string, object?> settings) =>
        GetSetting(settings, "server.name", Name);

    public ServerDisplayInfo GetDisplayInfo(ServerInstance instance) =>
        new(
            IpAddress: "127.0.0.1",
            Port: GetSetting(instance, "network.port", "7777"),
            MaxPlayers: GetSetting(instance, "server.maxPlayers", "10"));

    public Task<IReadOnlyDictionary<string, object?>> ReadConfigFileSettingsAsync(
        ServerInstance instance,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var document = LoadIni(instance);
        var settings = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        ReadText(settings, "server.saveName", document, ServerSection, "SaveName");
        ReadText(settings, "server.name", document, ServerSection, "ServerName");
        ReadText(settings, "server.map", document, ServerSection, "OpenMap");
        ReadBool(settings, "server.needPassword", document, ServerSection, "NeedPassword");
        ReadText(settings, "server.password", document, ServerSection, "Password");
        ReadInt(settings, "server.maxPlayers", document, ServerSection, "MaxPlayers");
        ReadInt(settings, "server.zombiesPerWave", document, ServerSection, "NumOfZombieSpawn");
        ReadText(settings, "server.region", document, ServerSection, "Region");
        ReadText(settings, "server.adminPassword", document, ServerSection, "AdminPassword");

        ReadBool(settings, "game.zombieAttack", document, GameSection, "ZombieAttack");
        ReadBool(settings, "game.giftBagForNovices", document, GameSection, "GiftBagForNovices");
        ReadInt(settings, "game.zombieAttackDay", document, GameSection, "ZombieAttackDay");
        ReadInt(settings, "game.attackZombieNum", document, GameSection, "AttackZombieNum");
        ReadInt(settings, "game.zombieNum", document, GameSection, "ZombieNum");
        ReadDouble(settings, "game.runZombiePercent", document, GameSection, "RunZombiePercent");
        ReadInt(settings, "game.zombieStrength", document, GameSection, "ZombieStreng");
        ReadInt(settings, "game.yearDay", document, GameSection, "YearDay");
        ReadBool(settings, "game.permanentDeath", document, GameSection, "PermanentDead");
        ReadInt(settings, "game.materialNum", document, GameSection, "MaterialNum");
        ReadInt(settings, "game.itemSpawn", document, GameSection, "ItemSpawn");
        ReadDouble(settings, "game.virusFatalityRate", document, GameSection, "VirusFatalityRate");
        ReadInt(settings, "game.npcItemSpawn", document, GameSection, "NPCItemSpawn");
        ReadBool(settings, "game.pvp", document, GameSection, "PVP");
        ReadText(settings, "game.dayLength", document, GameSection, "DayLength");
        ReadBool(settings, "game.specialZombie", document, GameSection, "SpecialZombie");

        return Task.FromResult<IReadOnlyDictionary<string, object?>>(settings);
    }

    public Task WriteConfigFileSettingsAsync(ServerInstance instance, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        WriteGameIni(instance);
        return Task.CompletedTask;
    }

    public Task<InstallPlan> CreateInstallPlanAsync(ServerInstance instance, CancellationToken cancellationToken)
    {
        var plan = new InstallPlan(
            Tool: "steamcmd",
            Arguments: $"+force_install_dir \"{instance.InstallPath}\" +login <configured Steam account> +app_update {SteamInstall?.AppId} validate +quit",
            WorkingDirectory: instance.InstallPath,
            Notes:
            [
                "The official guide requires an authenticated Steam account for SteamCMD app 2329680.",
                "WindowsGSH writes WRSH/Saved/Config/WindowsServer/Game.ini.",
                $"WRSHServer.exe starts with -Port={GetSetting(instance, "network.port", "7777")} " +
                $"-QueryPort={GetSetting(instance, "network.queryPort", "27015")}."
            ]);
        return Task.FromResult(plan);
    }

    public Task<ProcessStartInfo> CreateStartInfoAsync(ServerInstance instance, CancellationToken cancellationToken)
    {
        WriteGameIni(instance);
        return Task.FromResult(new ProcessStartInfo
        {
            FileName = Path.Combine(instance.InstallPath, Runtime.StartPath),
            WorkingDirectory = instance.InstallPath,
            Arguments = BuildStartArguments(instance),
            UseShellExecute = true,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        });
    }

    public async Task<Process?> StartAsync(ServerInstance instance, CancellationToken cancellationToken)
    {
        if (!IsInstallValid(instance))
        {
            throw new FileNotFoundException(
                "No One Survived server executable was not found.",
                Path.Combine(instance.InstallPath, Runtime.StartPath));
        }

        var process = new Process
        {
            StartInfo = await CreateStartInfoAsync(instance, cancellationToken),
            EnableRaisingEvents = true
        };
        process.Start();
        return process;
    }

    public Task<IReadOnlyList<Process>> StartAddonProcessesAsync(
        ServerInstance instance,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Process>>([]);

    public Task StopAsync(ServerInstance instance, CancellationToken cancellationToken)
    {
        return StopProcessesAsync(instance, cancellationToken, allowKill: true);
    }

    public Task StopGracefullyAsync(ServerInstance instance, CancellationToken cancellationToken)
    {
        return StopProcessesAsync(instance, cancellationToken, allowKill: false);
    }

    private async Task StopProcessesAsync(ServerInstance instance, CancellationToken cancellationToken, bool allowKill)
    {
        foreach (var process in ServerProcessLocator.FindProcesses(this, instance.InstallPath))
        {
            using (process)
            {
                if (process.HasExited)
                {
                    continue;
                }

                try
                {
                    process.CloseMainWindow();
                    await Task.Delay(5000, cancellationToken);
                }
                catch
                {
                }

                if (allowKill && !process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync(cancellationToken);
                }
            }
        }
    }

    public bool IsInstallValid(ServerInstance instance) =>
        File.Exists(Path.Combine(instance.InstallPath, Runtime.StartPath));

    public string? GetConsoleLogPath(ServerInstance instance) =>
        Path.Combine(instance.InstallPath, "WRSH", "Saved", "Logs");

    public Task<string> ExecuteRconCommandAsync(
        ServerInstance instance,
        string command,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException("No One Survived RCON is not documented or implemented.");

    public async Task<QueryResult> QueryAsync(ServerInstance instance, CancellationToken cancellationToken)
    {
        var portText = GetSetting(instance, "network.queryPort", "27015");
        if (!int.TryParse(portText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var port) ||
            port is < 1 or > 65535)
        {
            return new QueryResult(ModuleServerStatus.Unknown, Message: "Query Port must be between 1 and 65535.");
        }

        try
        {
            var info = await new SourceA2sClient()
                .QueryInfoAsync("127.0.0.1", port, TimeSpan.FromSeconds(3), cancellationToken);
            var map = IsUsableMapName(info.Map) ? info.Map : null;
            return new QueryResult(
                ModuleServerStatus.Online,
                OnlinePlayers: info.Players,
                MaxPlayers: info.MaxPlayers,
                Version: info.Version,
                Message: string.IsNullOrWhiteSpace(map)
                    ? $"A2S responded from 127.0.0.1:{port}."
                    : $"A2S responded from 127.0.0.1:{port}. Map: {map}",
                Map: map,
                Game: info.Game,
                QueryDurationMilliseconds: info.QueryDurationMilliseconds,
                Players: info.PlayerRows,
                DetailMessage: info.DetailMessage,
                Protocol: "A2S");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new QueryResult(
                ModuleServerStatus.Offline,
                Message: $"A2S query to 127.0.0.1:{port} timed out.");
        }
        catch (Exception ex) when (ex is SocketException or IOException or InvalidDataException)
        {
            return new QueryResult(
                ModuleServerStatus.Offline,
                Message: $"A2S query to 127.0.0.1:{port} failed: {ex.Message}");
        }
    }

    internal static bool IsUsableMapName(string? map)
    {
        return !string.IsNullOrWhiteSpace(map) &&
               !string.Equals(map, "NeedPassword", StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildStartArguments(ServerInstance instance)
    {
        var gamePort = GetInt(instance, "network.port", 7777);
        var queryPort = GetInt(instance, "network.queryPort", 27015);
        var additionalArguments = GetSetting(instance, "server.additionalArguments", "");
        return $"-Port={gamePort} -QueryPort={queryPort} {additionalArguments}".Trim();
    }

    private static void WriteGameIni(ServerInstance instance)
    {
        var path = GetConfigPath(instance);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var document = LoadIni(instance);

        Set(document, ServerSection, "SaveName", GetSetting(instance, "server.saveName", "MySave"));
        Set(document, ServerSection, "ServerName", GetSetting(instance, "server.name", "No One Survived Dedicated Server"));
        Set(document, ServerSection, "OpenMap", GetSetting(instance, "server.map", "Map01"));
        Set(document, ServerSection, "NeedPassword", GetBool(instance, "server.needPassword", false));
        Set(document, ServerSection, "Password", GetSetting(instance, "server.password", ""));
        Set(document, ServerSection, "MaxPlayers", GetInt(instance, "server.maxPlayers", 10));
        Set(document, ServerSection, "NumOfZombieSpawn", GetInt(instance, "server.zombiesPerWave", 50));
        Set(document, ServerSection, "Region", GetSetting(instance, "server.region", "All"));
        Set(document, ServerSection, "AdminPassword", GetSetting(instance, "server.adminPassword", ""));

        Set(document, GameSection, "ZombieAttack", GetBool(instance, "game.zombieAttack", true));
        Set(document, GameSection, "GiftBagForNovices", GetBool(instance, "game.giftBagForNovices", false));
        Set(document, GameSection, "ZombieAttackDay", GetInt(instance, "game.zombieAttackDay", 7));
        Set(document, GameSection, "AttackZombieNum", GetInt(instance, "game.attackZombieNum", 2));
        Set(document, GameSection, "ZombieNum", GetInt(instance, "game.zombieNum", 2));
        Set(document, GameSection, "RunZombiePercent", GetDouble(instance, "game.runZombiePercent", 0.5));
        Set(document, GameSection, "ZombieStreng", GetInt(instance, "game.zombieStrength", 1));
        Set(document, GameSection, "YearDay", GetInt(instance, "game.yearDay", 40));
        Set(document, GameSection, "PermanentDead", GetBool(instance, "game.permanentDeath", false));
        Set(document, GameSection, "MaterialNum", GetInt(instance, "game.materialNum", 1));
        Set(document, GameSection, "ItemSpawn", GetInt(instance, "game.itemSpawn", 15));
        Set(document, GameSection, "VirusFatalityRate", GetDouble(instance, "game.virusFatalityRate", 0.5));
        Set(document, GameSection, "NPCItemSpawn", GetInt(instance, "game.npcItemSpawn", 5));
        Set(document, GameSection, "PVP", GetBool(instance, "game.pvp", false));
        Set(document, GameSection, "DayLength", GetSetting(instance, "game.dayLength", "90"));
        Set(document, GameSection, "SpecialZombie", GetBool(instance, "game.specialZombie", true));

        File.WriteAllText(path, RenderIni(document), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static IniDocument LoadIni(ServerInstance instance)
    {
        var path = GetConfigPath(instance);
        return File.Exists(path)
            ? ParseIni(File.ReadAllText(path))
            : ParseIni(DefaultGameIni);
    }

    private static IniDocument ParseIni(string text)
    {
        var document = new IniDocument();
        string? currentSection = null;
        using var reader = new StringReader(text);
        while (reader.ReadLine() is { } line)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith(';') || trimmed.StartsWith('#'))
            {
                continue;
            }

            if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
            {
                currentSection = trimmed[1..^1].Trim();
                document.GetOrCreateSection(currentSection);
                continue;
            }

            if (currentSection == null)
            {
                continue;
            }

            var separator = trimmed.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            document.GetOrCreateSection(currentSection)[trimmed[..separator].Trim()] =
                trimmed[(separator + 1)..].Trim();
        }

        return document;
    }

    private static string RenderIni(IniDocument document)
    {
        var builder = new StringBuilder();
        builder.AppendLine("; Generated by WindowsGSH. Configure this server from WindowsGSH.");
        foreach (var section in document.Sections)
        {
            builder.Append('[').Append(section.Key).AppendLine("]");
            foreach (var item in section.Value)
            {
                builder.Append(item.Key).Append('=').AppendLine(item.Value);
            }
            builder.AppendLine();
        }

        return builder.ToString();
    }

    private static void Set(IniDocument document, string section, string key, string value) =>
        document.GetOrCreateSection(section)[key] = value;

    private static void Set(IniDocument document, string section, string key, bool value) =>
        Set(document, section, key, value ? "True" : "False");

    private static void Set(IniDocument document, string section, string key, int value) =>
        Set(document, section, key, value.ToString(CultureInfo.InvariantCulture));

    private static void Set(IniDocument document, string section, string key, double value) =>
        Set(document, section, key, value.ToString("0.###", CultureInfo.InvariantCulture));

    private static void ReadText(
        Dictionary<string, object?> settings,
        string settingKey,
        IniDocument document,
        string section,
        string iniKey)
    {
        if (document.TryGet(section, iniKey, out var value))
        {
            settings[settingKey] = value;
        }
    }

    private static void ReadBool(
        Dictionary<string, object?> settings,
        string settingKey,
        IniDocument document,
        string section,
        string iniKey)
    {
        if (document.TryGet(section, iniKey, out var value) && bool.TryParse(value, out var parsed))
        {
            settings[settingKey] = parsed;
        }
    }

    private static void ReadInt(
        Dictionary<string, object?> settings,
        string settingKey,
        IniDocument document,
        string section,
        string iniKey)
    {
        if (document.TryGet(section, iniKey, out var value) &&
            int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            settings[settingKey] = parsed;
        }
    }

    private static void ReadDouble(
        Dictionary<string, object?> settings,
        string settingKey,
        IniDocument document,
        string section,
        string iniKey)
    {
        if (document.TryGet(section, iniKey, out var value) &&
            double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
            settings[settingKey] = parsed;
        }
    }

    private static string GetConfigPath(ServerInstance instance) =>
        Path.Combine(instance.InstallPath, ConfigRelativePath);

    private string ResolveExistingInstallPath(string path)
    {
        var sourcePath = Path.GetFullPath(path);
        if (File.Exists(Path.Combine(sourcePath, Runtime.StartPath)))
        {
            return sourcePath;
        }

        var serverFilesPath = Path.Combine(sourcePath, "serverfiles");
        return File.Exists(Path.Combine(serverFilesPath, Runtime.StartPath))
            ? serverFilesPath
            : sourcePath;
    }

    private static string GetSetting(ServerInstance instance, string key, string fallback) =>
        GetSetting(instance.Settings, key, fallback);

    private static string GetSetting(IReadOnlyDictionary<string, object?> settings, string key, string fallback) =>
        settings.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value?.ToString())
            ? value.ToString()!.Trim()
            : fallback;

    private static bool GetBool(ServerInstance instance, string key, bool fallback) =>
        instance.Settings.TryGetValue(key, out var value) && bool.TryParse(value?.ToString(), out var parsed)
            ? parsed
            : fallback;

    private static int GetInt(ServerInstance instance, string key, int fallback) =>
        instance.Settings.TryGetValue(key, out var value) &&
        int.TryParse(value?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : fallback;

    private static double GetDouble(ServerInstance instance, string key, double fallback) =>
        instance.Settings.TryGetValue(key, out var value) &&
        double.TryParse(value?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : fallback;

    private sealed class IniDocument
    {
        public Dictionary<string, Dictionary<string, string>> Sections { get; } =
            new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, string> GetOrCreateSection(string section)
        {
            if (!Sections.TryGetValue(section, out var values))
            {
                values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                Sections[section] = values;
            }
            return values;
        }

        public bool TryGet(string section, string key, out string value)
        {
            value = string.Empty;
            if (!Sections.TryGetValue(section, out var values) ||
                !values.TryGetValue(key, out var found))
            {
                return false;
            }

            value = found;
            return true;
        }
    }

    private const string DefaultGameIni = """
[GameSettings]
ZombieAttack=True
GiftBagForNovices=False
ZombieAttackDay=7
AttackZombieNum=2
ZombieNum=2
RunZombiePercent=0.5
ZombieStreng=1
YearDay=40
PermanentDead=False
MaterialNum=1
ItemSpawn=15
VirusFatalityRate=0.5
NPCItemSpawn=5
PVP=False
DayLength=90
SpecialZombie=True

[ServerSetting]
SaveName=MySave
ServerName=No One Survived Dedicated Server
OpenMap=Map01
NeedPassword=False
Password=
MaxPlayers=10
NumOfZombieSpawn=50
Region=All
AdminPassword=
""";
}
