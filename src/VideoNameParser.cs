using System;
using System.IO;
using System.Text.RegularExpressions;

namespace AutoSub
{
    public class ParsedVideoInfo
    {
        public string RawFileName { get; set; }
        public string CleanTitle { get; set; }
        public int? Year { get; set; }
        public bool IsEpisode { get; set; }
        public int Season { get; set; }
        public int Episode { get; set; }
        public string ReleaseTag { get; set; }
    }

    public static class VideoNameParser
    {
        private static readonly Regex RxEpisodeStd = new Regex(@"[.\s_-][Ss](\d{1,2})[Ee](\d{1,2})\b|^[Ss](\d{1,2})[Ee](\d{1,2})\b", RegexOptions.Compiled);
        private static readonly Regex RxEpisodeAlt = new Regex(@"[.\s_-](\d{1,2})x(\d{2})\b", RegexOptions.Compiled);
        private static readonly Regex RxYear = new Regex(@"[\(\[\.\s_-]((19|20)\d{2})[\)\]\.\s_-]", RegexOptions.Compiled);
        private static readonly Regex RxNoise = new Regex(@"\b(2160p|1080p|720p|480p|4k|uhd|hdr|dv|bluray|brrip|bdrip|webrip|web-dl|web|hdtv|x264|x265|hevc|h\.?264|h\.?265|aac|ac3|dts|ddp5\.?1|atmos|10bit|repack|proper|extended|unrated|yts|yify|rarbg|sparks|galaxyrg|etrg|tgx|psa)\b.*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static ParsedVideoInfo Parse(string filePathOrName)
        {
            string baseName = Path.GetFileNameWithoutExtension(filePathOrName ?? "");
            ParsedVideoInfo info = new ParsedVideoInfo();
            info.RawFileName = baseName;
            string work = baseName;

            Match epMatch = RxEpisodeStd.Match(work);
            if (epMatch.Success)
            {
                info.IsEpisode = true;
                string sStr = !string.IsNullOrEmpty(epMatch.Groups[1].Value) ? epMatch.Groups[1].Value : epMatch.Groups[3].Value;
                string eStr = !string.IsNullOrEmpty(epMatch.Groups[2].Value) ? epMatch.Groups[2].Value : epMatch.Groups[4].Value;
                int s = 1, e = 1;
                int.TryParse(sStr, out s);
                int.TryParse(eStr, out e);
                info.Season = s;
                info.Episode = e;
                info.ReleaseTag = work.Substring(epMatch.Index + epMatch.Length).Trim(' ', '.', '-', '_');
                work = work.Substring(0, epMatch.Index);
            }
            else
            {
                Match alt = RxEpisodeAlt.Match(work);
                if (alt.Success)
                {
                    info.IsEpisode = true;
                    int s = 1, e = 1;
                    int.TryParse(alt.Groups[1].Value, out s);
                    int.TryParse(alt.Groups[2].Value, out e);
                    info.Season = s;
                    info.Episode = e;
                    info.ReleaseTag = work.Substring(alt.Index + alt.Length).Trim(' ', '.', '-', '_');
                    work = work.Substring(0, alt.Index);
                }
            }

            Match ym = RxYear.Match(work + " ");
            if (ym.Success)
            {
                int yr = 0;
                if (int.TryParse(ym.Groups[1].Value, out yr)) info.Year = yr;
                if (!info.IsEpisode && ym.Index > 1)
                {
                    if (string.IsNullOrEmpty(info.ReleaseTag))
                        info.ReleaseTag = work.Substring(Math.Min(work.Length, ym.Index + ym.Length - 1)).Trim(' ', '.', '-', '_');
                    work = work.Substring(0, ym.Index);
                }
                else
                {
                    work = RxYear.Replace(work + " ", " ").Trim();
                }
            }

            work = work.Replace('.', ' ').Replace('_', ' ');
            work = RxNoise.Replace(work, "");
            work = Regex.Replace(work, @"[\[\(\{].*?[\]\)\}]", " ");
            work = Regex.Replace(work, @"\s+", " ").Trim(' ', '-', '.');

            info.CleanTitle = string.IsNullOrEmpty(work) ? baseName : work;
            return info;
        }
    }
}
