using System;
using System.Net.Http;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace RobloxMultiHub
{
    public class UpdateInfo
    {
        public bool Available;
        public string Latest = "";
        public string Current = "";
        public string Url = "";
        public string Error = "";
    }

    // Check release metadata only. The user chooses whether to open the fork in a browser.
    public static class Updater
    {
        public const string Repository = "diatyo/Roblox-MultiHub";
        public const string LatestApi = "https://api.github.com/repos/" + Repository + "/releases/latest";
        public const string ReleasesPage = "https://github.com/" + Repository + "/releases/latest";
        const string Exe = "RobloxMultiHub.exe";

        static readonly HttpClient Http = new HttpClient();
        static Updater()
        {
            Http.Timeout = TimeSpan.FromSeconds(12);
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("RobloxMultiHub-DesktopGrid");
        }

        public static string CurrentVersion()
        {
            var assembly = typeof(Updater).Assembly;
            var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            return version == null ? assembly.GetName().Version.ToString() : version.InformationalVersion;
        }

        // Compare the numeric GUI run after the three base components (gui.10 > gui.9).
        // A plain source build has revision zero.
        static Version Parse(string version)
        {
            Match m = Regex.Match((version ?? "").Trim(),
                @"\A[vV]?([0-9]+\.[0-9]+\.[0-9]+)(?:(?:-gui\.|\.)([0-9]+))?\z");
            if (!m.Success) return null;
            Version parsed;
            string revision = m.Groups[2].Success ? m.Groups[2].Value : "0";
            return Version.TryParse(m.Groups[1].Value + "." + revision, out parsed) ? parsed : null;
        }

        public static bool IsNewer(string latest, string current)
        {
            Version a = Parse(latest), b = Parse(current);
            return a != null && b != null && a.CompareTo(b) > 0;
        }

        public static UpdateInfo ReadRelease(string json, string current)
        {
            var info = new UpdateInfo { Current = current, Url = ReleasesPage };
            object release = Json.Parse(json);
            string tag = Json.Str(release, "tag_name").Trim();
            if (Json.Bool(release, "draft") || Json.Bool(release, "prerelease") ||
                Parse(tag) == null || Parse(current) == null)
            {
                info.Error = "Could not identify a stable release of " + Repository + ".";
                return info;
            }

            // Never pass a URL supplied by a response to the Windows shell.
            info.Latest = tag.TrimStart('v', 'V');
            var assets = Json.Arr(Json.Get(release, "assets"));
            if (!assets.Exists(a => Json.Str(a, "name") == Exe && Json.Str(a, "state") == "uploaded"))
            {
                info.Error = "The latest release of " + Repository + " has no Windows EXE yet.";
                return info;
            }
            info.Available = IsNewer(info.Latest, info.Current);
            return info;
        }

        public static async Task<UpdateInfo> Check()
        {
            string current = CurrentVersion();
            try
            {
                string json = await Http.GetStringAsync(LatestApi);
                return ReadRelease(json, current);
            }
            catch (Exception ex)
            {
                Log.Error("Updater", ex);
                return new UpdateInfo { Current = current, Url = ReleasesPage, Error = ex.Message };
            }
        }
    }
}
