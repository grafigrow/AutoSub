using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace AutoSub
{
    static class Program
    {
        private const string MutexName = "Local\\AutoSub_SingleInstance_Mutex_641928";

        [STAThread]
        static void Main(string[] args)
        {
            bool selfTest = false;
            int showcaseStage = -1;
            string preloadedVideo = null;
            bool genKey = false;
            string keySeed = null;

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = args[i];
                    if (string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase)) selfTest = true;
                    else if (string.Equals(a, "--genkey", StringComparison.OrdinalIgnoreCase))
                    {
                        genKey = true;
                        if (i + 1 < args.Length) keySeed = args[++i];
                    }
                    else if (string.Equals(a, "--showcase", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    {
                        int.TryParse(args[++i], out showcaseStage);
                    }
                    else if (File.Exists(a))
                    {
                        preloadedVideo = a;
                    }
                }
            }

            if (genKey)
            {
                Console.WriteLine(ProLicense.GenerateKey(keySeed));
                return;
            }

            if (selfTest)
            {
                Environment.ExitCode = RunSelfTest();
                Console.Out.Flush();
                return;
            }

            NativeMethods.EnableHighDpi();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool createdNew = false;
            Mutex mutex = null;
            try { mutex = new Mutex(true, MutexName, out createdNew); }
            catch { createdNew = true; }

            if (!createdNew && mutex != null)
            {
                return;
            }

            AutoSubMainForm form = new AutoSubMainForm(null);
            if (showcaseStage >= 0) form.LoadShowcaseSnapshot(showcaseStage);
            else if (!string.IsNullOrEmpty(preloadedVideo)) form.LoadVideoFile(preloadedVideo);

            Application.Run(form);

            if (mutex != null)
            {
                try { mutex.ReleaseMutex(); } catch { }
                mutex.Dispose();
            }
        }

        private static int RunSelfTest()
        {
            string tmpDir = Path.Combine(Path.GetTempPath(), "AutoSub_SelfTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tmpDir);

                // 1. VideoNameParser accuracy check (Movie + TV SxxExx)
                ParsedVideoInfo mov = VideoNameParser.Parse("Spider-Man.No.Way.Home.2021.1080p.WEB-DL.mkv");
                ParsedVideoInfo tv = VideoNameParser.Parse("Wednesday.S01E07.1080p.NF.WEB-DL.mkv");
                bool parserOk = !mov.IsEpisode && mov.Year == 2021 && mov.CleanTitle.Equals("Spider-Man No Way Home", StringComparison.OrdinalIgnoreCase)
                             && tv.IsEpisode && tv.Season == 1 && tv.Episode == 7 && tv.CleanTitle.Equals("Wednesday", StringComparison.OrdinalIgnoreCase);

                // 2. OpenSubtitles Hash + Auto-Hide FileAttributes.Hidden test
                string fakeVid = Path.Combine(tmpDir, "Sample.Movie.2026.mkv");
                byte[] buf = new byte[200000];
                new Random(77).NextBytes(buf);
                File.WriteAllBytes(fakeVid, buf);
                string hash = SubtitleProcessor.ComputeOpenSubtitlesHash(fakeVid);
                bool hashOk = !string.IsNullOrEmpty(hash) && hash.Length == 16;

                string sampleSrt = "1\r\n00:00:02,000 --> 00:00:04,500\r\n[MUSIC PLAYING]\r\nHello world!\r\n";
                string savedSrt = SubtitleProcessor.SaveSubtitleCleanly(fakeVid, "eng", Encoding.UTF8.GetBytes(sampleSrt), true);
                bool hiddenOk = File.Exists(savedSrt) && ((File.GetAttributes(savedSrt) & FileAttributes.Hidden) == FileAttributes.Hidden);

                // 3. Shift + SDH Cleaner test
                string shifted = SubtitleProcessor.ShiftSrtTimestamps(sampleSrt, 1500);
                string cleaned = SubtitleProcessor.CleanSdhTags(sampleSrt);
                bool procOk = shifted.Contains("00:00:03,500 --> 00:00:06,000") && cleaned.Contains("Hello world!") && !cleaned.Contains("[MUSIC PLAYING]");

                // 4. Pro Key HMAC generation & verification + negative test
                string validKey = ProLicense.GenerateKey("order-0001");
                bool licOk = ProLicense.VerifyKey(validKey) && !ProLicense.VerifyKey("ASPRO-1234-5678-000000");

                // 5. FFmpeg detection sanity check
                string ffmpeg = VideoMuxer.FindFfmpeg();

                Console.WriteLine("SELFTEST parser=" + parserOk);
                Console.WriteLine("SELFTEST osdb_hash=" + hashOk + " (" + hash + ")");
                Console.WriteLine("SELFTEST hidden_srt=" + hiddenOk);
                Console.WriteLine("SELFTEST shift_and_sdh=" + procOk);
                Console.WriteLine("SELFTEST pro_license=" + licOk);
                Console.WriteLine("SELFTEST ffmpeg_detected=" + (!string.IsNullOrEmpty(ffmpeg)));

                bool pass = parserOk && hashOk && hiddenOk && procOk && licOk;
                Console.WriteLine("SELFTEST verdict=" + (pass ? "PASS" : "FAIL"));
                return pass ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("SELFTEST error=" + ex.Message);
                return 1;
            }
            finally
            {
                try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
            }
        }
    }
}
