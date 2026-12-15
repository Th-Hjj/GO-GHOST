using System;
using System.IO;
using UnityEngine;

namespace GoGhost.Duel
{
    // The 1.0.0 players used the template publisher. Never modify the old location.
    public static class DesktopSaveMigration
    {
        public static void ImportOnce()
        {
#if !UNITY_EDITOR && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX)
            const string marker = "migration.defaultCompany.1";
            if (PlayerPrefs.HasKey(marker)) return;
            try
            {
                CopySlot(PreviousFolder(), Application.persistentDataPath);
                string[] keys = { "master", "music", "effects", "voice", "fullscreen", "vsync", "reduceFlashing", "noticeSeen", "width", "height" };
                foreach (string setting in keys) CopyPreference("settings." + setting, false);
                for (int i = 0; i < GameSettings.BindingNames.Length; ++i) CopyPreference("settings.binding." + i, true);
                CopyPreference("progress.cleared", false);
                PlayerPrefs.SetInt(marker, 1);
                PlayerPrefs.Save();
            }
            catch (Exception e) { Debug.LogWarning("Could not finish importing previous settings and save: " + e.Message); }
#endif
        }

        public static void CopySlot(string old, string current)
        {
            string source = Path.Combine(old, "Save"), target = Path.Combine(current, "Save");
            // Leave even an empty new Save directory alone. A cleared game stays cleared.
            if (Directory.Exists(target) || (!File.Exists(Path.Combine(source, "save.json"))
                && !File.Exists(Path.Combine(source, "save.json.bak")))) return;
            var stage = Directory.CreateDirectory(Path.Combine(current, "Import-" + Guid.NewGuid().ToString("N")));
            foreach (var name in new[] { "save.json", "save.json.bak", "face.png" })
            {
                var file = Path.Combine(source, name);
                if (File.Exists(file)) File.Copy(file, Path.Combine(stage.FullName, name));
            }
            Directory.Move(stage.FullName, target);
        }

#if !UNITY_EDITOR && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX)
        internal static string PreviousFolder()
        {
#if UNITY_STANDALONE_WIN
            string localLow = Directory.GetParent(Application.persistentDataPath).Parent.FullName;
            return Path.Combine(localLow, "DefaultCompany", "GO GHOST");
#else
            var support = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support");
            var old = Path.Combine(support, "DefaultCompany", "GO GHOST");
            return Directory.Exists(Path.Combine(old, "Save")) ? old : Path.Combine(support, "unity.DefaultCompany.GO GHOST");
#endif
        }

        static void CopyPreference(string key, bool binding)
        {
            if (PlayerPrefs.HasKey(key)) return;
            string value = ReadOldPreference(key);
            if (string.IsNullOrEmpty(value)) return;
            if (!binding && int.TryParse(value, out int number)) PlayerPrefs.SetInt(key, number);
            if (binding && (value.StartsWith("<Keyboard>/", StringComparison.Ordinal)
                || value.StartsWith("<Mouse>/", StringComparison.Ordinal))) PlayerPrefs.SetString(key, value);
        }
#endif

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [System.Runtime.InteropServices.DllImport("advapi32.dll", ExactSpelling = true, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int RegGetValueW(IntPtr root, string path, string name, uint flags, out uint type, byte[] data, ref uint size);

        static string ReadOldPreference(string key)
        {
            uint hash = 5381;
            foreach (char c in key) hash = unchecked(hash * 33 ^ c);
            var data = new byte[512];
            uint size = (uint)data.Length;
            int result = RegGetValueW(new IntPtr(unchecked((int)0x80000001)), @"Software\DefaultCompany\GO GHOST",
                key + "_h" + hash, 0xffff, out uint type, data, ref size);
            if (result != 0) return null;
            if (type == 4 && size == 4) return BitConverter.ToInt32(data, 0).ToString();
            return (type == 1 ? System.Text.Encoding.Unicode : System.Text.Encoding.UTF8)
                .GetString(data, 0, (int)size).TrimEnd('\0');
        }
#elif UNITY_STANDALONE_OSX
        static string ReadOldPreference(string key)
        {
            // Read the old bundle's settings using the system preferences domain.
            // Only fixed keys from the allowlist above are passed to defaults.
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "/usr/bin/defaults", Arguments = "read com.DefaultCompany.2D-URP " + key,
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
            });
            string value = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();
            return process.ExitCode == 0 ? value : null;
        }
#endif
    }
}
