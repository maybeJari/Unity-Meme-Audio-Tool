using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace MemeAudio
{
    // What the buttons do: download, load, decode, save, update.
    public partial class MemeAudioTool
    {
        // Starts after the current GUI event, so the layout never changes halfway through drawing.
        void Queue(Func<Action<string>, Task> action)
        {
            EditorApplication.delayCall += () => { if (this != null) Run(action); };
        }

        async void Run(Func<Action<string>, Task> action)
        {
            if (busy) return;
            busy = true;
            error = info = status = "";
            preview.Stop();
            ProcessRunner.Cancelled = false;
            try { await action(s => status = s); }
            catch (Exception e)
            {
                if (ProcessRunner.Cancelled) info = "Cancelled.";
                else
                {
                    error = e.Message;
                    if (!(e is UserError)) Debug.LogException(e);
                }
            }
            finally
            {
                busy = false;
                status = "";
                if (this != null) Repaint();
            }
        }

        async Task DownloadAudio(Action<string> report)
        {
            string link = VideoLink.Clean(url);
            if (login == Login.CookiesFile && !File.Exists(cookiesFile))
                throw new UserError("Choose your cookies.txt file, or set 'Use login from' to None.");

            string dir = ExternalTools.NewWorkDir();
            var args = ExternalTools.DownloadArgs(link, dir,
                login == Login.Firefox ? "firefox" : null,
                login == Login.CookiesFile ? cookiesFile : null);

            string title = "";
            report("Getting video info...");
            var result = await ProcessRunner.Run(ExternalTools.YtDlp, args, line =>
            {
                if (line.StartsWith("TITLE:")) title = line.Substring(6);
                else if (line.StartsWith("[download]")) report("Downloading " + line.Substring(10).Trim());
            });
            if (result.Code != 0) throw new UserError(VideoLink.Explain(result.Error));

            string file = Directory.GetFiles(dir, "source.*").FirstOrDefault(f => !f.EndsWith(".part"));
            if (file == null)
                throw new UserError("Nothing was downloaded. The video may be a livestream or longer than 15 minutes.");

            await Decode(file, dir, report);
            fileName = VideoLink.SafeName(title);
            replacePath = "";
            replaceOriginal = false;
            import = SavedImportSettings();
            info = "Loaded: " + (title == "" ? link : title);
        }

        async Task LoadProjectClip(Action<string> report)
        {
            string path = AssetDatabase.GetAssetPath(projectClip);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                throw new UserError("That clip is not an audio file in this project.");
            await Decode(Path.GetFullPath(path), ExternalTools.NewWorkDir(), report);
            fileName = Path.GetFileNameWithoutExtension(path) + "_edit";
            bool editable = path.StartsWith("Assets/") && path.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase);
            replacePath = editable ? path : "";
            replaceOriginal = false;
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer != null) import = ImportSettings.ReadFrom(importer);
            info = "Loaded: " + path;
        }

        async Task Decode(string file, string dir, Action<string> report)
        {
            report("Reading audio...");
            string raw = Path.Combine(dir, "audio.raw");
            var result = await ProcessRunner.Run(ExternalTools.Ffmpeg, AudioProcessor.DecodeArgs(file, raw), null);
            if (result.Code != 0 || !File.Exists(raw) || new FileInfo(raw).Length < 8)
                throw new UserError("This video has no audio that could be read.\n" + ProcessRunner.LastLine(result.Error));
            var loaded = await Task.Run(() => AudioProcessor.ReadRaw(raw));
            samples = loaded;
            wavePeaks = AudioProcessor.Peaks(loaded, 400);
            rawPath = raw;
            trimStart = playhead = 0;
            trimEnd = AudioProcessor.Seconds(loaded);
            peakStart = -1;
            volume = 100;
        }

        async Task SaveMp3(Action<string> report)
        {
            bool replacing = replaceOriginal && !string.IsNullOrEmpty(replacePath);
            string target;
            if (replacing) target = replacePath;
            else
            {
                if (!SaveFolder.IsValid(folder))
                    throw new UserError("The save folder has to be inside Assets, for example Assets/MemeAudio");
                string f = SaveFolder.Clean(folder);
                Directory.CreateDirectory(f);
                AssetDatabase.Refresh();
                target = AssetDatabase.GenerateUniqueAssetPath(f + "/" + VideoLink.SafeName(fileName) + ".mp3");
            }

            report("Saving MP3...");
            var src = samples;
            float s = trimStart, e = trimEnd, gain = volume / 100f;
            bool soft = softLimit;
            string workDir = Path.GetDirectoryName(rawPath);
            Directory.CreateDirectory(workDir);
            string raw = Path.Combine(workDir, "out.raw");
            string mp3 = Path.Combine(workDir, "out.mp3");
            await Task.Run(() => AudioProcessor.WriteRaw(raw, AudioProcessor.Render(src, s, e, gain, soft, false)));
            var result = await ProcessRunner.Run(ExternalTools.Ffmpeg, AudioProcessor.EncodeArgs(raw, mp3), null);
            if (result.Code != 0) throw new UserError("Could not make the MP3.\n" + ProcessRunner.LastLine(result.Error));

            File.Copy(mp3, target, true);
            AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(target) as AudioImporter;
            if (importer != null)
            {
                import.ApplyTo(importer);
                importer.SaveAndReimport();
            }
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(target);
            if (clip != null) EditorGUIUtility.PingObject(clip);
            info = "Saved: " + target;
        }

        async Task UpdateDownloader(Action<string> report)
        {
            report("Updating yt-dlp...");
            var result = await ProcessRunner.Run(ExternalTools.YtDlp, new[] { "--ignore-config", "-U" }, report);
            if (result.Code != 0) throw new UserError("Update failed.\n" + ProcessRunner.LastLine(result.Error));
            info = "The downloader is up to date.";
        }
    }
}
