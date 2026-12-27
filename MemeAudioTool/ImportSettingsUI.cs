using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MemeAudio
{
    // Draws the import settings the same way the Inspector does.
    static class ImportSettingsUI
    {
        // Returns the platform tab that is open.
        public static int Draw(ImportSettings import, int platformTab)
        {
            import.forceToMono = EditorGUILayout.Toggle(new GUIContent("Force To Mono",
                "Halves the size. Good for 3D sound on an avatar."), import.forceToMono);
            EditorGUI.indentLevel++;
            using (new EditorGUI.DisabledScope(!import.forceToMono))
                import.normalize = EditorGUILayout.Toggle(new GUIContent("Normalize",
                    "Makes Unity set the loudness itself after mixing to mono."), import.normalize);
            EditorGUI.indentLevel--;
            if (import.forceToMono && import.normalize)
                EditorGUILayout.HelpBox("Normalize makes Unity change the loudness again, so your Volume setting may " +
                    "have little effect. Turn it off to keep the volume you picked.", MessageType.Warning);
            import.loadInBackground = EditorGUILayout.Toggle(new GUIContent("Load In Background",
                "VRChat asks for this to be on for avatar audio."), import.loadInBackground);
            import.ambisonic = EditorGUILayout.Toggle("Ambisonic", import.ambisonic);

            platformTab = GUILayout.Toolbar(platformTab, new[] { "Default", "Android / Quest", "PC" });
            var s = platformTab == 1 ? import.android : platformTab == 2 ? import.pc : import.common;
            if (platformTab != 0)
                s.overrideDefault = EditorGUILayout.Toggle("Override Default", s.overrideDefault);
            bool editable = platformTab == 0 || s.overrideDefault;
            using (new EditorGUI.DisabledScope(!editable)) DrawPlatform(editable ? s : import.common);
            return platformTab;
        }

        static void DrawPlatform(PlatformSettings s)
        {
            s.loadType = (AudioClipLoadType)EditorGUILayout.EnumPopup("Load Type", s.loadType);
            bool streaming = s.loadType == AudioClipLoadType.Streaming; // Unity never preloads streaming clips
            using (new EditorGUI.DisabledScope(streaming))
            {
                bool preload = EditorGUILayout.Toggle("Preload Audio Data", !streaming && s.preload);
                if (!streaming) s.preload = preload;
            }
            s.format = (PlatformSettings.Format)EditorGUILayout.EnumPopup("Compression Format", s.format);
            if (s.format == PlatformSettings.Format.Vorbis)
                s.quality = EditorGUILayout.IntSlider("Quality", s.quality, 1, 100);
            s.sampleRateSetting = (AudioSampleRateSetting)EditorGUILayout.EnumPopup("Sample Rate Setting", s.sampleRateSetting);
            if (s.sampleRateSetting == AudioSampleRateSetting.OverrideSampleRate)
                s.sampleRate = EditorGUILayout.IntPopup("Sample Rate", s.sampleRate,
                    PlatformSettings.Rates.Select(x => x.ToString("N0", CultureInfo.InvariantCulture) + " Hz").ToArray(),
                    PlatformSettings.Rates);
        }
    }
}
