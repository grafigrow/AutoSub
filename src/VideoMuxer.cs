using System;
using System.Diagnostics;
using System.IO;

namespace AutoSub
{
    public static class VideoMuxer
    {
        public static string FindFfmpeg()
        {
            string localBin = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GrafiGrow", "AutoSub", "bin", "ffmpeg.exe"
            );
            if (File.Exists(localBin)) return localBin;

            string appLocal = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
            if (File.Exists(appLocal)) return appLocal;

            string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in pathEnv.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    string candidate = Path.Combine(dir.Trim(), "ffmpeg.exe");
                    if (File.Exists(candidate)) return candidate;
                }
                catch { }
            }

            try
            {
                string wingetRoot = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Microsoft", "WinGet", "Packages"
                );
                if (Directory.Exists(wingetRoot))
                {
                    string[] hits = Directory.GetFiles(wingetRoot, "ffmpeg.exe", SearchOption.AllDirectories);
                    if (hits.Length > 0) return hits[0];
                }
            }
            catch { }

            return null;
        }

        /// <summary>
        /// Losslessly injects UTF-8 SRT subtitle track inside MKV or MP4 (no video re-encode) and optionally deletes external .srt files.
        /// </summary>
        public static string EmbedSubtitleIntoVideo(string videoPath, string srtPath, string langIso3, bool deleteExternalSrt)
        {
            string ffmpeg = FindFfmpeg();
            if (string.IsNullOrEmpty(ffmpeg))
            {
                throw new FileNotFoundException("FFmpeg executable not found on this PC.");
            }
            if (!File.Exists(videoPath) || !File.Exists(srtPath))
            {
                throw new FileNotFoundException("Missing video or subtitle file.");
            }

            string dir = Path.GetDirectoryName(videoPath);
            string name = Path.GetFileNameWithoutExtension(videoPath);
            string ext = (Path.GetExtension(videoPath) ?? ".mkv").ToLowerInvariant();

            string subCodec = "srt";
            string targetExt = ext;
            if (ext == ".mp4" || ext == ".m4v" || ext == ".mov")
            {
                subCodec = "mov_text";
            }
            else if (ext == ".webm")
            {
                subCodec = "webvtt";
            }
            else if (ext != ".mkv")
            {
                // Non-subtitle containers like .avi mux cleanly into lossless .mkv wrapper
                targetExt = ".mkv";
                subCodec = "srt";
            }

            string langTag = string.IsNullOrEmpty(langIso3) ? "eng" : langIso3.ToLowerInvariant();
            string tempOut = Path.Combine(dir, name + ".autosub_tmp" + targetExt);
            string finalOut = Path.Combine(dir, name + targetExt);

            if (File.Exists(tempOut)) File.Delete(tempOut);

            string args = string.Format(
                "-y -i \"{0}\" -i \"{1}\" -map 0 -map 1 -c:v copy -c:a copy -c:s {2} -metadata:s:s:0 language={3} \"{4}\"",
                videoPath, srtPath, subCodec, langTag, tempOut
            );

            ProcessStartInfo psi = new ProcessStartInfo(ffmpeg, args);
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            psi.RedirectStandardError = true;
            psi.RedirectStandardOutput = true;

            string errLog = "";
            using (Process p = Process.Start(psi))
            {
                errLog = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0)
                {
                    try { if (File.Exists(tempOut)) File.Delete(tempOut); } catch { }
                    throw new InvalidOperationException("FFmpeg mux failed (" + p.ExitCode + "): " + errLog);
                }
            }

            long origLen = new FileInfo(videoPath).Length;
            long newLen = File.Exists(tempOut) ? new FileInfo(tempOut).Length : 0;
            if (newLen < (origLen / 2))
            {
                try { if (File.Exists(tempOut)) File.Delete(tempOut); } catch { }
                throw new InvalidOperationException("FFmpeg output sanity check failed (output smaller than expected).");
            }

            if (string.Equals(finalOut, videoPath, StringComparison.OrdinalIgnoreCase))
            {
                string backup = Path.Combine(dir, name + ".autosub_orig" + ext);
                if (File.Exists(backup)) File.Delete(backup);
                File.Move(videoPath, backup);
                File.Move(tempOut, finalOut);
                try { File.Delete(backup); } catch { }
            }
            else
            {
                if (File.Exists(finalOut)) File.Delete(finalOut);
                File.Move(tempOut, finalOut);
            }

            if (deleteExternalSrt)
            {
                try
                {
                    SubtitleProcessor.UnhideFile(srtPath);
                    File.Delete(srtPath);
                    string plainSrt = Path.Combine(dir, name + ".srt");
                    if (File.Exists(plainSrt))
                    {
                        SubtitleProcessor.UnhideFile(plainSrt);
                        File.Delete(plainSrt);
                    }
                }
                catch { }
            }

            return finalOut;
        }
    }
}
