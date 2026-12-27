using System;
using System.IO;

namespace MemeAudio
{
    // Reads, edits and writes the audio itself. Has no Unity code in it.
    static class AudioProcessor
    {
        public const int Rate = 44100;
        const int Channels = 2; // the loaded audio is always stereo

        public static string[] DecodeArgs(string input, string raw)
        {
            return new[] { "-hide_banner", "-loglevel", "error", "-nostdin", "-y", "-i", input, "-vn", "-t", "900",
                "-ac", "2", "-ar", "44100", "-f", "f32le", raw };
        }

        public static string[] EncodeArgs(string raw, string mp3)
        {
            return new[] { "-hide_banner", "-loglevel", "error", "-nostdin", "-y",
                "-f", "f32le", "-ar", "44100", "-ac", "2", "-i", raw,
                "-c:a", "libmp3lame", "-b:a", "192k", mp3 };
        }

        public static float Seconds(float[] s) { return s.Length / (float)(Rate * Channels); }

        public static float[] ReadRaw(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            int count = bytes.Length / 8 * 2; // whole stereo frames only
            var result = new float[count];
            Buffer.BlockCopy(bytes, 0, result, 0, count * 4);
            return result;
        }

        public static void WriteRaw(string path, float[] data)
        {
            var bytes = new byte[data.Length * 4];
            Buffer.BlockCopy(data, 0, bytes, 0, bytes.Length);
            File.WriteAllBytes(path, bytes);
        }

        // A normal 16-bit WAV file, which every sound player can open
        public static void WriteWav(string path, float[] data, int channels)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int bytes = data.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' });
                w.Write(36 + bytes);
                w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16);
                w.Write((short)1); // PCM
                w.Write((short)channels);
                w.Write(Rate);
                w.Write(Rate * channels * 2);
                w.Write((short)(channels * 2));
                w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' });
                w.Write(bytes);
                foreach (float x in data) w.Write((short)(Math.Max(-1f, Math.Min(1f, x)) * 32767));
            }
        }

        static void Range(float[] s, float start, float end, out int from, out int to)
        {
            int frames = s.Length / Channels;
            from = Math.Max(0, Math.Min(frames, (int)(start * (double)Rate)));
            to = Math.Max(from, Math.Min(frames, (int)Math.Ceiling(end * (double)Rate)));
        }

        public static float Peak(float[] s, float start, float end)
        {
            int from, to;
            Range(s, start, end, out from, out to);
            float peak = 0;
            for (int i = from * Channels; i < to * Channels; i++) peak = Math.Max(peak, Math.Abs(s[i]));
            return peak;
        }

        public static float[] Peaks(float[] s, int buckets)
        {
            var result = new float[buckets];
            for (int i = 0; i < s.Length; i++)
            {
                int b = (int)((long)i * buckets / s.Length);
                result[b] = Math.Max(result[b], Math.Abs(s[i]));
            }
            return result;
        }

        // Trim, volume, limiting and mono mixing. Preview and saved file both come from here, so they match.
        public static float[] Render(float[] s, float start, float end, float gain, bool soft, bool mono)
        {
            int from, to;
            Range(s, start, end, out from, out to);
            int frames = to - from;
            int outChannels = mono ? 1 : 2;
            var result = new float[frames * outChannels];
            int fade = Math.Min(Rate / 200, frames / 2); // 5 ms, so cuts do not click
            for (int i = 0; i < frames; i++)
            {
                float edge = fade == 0 ? 1f : Math.Min(1f, Math.Min(i, frames - 1 - i) / (float)fade);
                float left = s[(from + i) * 2], right = s[(from + i) * 2 + 1];
                if (mono) result[i] = Limit((left + right) * 0.5f * gain, soft) * edge;
                else
                {
                    result[i * 2] = Limit(left * gain, soft) * edge;
                    result[i * 2 + 1] = Limit(right * gain, soft) * edge;
                }
            }
            return result;
        }

        static float Limit(float x, bool soft)
        {
            const float top = 0.99f, knee = 0.95f;
            float a = Math.Abs(x);
            if (!soft) return Math.Max(-top, Math.Min(top, x));
            if (a <= knee) return x;
            return Math.Sign(x) * (knee + (top - knee) * (float)Math.Tanh((a - knee) / (top - knee)));
        }
    }
}
