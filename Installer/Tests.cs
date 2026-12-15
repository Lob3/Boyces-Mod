using System;
using System.IO;
using BoycesModSetup;

// This console harness calls the exact packaged installer library, never its
// desktop entry point. Each run uses a fresh scratch directory beside the build.
internal static class Tests
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    private static int Main(string[] args)
    {
        try
        {
            var work = new DirectoryInfo(args[0]);
            string expected = args[1];
            Check(work.Parent.Name.StartsWith("test-installer") && work.Name.Length == 12
                && work.FullName == new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory).Parent.Parent.FullName,
                "Test directory must be a fresh installer scratch folder.");
            string root = Path.Combine(work.FullName, "Custom data", "profiles");
            Check(!Directory.Exists(root), "The scratch folder must be new.");
            string name = ProfileInstaller.Install(root, out bool created);
            Check(created && name == expected, "First install failed.");
            string profile = Path.Combine(root, name);
            string dll = Path.Combine(profile, @"BepInEx\plugins\Unknown-BoycesMod\BoycesMod\BoycesMod.dll");
            Check(File.Exists(dll) && Directory.GetFiles(profile, "*.dll", SearchOption.AllDirectories).Length == 22,
                "Missing binaries.");
            Check(File.Exists(Path.Combine(profile, "mods.yml")) && ProfileInstaller.Notices().Contains("https://github.com/"),
                "Missing metadata or notices.");
            string config = Path.Combine(profile, @"BepInEx\config\FixPluginTypesSerialization.cfg");
            File.WriteAllText(config, "user settings");
            Check(ProfileInstaller.Install(root, out created) == expected && !created &&
                File.ReadAllText(config) == "user settings", "Rerunning reset the profile.");
            File.WriteAllText(dll, "changed");
            string partial = Directory.CreateDirectory(Path.Combine(root, expected + " 2")).FullName;
            string keep = Path.Combine(partial, "keep.txt");
            File.WriteAllText(keep, "keep");
            string recovery = ProfileInstaller.Install(root, out created);
            Check(created && recovery == expected + " 3" && File.ReadAllText(keep) == "keep" &&
                File.ReadAllText(dll) == "changed", "Existing data was not preserved.");
            Check(ProfileInstaller.Install(root, out created) == recovery && !created, "Rerun duplicated recovery.");
            string blocked = Path.Combine(work.FullName, "blocked");
            File.WriteAllText(blocked, "preserve");
            try
            {
                ProfileInstaller.Install(blocked, out created);
                throw new InvalidOperationException("Invalid destination unexpectedly succeeded.");
            }
            catch (IOException) { }
            Check(File.ReadAllText(blocked) == "preserve" &&
                Directory.GetDirectories(work.FullName, ".boyces-*", SearchOption.AllDirectories).Length == 0,
                "Failed installation left staging data or changed the destination.");
            Console.WriteLine("Passed fresh install, notices, config, rerun, partial profile, changed DLL, recovery and cleanup.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}
