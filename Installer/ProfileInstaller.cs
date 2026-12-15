using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace BoycesModSetup
{
    public static class ProfileInstaller
    {
        private static Stream OpenPackage() =>
            typeof(ProfileInstaller).Assembly.GetManifestResourceStream("profile.zip");

        private static string Digest(Stream stream)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
        }

        // Only unpack regular files under the versioned profile. Documentation
        // and licenses remain accessible in the installer through Notices().
        private static Dictionary<string, string> Unpack(ZipArchive package, string stage)
        {
            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string prefix = Build.Profile + "/";
            foreach (var entry in package.Entries)
            {
                if (!entry.FullName.StartsWith(prefix, StringComparison.Ordinal)) continue;
                string name = entry.FullName.Substring(prefix.Length);
                foreach (string part in name.Split('/'))
                    if (part.Length == 0 || part.EndsWith(".") || part.EndsWith(" ") ||
                        part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                        throw new InvalidDataException("The profile contains an invalid file name.");
                string target = Path.GetFullPath(Path.Combine(stage, name));
                if (!target.StartsWith(stage + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("A file points outside the profile.");
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                using (var source = entry.Open())
                using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write))
                    source.CopyTo(output);
                using (var source = entry.Open()) files.Add(name, Digest(source));
            }
            if (!files.ContainsKey("mods.yml") || !files.ContainsKey("winhttp.dll") ||
                !files.ContainsKey("BepInEx/core/BepInEx.dll") ||
                !files.ContainsKey("BepInEx/plugins/Unknown-BoycesMod/BoycesMod/BoycesMod.dll"))
                throw new InvalidDataException("The profile is missing required files.");
            return files;
        }

        private static bool Matches(string root, Dictionary<string, string> files, bool existing)
        {
            foreach (var file in files)
            {
                string path = Path.Combine(root, file.Key);
                if (!File.Exists(path)) return false;
                // BepInEx rewrites its own configuration after the first launch.
                if (existing && file.Key.StartsWith("BepInEx/config/", StringComparison.Ordinal)) continue;
                using (var stored = File.OpenRead(path))
                    if (Digest(stored) != file.Value) return false;
            }
            return true;
        }

        public static string Install(string profiles, out bool created)
        {
            created = false;
            if (string.IsNullOrWhiteSpace(profiles) || !Path.IsPathRooted(profiles))
                throw new ArgumentException("Choose the full path of your r2modman profiles folder.");
            var root = new DirectoryInfo(profiles);
            if (root.Parent == null) throw new ArgumentException("Choose a profiles folder inside a drive.");
            // Never expose a half-written profile to the manager. Only this
            // invocation's private staging directory is eligible for cleanup.
            string stage = Path.Combine(root.Parent.FullName, ".boyces-" + Path.GetRandomFileName());
            using (var data = OpenPackage())
            {
                if (data == null || Digest(data) != Build.Sha256)
                    throw new InvalidDataException("The installer is damaged. Download a fresh copy.");
                data.Position = 0;
                using (var package = new ZipArchive(data, ZipArchiveMode.Read))
                {
                    if (Directory.Exists(stage)) throw new IOException("The temporary location is already in use.");
                    Directory.CreateDirectory(stage);
                    try
                    {
                        var files = Unpack(package, stage);
                        if (!Matches(stage, files, false))
                            throw new IOException("The extracted files failed verification.");
                        root.Create();
                        for (int i = 1; i <= 99; i++)
                        {
                            string name = Build.Profile + (i == 1 ? "" : " " + i);
                            string target = Path.Combine(root.FullName, name);
                            foreach (string file in files.Keys)
                                if (Path.Combine(target, file).Length >= 260)
                                    throw new PathTooLongException("Choose a shorter r2modman data directory.");
                            if (File.Exists(target)) continue;
                            if (Directory.Exists(target))
                            {
                                if (Matches(target, files, true)) return name;
                                continue;
                            }
                            Directory.Move(stage, target);
                            created = true;
                            return name;
                        }
                        throw new IOException("All available profile names are in use.");
                    }
                    finally
                    {
                        if (!created && Directory.Exists(stage)) Directory.Delete(stage, true);
                    }
                }
            }
        }

        public static string Notices()
        {
            var text = new StringBuilder();
            using (var package = new ZipArchive(OpenPackage(), ZipArchiveMode.Read))
                foreach (var entry in package.Entries)
                    if ((entry.FullName.StartsWith("Third-party notices/") && entry.FullName.EndsWith(".txt"))
                        || entry.FullName.EndsWith("/CREDITS.md"))
                    {
                        text.AppendLine(Path.GetFileNameWithoutExtension(entry.Name)).AppendLine();
                        using (var reader = new StreamReader(entry.Open()))
                            text.AppendLine(reader.ReadToEnd()).AppendLine();
                    }
            return text.ToString().Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
        }
    }
}
