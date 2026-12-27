using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using UnityEditor;

namespace MemeAudio
{
    // Plays edited audio through the computer's own sound player. Unity's editor audio is not used,
    // so this also works when the Game view is muted or Unity's audio is turned off.
    class AudioPreview
    {
        const uint Async = 0x0001, NoDefaultSound = 0x0002, FromFile = 0x00020000;

        [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "PlaySoundW", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool PlaySound(string file, IntPtr module, uint flags);

        string wavPath;
        Process player; // Mac and Linux only
        double startedAt;
        float offset, duration;

        public bool IsPlaying { get; private set; }

        // Where the playhead is in the full audio, in seconds
        public float Position { get { return offset + (float)(EditorApplication.timeSinceStartup - startedAt); } }

        // Returns an error message, or null if it is playing.
        public string Play(float[] data, int channels, float startOffset)
        {
            Stop();
            try
            {
                string dir = Path.Combine(Path.GetTempPath(), "MemeAudioTool", "preview");
                Directory.CreateDirectory(dir);
                wavPath = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".wav");
                AudioProcessor.WriteWav(wavPath, data, channels);
                IsPlaying = true;

                if (ExternalTools.Windows)
                {
                    if (!PlaySound(wavPath, IntPtr.Zero, Async | NoDefaultSound | FromFile))
                        throw new IOException("Windows could not play it (code " + Marshal.GetLastWin32Error() + ").");
                }
                else
                {
                    string program = File.Exists("/usr/bin/afplay") ? "/usr/bin/afplay" : "aplay";
                    player = Process.Start(new ProcessStartInfo(program, ProcessRunner.Quote(wavPath))
                        { UseShellExecute = false, CreateNoWindow = true });
                }
            }
            catch (Exception e)
            {
                Stop();
                return "Could not play the preview. " + e.Message;
            }
            offset = startOffset;
            duration = data.Length / (float)(AudioProcessor.Rate * channels);
            startedAt = EditorApplication.timeSinceStartup;
            return null;
        }

        public void Stop()
        {
            if (IsPlaying && ExternalTools.Windows) PlaySound(null, IntPtr.Zero, 0);
            IsPlaying = false;
            if (player != null)
            {
                try { if (!player.HasExited) player.Kill(); } catch (Exception) { /* already finished */ }
                player.Dispose();
                player = null;
            }
            if (wavPath != null)
            {
                try { File.Delete(wavPath); } catch (Exception) { /* still in use; it is only a temp file */ }
                wavPath = null;
            }
        }

        // Call every editor frame, so it stops when the sound has ended.
        public void Update()
        {
            if (!IsPlaying) return;
            if (EditorApplication.timeSinceStartup - startedAt > duration + 0.5) Stop();
        }
    }
}
