using System;
using RobloxMultiHub;

internal static class UpdaterTests
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static string Sample(string tag)
    {
        return "{\"tag_name\":\"" + tag + "\",\"html_url\":\"https://example.invalid/other\"," +
            "\"prerelease\":false,\"draft\":false,\"assets\":[{\"name\":\"RobloxMultiHub.exe\",\"state\":\"uploaded\"}]}";
    }

    static void Main(string[] args)
    {
        const string page = "https://github.com/diatyo/Roblox-MultiHub/releases/latest";
        Check(Updater.LatestApi == "https://api.github.com/repos/diatyo/Roblox-MultiHub/releases/latest", "Wrong API");
        Check(Updater.ReleasesPage == page, "Wrong release page");
        string installed = Updater.CurrentVersion();
        if (args.Length != 0) Check(installed == args[0], "Wrong EXE version: " + installed);
        var same = Updater.ReadRelease(Sample("v" + installed), installed);
        Check(!same.Available && same.Error == "", "Re-offered current build");

        const string current = "1.4.8-gui.9";
        string json = Sample("v1.4.8-gui.10");
        var next = Updater.ReadRelease(json, current);
        Check(next.Available && next.Url == page && next.Latest == "1.4.8-gui.10", "Wrong fork update");
        Check(!Updater.IsNewer(current, next.Latest), "Offered downgrade");
        Check(Updater.IsNewer(current, "1.4.8"), "Missed source build");
        Check(Updater.IsNewer(current, "1.4.8.0"), "Missed legacy build");
        Check(Updater.IsNewer("v1.4.9-gui.1", current), "Base version did not advance");
        Check(!Updater.IsNewer("v1.4.7-gui.99", current), "Older base version");
        foreach (string bad in new[] {
            Sample("not-a-version"), Sample("v1.4.8-gui.10-beta"),
            json.Replace("false", "true"), json.Replace("uploaded", "new"),
            json.Replace("RobloxMultiHub.exe", "other.exe"), "{}" })
        {
            var result = Updater.ReadRelease(bad, current);
            Check(!result.Available && result.Error.Length > 0, "Invalid release accepted");
        }
        Console.WriteLine("PASS: fork endpoint, release validation, version order and installed EXE v" + installed);
    }
}
