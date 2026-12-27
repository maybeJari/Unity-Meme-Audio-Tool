using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MemeAudio
{
    [Serializable]
    class PlatformSettings
    {
        public enum Format { PCM, Vorbis, ADPCM }
        public static readonly int[] Rates = { 8000, 11025, 22050, 44100, 48000, 96000, 192000 };

        public bool overrideDefault;
        public AudioClipLoadType loadType = AudioClipLoadType.DecompressOnLoad;
        public bool preload = true;
        public Format format = Format.Vorbis;
        public int quality = 50;
        public AudioSampleRateSetting sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        public int sampleRate = 44100;

        public void Read(AudioImporterSampleSettings s)
        {
            loadType = s.loadType;
            format = s.compressionFormat == AudioCompressionFormat.PCM ? Format.PCM
                : s.compressionFormat == AudioCompressionFormat.ADPCM ? Format.ADPCM : Format.Vorbis;
            quality = Mathf.Clamp(Mathf.RoundToInt(s.quality * 100), 1, 100);
            sampleRateSetting = s.sampleRateSetting;
            if (Rates.Contains((int)s.sampleRateOverride)) sampleRate = (int)s.sampleRateOverride;
#if UNITY_2022_2_OR_NEWER
            preload = s.preloadAudioData;
#endif
        }

        public AudioImporterSampleSettings Write(AudioImporterSampleSettings s)
        {
            s.loadType = loadType;
            s.compressionFormat = format == Format.PCM ? AudioCompressionFormat.PCM
                : format == Format.ADPCM ? AudioCompressionFormat.ADPCM : AudioCompressionFormat.Vorbis;
            s.quality = quality / 100f;
            s.sampleRateSetting = sampleRateSetting;
            s.sampleRateOverride = (uint)sampleRate;
#if UNITY_2022_2_OR_NEWER
            s.preloadAudioData = preload;
#endif
            return s;
        }
    }

    // The same options as the Inspector shows for an audio file. Starts with VRChat-friendly values.
    [Serializable]
    class ImportSettings
    {
        public bool forceToMono;
        public bool normalize;
        public bool loadInBackground = true;
        public bool ambisonic;
        public PlatformSettings common = new PlatformSettings();
        public PlatformSettings android = new PlatformSettings();
        public PlatformSettings pc = new PlatformSettings();

        // Short text for the closed foldout, e.g. "Vorbis 50, stereo"
        public string Summary
        {
            get
            {
                return common.format + (common.format == PlatformSettings.Format.Vorbis ? " " + common.quality : "")
                    + (forceToMono ? ", mono" : ", stereo");
            }
        }

        public static ImportSettings ReadFrom(AudioImporter importer)
        {
            var r = new ImportSettings
            {
                forceToMono = importer.forceToMono,
                loadInBackground = importer.loadInBackground,
                ambisonic = importer.ambisonic
            };
            var normalizeProperty = new SerializedObject(importer).FindProperty("m_Normalize");
            if (normalizeProperty != null) r.normalize = normalizeProperty.boolValue;
            r.common.Read(importer.defaultSampleSettings);
#if !UNITY_2022_2_OR_NEWER
            r.common.preload = importer.preloadAudioData;
#endif
            ReadPlatform(importer, "Android", r.android);
            ReadPlatform(importer, "Standalone", r.pc);
            return r;
        }

        static void ReadPlatform(AudioImporter importer, string platform, PlatformSettings s)
        {
            s.overrideDefault = importer.ContainsSampleSettingsOverride(platform);
            if (s.overrideDefault) s.Read(importer.GetOverrideSampleSettings(platform));
        }

        public void ApplyTo(AudioImporter importer)
        {
            // Normalize has no public script property, so it is set the way the Inspector does it
            var so = new SerializedObject(importer);
            var normalizeProperty = so.FindProperty("m_Normalize");
            if (normalizeProperty != null)
            {
                normalizeProperty.boolValue = normalize;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            importer.forceToMono = forceToMono;
            importer.loadInBackground = loadInBackground;
            importer.ambisonic = ambisonic;
            importer.defaultSampleSettings = common.Write(importer.defaultSampleSettings);
#if !UNITY_2022_2_OR_NEWER
            importer.preloadAudioData = common.preload;
#endif
            ApplyPlatform(importer, "Android", android);
            ApplyPlatform(importer, "Standalone", pc);
        }

        void ApplyPlatform(AudioImporter importer, string platform, PlatformSettings s)
        {
            if (s.overrideDefault)
                importer.SetOverrideSampleSettings(platform, s.Write(importer.defaultSampleSettings));
            else if (importer.ContainsSampleSettingsOverride(platform))
                importer.ClearSampleSettingOverride(platform);
        }
    }
}
