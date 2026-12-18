using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Cer3erusKeeper;

public static class ShortcutClassifier
{
    private static readonly (string Type, string[] Patterns)[] Rules =
    [
        ("Emulators",
        [
            "retroarch", "pcsx2", "rpcs3", "ryujinx", "yuzu", "dolphin emulator",
            "cemu", "mame", "xemu", "xenia", "duckstation", "mednafen",
            "ppsspp", "melonds", "azahar", "citra", "no$gba", "project64",
            "visualboyadvance", "bizhawk"
        ]),
        ("Games",
        [
            "steam", "steam://", "-applaunch", "wargaming", "wgc.exe", "gamecenter",
            "epicgameslauncher", "epic games", "battle.net", "blizzard",
            "ubisoft connect", "ea app", "origin.exe", "riot client", "rockstar games",
            "gog galaxy", "xbox", "minecraft", "fortnite", "league of legends",
            "valorant", "world of tanks", "world of warships", "world of warplanes",
            "dota 2", "counter-strike", "cs2", "cyberpunk 2077", "elden ring",
            "diablo", "games\\"
        ]),
        ("Video editors",
        [
            "adobe premiere", "premiere pro", "davinci resolve", "capcut",
            "vegas pro", "filmora", "shotcut", "kdenlive", "avid media composer",
            "lightworks", "hitfilm"
        ]),
        ("AI image tools",
        [
            "comfyui", "stable diffusion", "automatic1111", "sd webui",
            "forge webui", "fooocus", "invokeai", "krita ai diffusion",
            "topaz photo ai", "chaiNNer"
        ]),
        ("Image editors",
        [
            "photoshop", "gimp", "krita", "paint.net", "affinity photo",
            "coreldraw", "illustrator", "inkscape", "capture one", "luminar",
            "darktable", "rawtherapee", "clip studio paint"
        ]),
        ("Security & privacy",
        [
            "avira", "phantom vpn", "nordvpn", "protonvpn", "mullvad",
            "expressvpn", "surfshark", "openvpn", "wireguard", "tailscale",
            "bitdefender", "kaspersky", "eset", "malwarebytes", "windows defender",
            "norton", "mcafee", "1password", "bitwarden"
        ]),
        ("PC maintenance",
        [
            "wiztree", "everything.exe", "hwinfo", "hwmonitor", "cpu-z", "cpuz",
            "gpu-z", "gpuz", "crystaldiskinfo", "crystaldiskmark", "revo uninstaller",
            "autoruns", "msi center", "armoury crate", "lenovo vantage",
            "dell supportassist", "ccleaner", "defraggler", "disk cleanup",
            "device manager", "task manager"
        ]),
        ("Developer tools",
        [
            "docker desktop", "dockerdesktop", "docker desktop.exe"
        ]),
        ("AI tools",
        [
            "chatgpt", "openai", "claude", "gemini", "ollama", "lm studio",
            "openwebui", "open webui", "comfyui", "stable diffusion", "anythingllm", "msty",
            "gpt4all", "cursor", "antigravity", "copilot", "midjourney",
            "perplexity", "jan.exe", "pinokio", "freebuff", "codebuff", "hermes"
        ]),
        ("Media players",
        [
            "vlc", "potplayer", "mpc-hc", "mpc-be", "media player", "kodi",
            "plex", "jellyfin", "foobar2000", "musicbee", "winamp"
        ]),
        ("Browsers",
        [
            "chrome", "msedge", "firefox", "brave", "opera", "vivaldi",
            "chromium", "waterfox", "floorp", "zen browser", "tor browser",
            "thorium", "arc.exe"
        ])
    ];

    public static bool IsShortcut(string path) =>
        Path.GetExtension(path).Equals(".lnk", StringComparison.OrdinalIgnoreCase) ||
        Path.GetExtension(path).Equals(".url", StringComparison.OrdinalIgnoreCase) ||
        Path.GetExtension(path).Equals(".website", StringComparison.OrdinalIgnoreCase);

    public static bool IsKnownType(string type) =>
        type is "Emulators" or "Games" or "Video editors" or "Image editors" or
            "AI image tools" or "Security & privacy" or
            "PC maintenance" or "Developer tools" or "AI tools" or
            "Media players" or "Browsers" or "Web links" or "Other";

    public static string Classify(string shortcutPath)
    {
        var extension = Path.GetExtension(shortcutPath);
        var name = Path.GetFileNameWithoutExtension(shortcutPath);
        var target = string.Empty;
        var arguments = string.Empty;
        var description = string.Empty;

        if (extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            (target, arguments, description) = ReadShellLink(shortcutPath);
        }
        else
        {
            target = ReadInternetShortcut(shortcutPath);
        }

        var fingerprint = string.Join(' ', name, target, arguments, description)
            .Replace('/', '\\')
            .ToLowerInvariant();
        foreach (var (type, patterns) in Rules)
        {
            if (patterns.Any(pattern => fingerprint.Contains(pattern, StringComparison.Ordinal)))
            {
                return type;
            }
        }

        if (extension.Equals(".url", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".website", StringComparison.OrdinalIgnoreCase))
        {
            return "Web links";
        }

        return "Other";
    }

    private static (string Target, string Arguments, string Description) ReadShellLink(string path)
    {
        object? linkObject = null;
        try
        {
            var linkType = Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046"));
            if (linkType is null)
            {
                return (string.Empty, string.Empty, string.Empty);
            }

            linkObject = Activator.CreateInstance(linkType);
            if (linkObject is not IShellLinkW link || linkObject is not IPersistFile persistFile)
            {
                return (string.Empty, string.Empty, string.Empty);
            }

            persistFile.Load(path, 0);
            var target = new StringBuilder(2048);
            var arguments = new StringBuilder(2048);
            var description = new StringBuilder(1024);
            link.GetPath(target, target.Capacity, IntPtr.Zero, 4);
            link.GetArguments(arguments, arguments.Capacity);
            link.GetDescription(description, description.Capacity);
            return (target.ToString(), arguments.ToString(), description.ToString());
        }
        catch (COMException)
        {
            return (string.Empty, string.Empty, string.Empty);
        }
        catch (InvalidCastException)
        {
            return (string.Empty, string.Empty, string.Empty);
        }
        finally
        {
            if (linkObject is not null && Marshal.IsComObject(linkObject))
            {
                Marshal.FinalReleaseComObject(linkObject);
            }
        }
    }

    private static string ReadInternetShortcut(string path)
    {
        try
        {
            foreach (var line in File.ReadLines(path))
            {
                var separator = line.IndexOf('=');
                if (separator > 0 && line[..separator].Trim().Equals("URL", StringComparison.OrdinalIgnoreCase))
                {
                    return line[(separator + 1)..].Trim();
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        return string.Empty;
    }

    [ComImport]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int maximumLength, IntPtr findData, uint flags);
        void GetIDList(out IntPtr itemIdList);
        void SetIDList(IntPtr itemIdList);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder description, int maximumLength);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string description);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder directory, int maximumLength);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int maximumLength);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
        void GetHotkey(out short hotkey);
        void SetHotkey(short hotkey);
        void GetShowCmd(out int showCommand);
        void SetShowCmd(int showCommand);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder iconPath, int maximumLength, out int iconIndex);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string iconPath, int iconIndex);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(IntPtr windowHandle, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }
}
