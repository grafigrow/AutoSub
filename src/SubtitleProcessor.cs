using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace AutoSub
{
    public static class SubtitleProcessor
    {
        private static readonly Regex RxTimeLine = new Regex(
            @"^(\d{1,2}):(\d{2}):(\d{2})[,.](\d{3})\s*-->\s*(\d{1,2}):(\d{2}):(\d{2})[,.](\d{3})(.*)$",
            RegexOptions.Compiled
        );
        private static readonly Regex RxSdhBracket = new Regex(@"\[[^\]]+\]|\([^\)]+\)", RegexOptions.Compiled);
        private static readonly Regex RxHtmlTag = new Regex(@"<[^>]+>", RegexOptions.Compiled);

        /// <summary>
        /// Official OpenSubtitles 64-bit file hash: fileSize + 64KB head uint64 sum + 64KB tail uint64 sum.
        /// </summary>
        public static string ComputeOpenSubtitlesHash(string filePath)
        {
            const int chunkSize = 65536;
            FileInfo fi = new FileInfo(filePath);
            if (!fi.Exists) return "";
            long fileSize = fi.Length;
            if (fileSize < chunkSize * 2)
            {
                return "";
            }

            ulong hash = (ulong)fileSize;
            byte[] buf = new byte[chunkSize];

            using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                int readHead = fs.Read(buf, 0, chunkSize);
                for (int i = 0; i + 7 < readHead; i += 8)
                {
                    hash = unchecked(hash + BitConverter.ToUInt64(buf, i));
                }

                fs.Seek(Math.Max(0L, fileSize - chunkSize), SeekOrigin.Begin);
                int readTail = fs.Read(buf, 0, chunkSize);
                for (int i = 0; i + 7 < readTail; i += 8)
                {
                    hash = unchecked(hash + BitConverter.ToUInt64(buf, i));
                }
            }

            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        public static string ShiftSrtTimestamps(string srtContent, int offsetMs)
        {
            if (string.IsNullOrEmpty(srtContent)) return srtContent;
            string[] lines = srtContent.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            StringBuilder sb = new StringBuilder();

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                Match m = RxTimeLine.Match(line.Trim());
                if (m.Success)
                {
                    long t1 = ParseMs(m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value, m.Groups[4].Value) + offsetMs;
                    long t2 = ParseMs(m.Groups[5].Value, m.Groups[6].Value, m.Groups[7].Value, m.Groups[8].Value) + offsetMs;
                    if (t1 < 0) t1 = 0;
                    if (t2 < t1) t2 = t1 + 500;
                    sb.Append(FormatMs(t1)).Append(" --> ").Append(FormatMs(t2)).Append(m.Groups[9].Value).AppendLine();
                }
                else
                {
                    sb.AppendLine(line);
                }
            }
            return sb.ToString();
        }

        public static string CleanSdhTags(string srtContent)
        {
            if (string.IsNullOrEmpty(srtContent)) return srtContent;
            string norm = srtContent.Replace("\r\n", "\n").Replace("\r", "\n").Trim();
            string[] blocks = Regex.Split(norm, @"\n{2,}");
            List<string> kept = new List<string>();
            int index = 1;

            foreach (string rawBlock in blocks)
            {
                string[] lines = rawBlock.Split('\n');
                if (lines.Length < 2) continue;

                int timeLineIdx = -1;
                for (int i = 0; i < Math.Min(lines.Length, 3); i++)
                {
                    if (RxTimeLine.IsMatch(lines[i].Trim())) { timeLineIdx = i; break; }
                }
                if (timeLineIdx < 0) continue;

                string timeLine = lines[timeLineIdx].Trim();
                List<string> textLines = new List<string>();
                for (int i = timeLineIdx + 1; i < lines.Length; i++)
                {
                    string cleaned = RxSdhBracket.Replace(lines[i], "");
                    cleaned = RxHtmlTag.Replace(cleaned, "");
                    cleaned = cleaned.Replace("♪", "").Replace("♫", "").Trim();
                    cleaned = Regex.Replace(cleaned, @"\s{2,}", " ").Trim();
                    if (!string.IsNullOrEmpty(cleaned) && cleaned != "-" && cleaned != ":")
                    {
                        textLines.Add(cleaned);
                    }
                }

                if (textLines.Count > 0)
                {
                    StringBuilder b = new StringBuilder();
                    b.AppendLine(index.ToString(CultureInfo.InvariantCulture));
                    b.AppendLine(timeLine);
                    foreach (string tl in textLines) b.AppendLine(tl);
                    kept.Add(b.ToString().TrimEnd());
                    index++;
                }
            }

            return string.Join(Environment.NewLine + Environment.NewLine, kept.ToArray()) + Environment.NewLine;
        }

        public static string SaveSubtitleCleanly(string videoPath, string iso639_2, byte[] utf8Bytes, bool hideFiles)
        {
            string dir = Path.GetDirectoryName(videoPath);
            string name = Path.GetFileNameWithoutExtension(videoPath);
            string langTag = MapIso3ToIso2(iso639_2);
            string primary = Path.Combine(dir, name + "." + langTag + ".srt");
            string fallback = Path.Combine(dir, name + ".srt");

            WriteSrtNormalized(primary, utf8Bytes);
            if (hideFiles) HideFile(primary); else UnhideFile(primary);

            // Also write plain <movie>.srt when saving default English so legacy players (WMP) auto-load too
            if (langTag == "en")
            {
                WriteSrtNormalized(fallback, utf8Bytes);
                if (hideFiles) HideFile(fallback); else UnhideFile(fallback);
            }
            return primary;
        }

        private static void WriteSrtNormalized(string path, byte[] rawBytes)
        {
            // Ensure clean UTF-8 without BOM clutter issues across VLC / MPC-HC / FFmpeg
            string text;
            try
            {
                text = new UTF8Encoding(false, true).GetString(rawBytes);
            }
            catch
            {
                text = Encoding.GetEncoding(1252).GetString(rawBytes);
            }

            if (File.Exists(path))
            {
                UnhideFile(path);
            }
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }

        public static void HideFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    FileAttributes attr = File.GetAttributes(path);
                    File.SetAttributes(path, attr | FileAttributes.Hidden);
                }
            }
            catch { }
        }

        public static void UnhideFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    FileAttributes attr = File.GetAttributes(path);
                    File.SetAttributes(path, attr & ~FileAttributes.Hidden);
                }
            }
            catch { }
        }

        public static int ToggleVisibilityInFolder(string folder, bool hide)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return 0;
            int count = 0;
            foreach (string f in Directory.GetFiles(folder, "*.srt"))
            {
                if (hide) HideFile(f); else UnhideFile(f);
                count++;
            }
            return count;
        }

        private static string MapIso3ToIso2(string iso3)
        {
            string s = (iso3 ?? "eng").ToLowerInvariant();
            if (s == "eng" || s == "en") return "en";
            if (s == "ara" || s == "ar") return "ar";
            if (s == "spa" || s == "es") return "es";
            if (s == "fre" || s == "fra" || s == "fr") return "fr";
            if (s == "ger" || s == "deu" || s == "de") return "de";
            if (s == "hin" || s == "hi") return "hi";
            if (s == "ben" || s == "bn") return "bn";
            if (s == "por" || s == "pt") return "pt";
            if (s == "tur" || s == "tr") return "tr";
            if (s == "jpn" || s == "ja") return "ja";
            if (s == "kor" || s == "ko") return "ko";
            if (s == "ind" || s == "id") return "id";
            if (s == "ita" || s == "it") return "it";
            return s.Length >= 2 ? s.Substring(0, 2) : "en";
        }

        private static long ParseMs(string hh, string mm, string ss, string ms)
        {
            return (long.Parse(hh) * 3600L + long.Parse(mm) * 60L + long.Parse(ss)) * 1000L + long.Parse(ms);
        }

        private static string FormatMs(long totalMs)
        {
            long hh = totalMs / 3600000L;
            totalMs %= 3600000L;
            long mm = totalMs / 60000L;
            totalMs %= 60000L;
            long ss = totalMs / 1000L;
            long ms = totalMs % 1000L;
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00},{3:000}", hh, mm, ss, ms);
        }
    }
}
