using System.IO;
using UnityEditor;
using UnityEngine;

namespace MemeAudio
{
    // The window: Tools > Meme Audio Tool
    // This part holds its settings. The layout is in MemeAudioTool.UI.cs, the work in MemeAudioTool.Actions.cs.
    public partial class MemeAudioTool : EditorWindow
    {
        enum Login { None, Firefox, CookiesFile }

        const string PrefFolder = "MemeAudioTool.Folder";
        const string PrefLogin = "MemeAudioTool.Login";
        const string PrefCookies = "MemeAudioTool.Cookies";
        const string PrefImport = "MemeAudioTool.Import";
        const float MaxVolume = 1000f;

        [SerializeField] string url = "";
        [SerializeField] string folder = "Assets/MemeAudio";
        [SerializeField] string fileName = "";
        [SerializeField] Login login;
        [SerializeField] string cookiesFile = "";
        [SerializeField] AudioClip projectClip;
        [SerializeField] string rawPath = "";      // decoded audio, so a script reload does not lose it
        [SerializeField] string replacePath = "";  // set when an existing .mp3 from the project is loaded
        [SerializeField] bool replaceOriginal;
        [SerializeField] float volume = 100f;      // percent
        [SerializeField] bool softLimit = true;
        [SerializeField] ImportSettings import = new ImportSettings();
        [SerializeField] bool showImport;
        [SerializeField] bool showMore;
        [SerializeField] int sourceTab;
        [SerializeField] int platformTab;
        [SerializeField] float trimStart, trimEnd;
        [SerializeField] float playhead;           // seconds, where the preview starts or is playing
        [SerializeField] Vector2 scroll;

        float[] samples;
        float[] wavePeaks;
        float trimPeak, peakStart = -1, peakEnd = -1; // loudest point of the trimmed part
        readonly WaveformView waveform = new WaveformView();
        readonly AudioPreview preview = new AudioPreview();
        string error = "", info = "";
        bool busy, resumeAfterScrub;
        volatile string status = "";

        [MenuItem("Tools/Meme Audio Tool")]
        static void Open()
        {
            var w = GetWindow<MemeAudioTool>("Meme Audio");
            w.minSize = new Vector2(360, 420);
        }

        void OnEnable()
        {
            folder = EditorPrefs.GetString(PrefFolder, folder);
            login = (Login)EditorPrefs.GetInt(PrefLogin, 0);
            cookiesFile = EditorPrefs.GetString(PrefCookies, "");
            AssemblyReloadEvents.beforeAssemblyReload += ProcessRunner.KillCurrent;
            if (string.IsNullOrEmpty(rawPath)) import = SavedImportSettings();
            if (!string.IsNullOrEmpty(rawPath) && File.Exists(rawPath))
            {
                samples = AudioProcessor.ReadRaw(rawPath);
                wavePeaks = AudioProcessor.Peaks(samples, 400);
            }
        }

        void OnDisable()
        {
            AssemblyReloadEvents.beforeAssemblyReload -= ProcessRunner.KillCurrent;
            preview.Stop();
        }

        void OnInspectorUpdate()
        {
            if (busy) Repaint();
        }

        void Update()
        {
            if (!preview.IsPlaying) return;
            preview.Update();
            playhead = preview.IsPlaying ? Mathf.Clamp(preview.Position, trimStart, trimEnd) : trimStart; // back to the start when it ends
            Repaint();
        }

        static ImportSettings SavedImportSettings()
        {
            var result = new ImportSettings();
            string json = EditorPrefs.GetString(PrefImport, "");
            if (json != "") JsonUtility.FromJsonOverwrite(json, result);
            return result;
        }
    }
}
