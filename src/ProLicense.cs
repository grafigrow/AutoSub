using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace AutoSub
{
    public static class ProLicense
    {
        private static readonly byte[] SigningSecret = Encoding.UTF8.GetBytes("GrafiGrow::AutoSubPro::v2::OfflineHMAC::2026");

        public static bool IsStoreEdition
        {
            get
            {
#if STORE_EDITION
                return true;
#else
                return false;
#endif
            }
        }

        public static string GenerateKey(string batchSeed)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] seedBytes = sha.ComputeHash(Encoding.UTF8.GetBytes(batchSeed ?? Guid.NewGuid().ToString("N")));
                string p1 = ToHex2(seedBytes[0], seedBytes[1]);
                string p2 = ToHex2(seedBytes[2], seedBytes[3]);
                string payload = "ASPRO-" + p1 + "-" + p2;
                string tag = ComputeTag(payload);
                return payload + "-" + tag;
            }
        }

        public static bool VerifyKey(string rawKey)
        {
            if (string.IsNullOrEmpty(rawKey)) return false;
            string norm = rawKey.Trim().ToUpperInvariant();
            string[] parts = norm.Split('-');
            if (parts.Length != 4 || parts[0] != "ASPRO") return false;
            if (parts[1].Length != 4 || parts[2].Length != 4 || parts[3].Length != 6) return false;
            string payload = "ASPRO-" + parts[1] + "-" + parts[2];
            string expected = ComputeTag(payload);
            return string.Equals(parts[3], expected, StringComparison.OrdinalIgnoreCase);
        }

        private static string ComputeTag(string payload)
        {
            using (HMACSHA256 hmac = new HMACSHA256(SigningSecret))
            {
                byte[] mac = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
                return string.Format("{0:X2}{1:X2}{2:X2}", mac[0], mac[1], mac[2]);
            }
        }

        private static string ToHex2(byte a, byte b)
        {
            return string.Format("{0:X2}{1:X2}", a, b);
        }
    }

    public class AppSettings
    {
        public string LanguageIso3 = "eng";
        public bool AutoHideSrt = true;
        public bool EmbedIntoVideo = false;
        public bool CleanSdh = false;
        public string OpenSubtitlesApiKey = "";
        public string ProLicenseKey = "";

        public bool HasProAccess
        {
            get
            {
                if (ProLicense.IsStoreEdition) return false;
                return ProLicense.VerifyKey(ProLicenseKey);
            }
        }
    }

    public static class SettingsStore
    {
        public static string GetSettingsPath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GrafiGrow", "AutoSub", "settings.ini"
            );
        }

        public static AppSettings Load(string customPath)
        {
            AppSettings s = new AppSettings();
            string path = string.IsNullOrEmpty(customPath) ? GetSettingsPath() : customPath;
            try
            {
                if (!File.Exists(path)) return s;
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    if (k == "LanguageIso3") s.LanguageIso3 = v;
                    else if (k == "AutoHideSrt") bool.TryParse(v, out s.AutoHideSrt);
                    else if (k == "EmbedIntoVideo") bool.TryParse(v, out s.EmbedIntoVideo);
                    else if (k == "CleanSdh") bool.TryParse(v, out s.CleanSdh);
                    else if (k == "OpenSubtitlesApiKey") s.OpenSubtitlesApiKey = v;
                    else if (k == "ProLicenseKey") s.ProLicenseKey = v;
                }
            }
            catch { }
            return s;
        }

        public static void Save(AppSettings s, string customPath)
        {
            string path = string.IsNullOrEmpty(customPath) ? GetSettingsPath() : customPath;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("LanguageIso3=" + (s.LanguageIso3 ?? "eng"));
                sb.AppendLine("AutoHideSrt=" + s.AutoHideSrt);
                sb.AppendLine("EmbedIntoVideo=" + s.EmbedIntoVideo);
                sb.AppendLine("CleanSdh=" + s.CleanSdh);
                sb.AppendLine("OpenSubtitlesApiKey=" + (s.OpenSubtitlesApiKey ?? ""));
                sb.AppendLine("ProLicenseKey=" + (s.ProLicenseKey ?? ""));
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }
    }
}
