using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace AutoSub
{
    public class SubtitleCandidate
    {
        public string Title { get; set; }
        public string ReleaseName { get; set; }
        public string LanguageIso3 { get; set; }
        public string MatchType { get; set; }
        public int Downloads { get; set; }
        public int Score { get; set; }
        public string DownloadUrl { get; set; }
        public string FileId { get; set; }
        public bool IsV1Api { get; set; }
    }

    public static class SubtitleClient
    {
        static SubtitleClient()
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
            }
            catch { }
        }

        public static List<SubtitleCandidate> Search(string videoPath, ParsedVideoInfo parsed, string langIso3, string osV1ApiKey)
        {
            List<SubtitleCandidate> results = new List<SubtitleCandidate>();
            HashSet<string> seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string lang = string.IsNullOrEmpty(langIso3) ? "eng" : langIso3.ToLowerInvariant();
            string fileHash = (!string.IsNullOrEmpty(videoPath) && File.Exists(videoPath))
                ? SubtitleProcessor.ComputeOpenSubtitlesHash(videoPath)
                : "";
            long fileSize = (!string.IsNullOrEmpty(videoPath) && File.Exists(videoPath))
                ? new FileInfo(videoPath).Length
                : 0;

            // 1. Optional user-supplied OpenSubtitles.com REST v1 API Key
            if (!string.IsNullOrEmpty(osV1ApiKey))
            {
                try
                {
                    SearchV1(parsed, fileHash, lang, osV1ApiKey, results, seenUrls);
                }
                catch { }
            }

            // 2. Exact OSDB Hash Search via public OpenSubtitles REST API
            if (!string.IsNullOrEmpty(fileHash) && fileSize > 0)
            {
                try
                {
                    string u = string.Format(
                        "https://rest.opensubtitles.org/search/moviehash-{0}/moviebytesize-{1}/sublanguageid-{2}",
                        fileHash, fileSize, Uri.EscapeDataString(lang)
                    );
                    QueryLegacyRest(u, "Exact File Hash", parsed, lang, 300, results, seenUrls);
                }
                catch { }
            }

            // 3. Metadata Query Search via public OpenSubtitles REST API
            try
            {
                string q = Uri.EscapeDataString((parsed.CleanTitle ?? "").ToLowerInvariant());
                string url;
                if (parsed.IsEpisode)
                {
                    url = string.Format(
                        "https://rest.opensubtitles.org/search/episode-{0}/query-{1}/season-{2}/sublanguageid-{3}",
                        parsed.Episode, q, parsed.Season, Uri.EscapeDataString(lang)
                    );
                }
                else
                {
                    url = string.Format(
                        "https://rest.opensubtitles.org/search/query-{0}/sublanguageid-{1}",
                        q, Uri.EscapeDataString(lang)
                    );
                }
                QueryLegacyRest(url, "Title Match", parsed, lang, 100, results, seenUrls);
            }
            catch { }

            results.Sort((a, b) => b.Score.CompareTo(a.Score));
            return results;
        }

        private static void QueryLegacyRest(string url, string matchTag, ParsedVideoInfo parsed, string lang, int baseScore, List<SubtitleCandidate> outList, HashSet<string> seen)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "TemporaryUserAgent";
            req.Timeout = 10000;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            string json;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                json = sr.ReadToEnd();
            }

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 8 * 1024 * 1024;
            object root = ser.DeserializeObject(json);
            object[] arr = root as object[];
            if (arr == null) return;

            string relLower = (parsed.ReleaseTag ?? "").ToLowerInvariant();
            foreach (object obj in arr)
            {
                IDictionary d = obj as IDictionary;
                if (d == null) continue;
                string dl = GetStr(d, "SubDownloadLink");
                string fname = GetStr(d, "SubFileName");
                if (string.IsNullOrEmpty(dl) || seen.Contains(dl)) continue;
                string fmt = GetStr(d, "SubFormat").ToLowerInvariant();
                if (!string.IsNullOrEmpty(fmt) && fmt != "srt") continue;

                seen.Add(dl);
                int dlCount = 0;
                int.TryParse(GetStr(d, "SubDownloadsCnt"), out dlCount);
                string rel = GetStr(d, "MovieReleaseName");
                if (string.IsNullOrEmpty(rel)) rel = fname;

                int score = baseScore + Math.Min(80, dlCount / 500);
                if (!string.IsNullOrEmpty(relLower))
                {
                    string candLower = (rel + " " + fname).ToLowerInvariant();
                    if (candLower.Contains("1080p") && relLower.Contains("1080p")) score += 45;
                    if (candLower.Contains("720p") && relLower.Contains("720p")) score += 40;
                    if ((candLower.Contains("web") && relLower.Contains("web")) || (candLower.Contains("bluray") && relLower.Contains("bluray"))) score += 40;
                }

                outList.Add(new SubtitleCandidate
                {
                    Title = fname,
                    ReleaseName = rel,
                    LanguageIso3 = lang,
                    MatchType = matchTag,
                    Downloads = dlCount,
                    Score = score,
                    DownloadUrl = dl,
                    IsV1Api = false
                });
                if (outList.Count >= 30) break;
            }
        }

        private static void SearchV1(ParsedVideoInfo parsed, string hash, string lang, string apiKey, List<SubtitleCandidate> outList, HashSet<string> seen)
        {
            string l2 = lang.Length >= 2 ? lang.Substring(0, 2) : "en";
            if (lang == "fre" || lang == "fra") l2 = "fr";
            if (lang == "ger" || lang == "deu") l2 = "de";

            StringBuilder ub = new StringBuilder("https://api.opensubtitles.com/api/v1/subtitles?languages=" + Uri.EscapeDataString(l2));
            if (!string.IsNullOrEmpty(hash)) ub.Append("&moviehash=").Append(hash);
            if (!string.IsNullOrEmpty(parsed.CleanTitle)) ub.Append("&query=").Append(Uri.EscapeDataString(parsed.CleanTitle));
            if (parsed.IsEpisode) ub.Append("&season_number=").Append(parsed.Season).Append("&episode_number=").Append(parsed.Episode);

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(ub.ToString());
            req.UserAgent = "AutoSub v2.0";
            req.Headers["Api-Key"] = apiKey.Trim();
            req.Timeout = 10000;

            string json;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                json = sr.ReadToEnd();
            }

            JavaScriptSerializer ser = new JavaScriptSerializer();
            IDictionary root = ser.DeserializeObject(json) as IDictionary;
            if (root == null || !root.Contains("data")) return;
            object[] arr = root["data"] as object[];
            if (arr == null) return;

            foreach (object obj in arr)
            {
                IDictionary item = obj as IDictionary;
                if (item == null || !item.Contains("attributes")) continue;
                IDictionary attr = item["attributes"] as IDictionary;
                if (attr == null || !attr.Contains("files")) continue;
                object[] files = attr["files"] as object[];
                if (files == null || files.Length == 0) continue;
                IDictionary firstFile = files[0] as IDictionary;
                if (firstFile == null) continue;
                string fid = GetStr(firstFile, "file_id");
                if (string.IsNullOrEmpty(fid)) continue;

                string key = "v1:" + fid;
                if (seen.Contains(key)) continue;
                seen.Add(key);

                int dlCount = 0;
                int.TryParse(GetStr(attr, "download_count"), out dlCount);
                string rel = GetStr(attr, "release");
                string fn = GetStr(firstFile, "file_name");

                outList.Add(new SubtitleCandidate
                {
                    Title = string.IsNullOrEmpty(fn) ? (rel + ".srt") : fn,
                    ReleaseName = string.IsNullOrEmpty(rel) ? fn : rel,
                    LanguageIso3 = lang,
                    MatchType = "OpenSubtitles API v1",
                    Downloads = dlCount,
                    Score = 400 + Math.Min(80, dlCount / 500),
                    DownloadUrl = apiKey.Trim(),
                    FileId = fid,
                    IsV1Api = true
                });
            }
        }

        public static byte[] DownloadSubtitle(SubtitleCandidate cand)
        {
            if (cand.IsV1Api)
            {
                HttpWebRequest dlReq = (HttpWebRequest)WebRequest.Create("https://api.opensubtitles.com/api/v1/download");
                dlReq.Method = "POST";
                dlReq.ContentType = "application/json";
                dlReq.UserAgent = "AutoSub v2.0";
                dlReq.Headers["Api-Key"] = cand.DownloadUrl;
                dlReq.Timeout = 10000;
                byte[] body = Encoding.UTF8.GetBytes("{\"file_id\":" + cand.FileId + "}");
                using (Stream rs = dlReq.GetRequestStream()) rs.Write(body, 0, body.Length);

                string json;
                using (HttpWebResponse resp = (HttpWebResponse)dlReq.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    json = sr.ReadToEnd();
                }
                IDictionary d = new JavaScriptSerializer().DeserializeObject(json) as IDictionary;
                string link = GetStr(d, "link");
                if (string.IsNullOrEmpty(link)) throw new InvalidOperationException("No download URL returned from OpenSubtitles v1 API.");
                return FetchRawBytes(link, false);
            }

            return FetchRawBytes(cand.DownloadUrl, cand.DownloadUrl.EndsWith(".gz", StringComparison.OrdinalIgnoreCase));
        }

        private static byte[] FetchRawBytes(string url, bool gunzip)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "TemporaryUserAgent";
            req.Timeout = 15000;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (MemoryStream ms = new MemoryStream())
            {
                s.CopyTo(ms);
                byte[] raw = ms.ToArray();
                if (gunzip || (raw.Length >= 2 && raw[0] == 0x1F && raw[1] == 0x8B))
                {
                    using (MemoryStream inMs = new MemoryStream(raw))
                    using (GZipStream gz = new GZipStream(inMs, CompressionMode.Decompress))
                    using (MemoryStream outMs = new MemoryStream())
                    {
                        gz.CopyTo(outMs);
                        return outMs.ToArray();
                    }
                }
                return raw;
            }
        }

        private static string GetStr(IDictionary d, string key)
        {
            if (d == null || !d.Contains(key) || d[key] == null) return "";
            return d[key].ToString();
        }
    }
}
