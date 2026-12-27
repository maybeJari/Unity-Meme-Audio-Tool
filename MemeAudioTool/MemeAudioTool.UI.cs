using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MemeAudio
{
    // How the window looks: get audio, edit, save, with rarely used options folded away.
    public partial class MemeAudioTool
    {
        const float BigButton = 30;

        static readonly string[] SourceTabs = { "From link", "From project" };
        static readonly int[] VolumePresets = { 50, 100, 200, 400 };

        void OnGUI()
        {
            float oldLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 150;

            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (!ExternalTools.Ready) DrawSetup();
            else
                using (new EditorGUI.DisabledScope(busy))
                {
                    DrawSource();
                    if (samples != null && samples.Length > 0)
                    {
                        DrawEdit();
                        DrawSave();
                    }
                    DrawMoreOptions();
                }
            EditorGUILayout.EndScrollView();

            DrawStatus(); // below the scroll area, so it is always visible
            EditorGUIUtility.labelWidth = oldLabelWidth;
        }

        static EditorGUILayout.VerticalScope Section(string title)
        {
            var scope = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            GUILayout.Label(title, EditorStyles.boldLabel);
            return scope;
        }

        void DrawSetup()
        {
            using (Section("First-time setup"))
            {
                if (!ExternalTools.CanInstall)
                {
                    GUILayout.Label("Install yt-dlp, ffmpeg and deno, then reopen this window.\n" +
                        "Mac: brew install yt-dlp ffmpeg deno", EditorStyles.wordWrappedLabel);
                    return;
                }
                GUILayout.Label("This needs three free programs: yt-dlp, ffmpeg and deno. They come from their official " +
                    "GitHub pages (about 280 MB, once per PC) and are kept outside your project.", EditorStyles.wordWrappedLabel);
                using (new EditorGUI.DisabledScope(busy))
                    if (GUILayout.Button(new GUIContent("Download tools", "Saved in " + ExternalTools.Dir), GUILayout.Height(BigButton)))
                        Queue(ExternalTools.Install);
            }
        }

        // ---------------------------------------------------------------- 1. Get audio

        void DrawSource()
        {
            using (Section("1. Get audio"))
            {
                sourceTab = GUILayout.Toolbar(sourceTab, SourceTabs);
                EditorGUILayout.Space();
                if (sourceTab == 0) DrawLinkSource();
                else DrawProjectSource();
            }
        }

        void DrawLinkSource()
        {
            GUILayout.Label("TikTok, Instagram Reel or YouTube link", EditorStyles.miniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                url = EditorGUILayout.TextField(url);
                if (GUILayout.Button("Paste", GUILayout.Width(55)))
                {
                    GUIUtility.keyboardControl = 0;
                    url = (EditorGUIUtility.systemCopyBuffer ?? "").Trim();
                }
            }
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(url)))
                if (GUILayout.Button("Download audio", GUILayout.Height(BigButton))) Queue(DownloadAudio);
        }

        void DrawProjectSource()
        {
            GUILayout.Label("Drop an audio clip here to edit it", EditorStyles.miniLabel);
            EditorGUI.BeginChangeCheck();
            projectClip = (AudioClip)EditorGUILayout.ObjectField(projectClip, typeof(AudioClip), false);
            if (EditorGUI.EndChangeCheck() && projectClip != null) Queue(LoadProjectClip);
        }

        // ---------------------------------------------------------------- 2. Edit

        void DrawEdit()
        {
            using (Section("2. Edit"))
            {
                DrawTrim();
                DrawPreviewButtons();
                EditorGUILayout.Space();
                DrawVolume();
            }
        }

        void DrawTrim()
        {
            float length = AudioProcessor.Seconds(samples);
            GUILayout.Label("Click or drag to move through the audio. Drag the yellow edges to trim.", EditorStyles.miniLabel);
            waveform.Draw(GUILayoutUtility.GetRect(100, 80, GUILayout.ExpandWidth(true)), wavePeaks, length,
                volume / 100f, ref playhead, ref trimStart, ref trimEnd);
            HandleScrubbing();

            using (new EditorGUILayout.HorizontalScope())
            {
                trimStart = SecondsField("Start", trimStart);
                trimEnd = SecondsField("End", trimEnd);
                GUILayout.FlexibleSpace();
                GUILayout.Label("Length " + Seconds(trimEnd - trimStart) + " s", EditorStyles.miniLabel);
                if (GUILayout.Button("Reset", GUILayout.Width(50)))
                {
                    GUIUtility.keyboardControl = 0;
                    trimStart = 0;
                    trimEnd = length;
                }
            }
            trimEnd = Mathf.Clamp(trimEnd, Mathf.Min(0.05f, length), length);
            trimStart = Mathf.Clamp(trimStart, 0, Mathf.Max(0, trimEnd - 0.05f));

            playhead = Mathf.Clamp(playhead, trimStart, trimEnd);

            if (trimStart != peakStart || trimEnd != peakEnd)
            {
                trimPeak = AudioProcessor.Peak(samples, trimStart, trimEnd);
                peakStart = trimStart;
                peakEnd = trimEnd;
            }
        }

        static float SecondsField(string label, float value)
        {
            float old = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 34;
            float shown = (float)System.Math.Round(value, 2);
            float typed = EditorGUILayout.DelayedFloatField(label, shown, GUILayout.Width(90));
            EditorGUIUtility.labelWidth = old;
            return typed != shown ? typed : value; // keep the exact value unless it was edited
        }

        void DrawPreviewButtons()
        {
            GUILayout.Label(Seconds(playhead) + " / " + Seconds(trimEnd) + " s", EditorStyles.centeredGreyMiniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Start over", "Go back to the start"), GUILayout.Height(BigButton), GUILayout.Width(80)))
                {
                    bool wasPlaying = preview.IsPlaying;
                    preview.Stop();
                    playhead = trimStart;
                    if (wasPlaying) StartPreview();
                }
                var label = preview.IsPlaying
                    ? new GUIContent("Pause preview")
                    : new GUIContent("Preview audio", "Plays from the white line, at the volume you picked");
                if (GUILayout.Button(label, GUILayout.Height(BigButton)))
                {
                    if (preview.IsPlaying) preview.Stop(); // the playhead stays where it is
                    else StartPreview();
                }
            }
        }

        void StartPreview()
        {
            if (playhead < trimStart || playhead > trimEnd - 0.05f) playhead = trimStart;
            bool mono = import.forceToMono;
            var data = AudioProcessor.Render(samples, playhead, trimEnd, volume / 100f, softLimit, mono);
            info = "";
            error = preview.Play(data, mono ? 1 : 2, playhead) ?? "";
        }

        // Silent while the playhead is dragged, then carries on from the new place.
        void HandleScrubbing()
        {
            if (waveform.IsScrubbing)
            {
                if (!preview.IsPlaying) return;
                preview.Stop();
                resumeAfterScrub = true;
            }
            else if (resumeAfterScrub)
            {
                resumeAfterScrub = false;
                StartPreview();
            }
        }

        static string Seconds(float value)
        {
            return value.ToString("0.0", CultureInfo.InvariantCulture);
        }

        void DrawVolume()
        {
            volume = EditorGUILayout.Slider(new GUIContent("Volume %", "100 = original loudness"), volume, 0, MaxVolume);
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (int preset in VolumePresets)
                    if (GUILayout.Button(preset + "%", EditorStyles.miniButton)) SetVolume(preset);
                using (new EditorGUI.DisabledScope(trimPeak < 0.0001f))
                    if (GUILayout.Button(new GUIContent("Max clean", "As loud as possible without distortion"), EditorStyles.miniButton))
                        SetVolume(Mathf.Min(MaxVolume, 0.95f / trimPeak * 100f));
            }

            bool distorts = trimPeak * volume / 100f > 1f;
            using (new EditorGUI.DisabledScope(!distorts))
                softLimit = EditorGUILayout.ToggleLeft(new GUIContent(
                    distorts ? "Soften distortion (red parts are too loud)" : "Soften distortion",
                    "On: loud parts are squashed smoothly. Off: harsh, crunchy clipping."), softLimit);
        }

        void SetVolume(float value)
        {
            GUIUtility.keyboardControl = 0; // so the number box shows the new value
            volume = value;
        }

        // ---------------------------------------------------------------- 3. Save

        void DrawSave()
        {
            using (Section("3. Save"))
            {
                bool canReplace = !string.IsNullOrEmpty(replacePath);
                if (canReplace)
                    replaceOriginal = EditorGUILayout.ToggleLeft(new GUIContent("Replace the original file", replacePath), replaceOriginal);
                if (!canReplace || !replaceOriginal)
                {
                    fileName = EditorGUILayout.TextField("File name", fileName);
                    DrawSaveFolder();
                }

                DrawImportSettings();
                if (GUILayout.Button("Save MP3", GUILayout.Height(BigButton))) Queue(SaveMp3);
            }
        }

        void DrawSaveFolder()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                folder = EditorGUILayout.TextField(new GUIContent("Save to", "A folder inside Assets. New folders are created for you."), folder);
                if (EditorGUI.EndChangeCheck()) EditorPrefs.SetString(PrefFolder, folder);
                if (GUILayout.Button("Browse", GUILayout.Width(60))) EditorApplication.delayCall += PickSaveFolder;
            }
        }

        void PickSaveFolder()
        {
            string current = SaveFolder.IsValid(folder) && Directory.Exists(folder) ? folder : "Assets";
            string picked = EditorUtility.OpenFolderPanel("Choose where to save the audio", Path.GetFullPath(current), "");
            if (this == null || string.IsNullOrEmpty(picked)) return; // cancelled

            string inProject = SaveFolder.FromFullPath(picked, Application.dataPath);
            if (inProject == null) error = "Pick a folder inside this project's Assets folder, so Unity can use the audio.";
            else
            {
                error = "";
                folder = inProject;
                EditorPrefs.SetString(PrefFolder, folder);
                GUIUtility.keyboardControl = 0; // so the text box shows the new folder
            }
            Repaint();
        }

        void DrawImportSettings()
        {
            EditorGUI.indentLevel++; // keeps the arrow inside the box
            showImport = EditorGUILayout.Foldout(showImport, "Unity import settings  (" + import.Summary + ")", true);
            if (showImport)
            {
                EditorGUI.BeginChangeCheck();
                platformTab = ImportSettingsUI.Draw(import, platformTab);
                if (EditorGUI.EndChangeCheck()) EditorPrefs.SetString(PrefImport, JsonUtility.ToJson(import));
            }
            EditorGUI.indentLevel--;
        }

        // ---------------------------------------------------------------- More options and status

        void DrawMoreOptions()
        {
            EditorGUILayout.Space();
            showMore = EditorGUILayout.Foldout(showMore, "More options", true);
            if (!showMore) return;

            EditorGUI.BeginChangeCheck();
            login = (Login)EditorGUILayout.EnumPopup(new GUIContent("Use login from",
                "Only needed if a site says you must log in (Instagram often does)."), login);
            if (login == Login.CookiesFile)
                using (new EditorGUILayout.HorizontalScope())
                {
                    cookiesFile = EditorGUILayout.TextField("cookies.txt", cookiesFile);
                    if (GUILayout.Button("Browse", GUILayout.Width(60)))
                    {
                        string picked = EditorUtility.OpenFilePanel("Choose cookies.txt", "", "txt");
                        if (!string.IsNullOrEmpty(picked)) cookiesFile = picked;
                        GUI.changed = true;
                    }
                }
            if (EditorGUI.EndChangeCheck())
            {
                EditorPrefs.SetInt(PrefLogin, (int)login);
                EditorPrefs.SetString(PrefCookies, cookiesFile);
            }
            if (ExternalTools.CanInstall &&
                GUILayout.Button(new GUIContent("Update downloader", "Try this if downloads stop working")))
                Queue(UpdateDownloader);
        }

        void DrawStatus()
        {
            if (busy)
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    GUILayout.Label(string.IsNullOrEmpty(status) ? "Working..." : status, EditorStyles.wordWrappedLabel);
                    if (GUILayout.Button("Cancel", GUILayout.Width(60))) ProcessRunner.KillCurrent();
                }
            else if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Error);
            else if (!string.IsNullOrEmpty(info)) EditorGUILayout.HelpBox(info, MessageType.Info);
        }
    }
}
