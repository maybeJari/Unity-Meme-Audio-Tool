using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine.Networking;

namespace MemeAudio
{
    // Finds and installs yt-dlp, ffmpeg and deno, and builds the download command.
    static class ExternalTools
    {
        public static readonly bool Windows = Path.DirectorySeparatorChar == '\\';

        public static readonly string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MemeAudioTool");

        public static bool CanInstall { get { return Windows; } }
        public static string YtDlp { get { return Find("yt-dlp"); } }
        public static string Ffmpeg { get { return Find("ffmpeg"); } }
        public static string Deno { get { return Find("deno"); } }
        public static bool Ready { get { return YtDlp != null && Ffmpeg != null && Deno != null; } }

        static string Find(string name)
        {
            if (Windows)
            {
                string exe = Path.Combine(Dir, name + ".exe");
                return File.Exists(exe) ? exe : null;
            }
            return new[] { "/opt/homebrew/bin", "/usr/local/bin", "/usr/bin" }
                .Select(d => d + "/" + name).FirstOrDefault(File.Exists);
        }

        public static string NewWorkDir()
        {
            string root = Path.Combine(Path.GetTempPath(), "MemeAudioTool");
            if (Directory.Exists(root))
                foreach (var old in Directory.GetDirectories(root))
                    if (Directory.GetLastWriteTimeUtc(old) < DateTime.UtcNow.AddDays(-2))
                        try { Directory.Delete(old, true); } catch (Exception) { /* still in use */ }
            string dir = Path.Combine(root, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static List<string> DownloadArgs(string link, string dir, string browser, string cookies)
        {
            var args = new List<string>
            {
                "--ignore-config", "--no-playlist", "--newline", "--progress", "--encoding", "utf-8",
                "--match-filters", "!is_live & duration<=?900",
                // Prefer audio only, else a video, but never TikTok's watermarked copy:
                // that is the one with the TikTok logo sound added at the end.
                "-f", "ba[format_note!*=?watermark]/b[format_note!*=?watermark]",
                "--ffmpeg-location", Ffmpeg,
                "--js-runtimes", "deno:" + Deno,
                "--no-simulate", "--print", "TITLE:%(title)s",
                "-o", Path.Combine(dir, "source.%(ext)s")
            };
            if (browser != null) { args.Add("--cookies-from-browser"); args.Add(browser); }
            if (cookies != null) { args.Add("--cookies"); args.Add(cookies); }
            args.Add("--");
            args.Add(link);
            return args;
        }

        public static async Task Install(Action<string> report)
        {
            Directory.CreateDirectory(Dir);
            if (YtDlp == null)
            {
                string part = Path.Combine(Dir, "yt-dlp.part");
                await Fetch("https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe", part, "yt-dlp (1/3)", report);
                File.Move(part, Path.Combine(Dir, "yt-dlp.exe"));
            }
            if (Deno == null)
                await FetchZip("https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip",
                    "deno (2/3)", "deno.exe", report);
            if (Ffmpeg == null)
                await FetchZip("https://github.com/yt-dlp/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip",
                    "ffmpeg (3/3)", "ffmpeg.exe", report);
        }

        static async Task FetchZip(string from, string label, string exe, Action<string> report)
        {
            string zip = Path.Combine(Dir, "download.zip");
            string temp = Path.Combine(Dir, "unzip");
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
            Directory.CreateDirectory(temp);
            await Fetch(from, zip, label, report);
            report("Unpacking " + label + "...");
            // tar.exe ships with Windows 10 and 11 and can open zip files
            string tar = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "tar.exe");
            var result = await ProcessRunner.Run(tar, new[] { "-xf", zip, "-C", temp }, null);
            string found = Directory.GetFiles(temp, exe, SearchOption.AllDirectories).FirstOrDefault();
            if (result.Code != 0 || found == null)
                throw new UserError("Could not unpack " + label + ".\n" + ProcessRunner.LastLine(result.Error));
            File.Move(found, Path.Combine(Dir, exe));
            File.Delete(zip);
            Directory.Delete(temp, true);
        }

        static async Task Fetch(string from, string to, string label, Action<string> report)
        {
            if (File.Exists(to)) File.Delete(to);
            using (var req = new UnityWebRequest(from, UnityWebRequest.kHttpVerbGET))
            {
                req.downloadHandler = new DownloadHandlerFile(to) { removeFileOnAbort = true };
                var op = req.SendWebRequest();
                while (!op.isDone)
                {
                    if (ProcessRunner.Cancelled) { req.Abort(); throw new UserError("Cancelled."); }
                    report("Downloading " + label + ": " + (req.downloadedBytes / 1048576) + " MB");
                    await Task.Delay(100);
                }
                if (!string.IsNullOrEmpty(req.error))
                    throw new UserError("Could not download " + label + ": " + req.error);
            }
        }
    }
}
