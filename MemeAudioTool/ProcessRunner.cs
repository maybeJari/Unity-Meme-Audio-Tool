using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MemeAudio
{
    // Runs a program in the background, and can cancel it.
    static class ProcessRunner
    {
        public class Result { public int Code; public string Error; }

        public static volatile bool Cancelled;
        static readonly object Gate = new object();
        static Process current;

        public static Task<Result> Run(string exe, IEnumerable<string> args, Action<string> onLine)
        {
            string arguments = string.Join(" ", args.Select(Quote).ToArray());
            return Task.Run(() =>
            {
                var stderr = new StringBuilder();
                using (var p = new Process())
                {
                    p.StartInfo = new ProcessStartInfo(exe, arguments)
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = new UTF8Encoding(false),
                        StandardErrorEncoding = new UTF8Encoding(false)
                    };
                    p.OutputDataReceived += (o, e) => { if (e.Data != null && onLine != null) onLine(e.Data); };
                    p.ErrorDataReceived += (o, e) => { if (e.Data != null) lock (stderr) stderr.AppendLine(e.Data); };
                    lock (Gate)
                    {
                        if (Cancelled) throw new UserError("Cancelled.");
                        p.Start();
                        current = p;
                    }
                    try
                    {
                        p.BeginOutputReadLine();
                        p.BeginErrorReadLine();
                        p.WaitForExit();
                    }
                    finally { lock (Gate) current = null; }
                    if (Cancelled) throw new UserError("Cancelled.");
                    lock (stderr) return new Result { Code = p.ExitCode, Error = stderr.ToString() };
                }
            });
        }

        // The most useful line of a program's error output
        public static string LastLine(string text)
        {
            var lines = (text ?? "").Split('\n').Select(l => l.Trim()).Where(l => l != "").ToList();
            return lines.LastOrDefault(l => l.StartsWith("ERROR")) ?? lines.LastOrDefault() ?? "Unknown error";
        }

        public static void KillCurrent()
        {
            lock (Gate)
            {
                Cancelled = true;
                if (current == null) return;
                try
                {
                    if (Path.DirectorySeparatorChar == '\\') // yt-dlp.exe starts a child process, so stop the whole tree
                        Process.Start(new ProcessStartInfo("taskkill", "/T /F /PID " + current.Id)
                            { UseShellExecute = false, CreateNoWindow = true });
                    else current.Kill();
                }
                catch (Exception) { /* it had already finished */ }
            }
        }

        // Standard Windows command line quoting
        public static string Quote(string arg)
        {
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return arg;
            var sb = new StringBuilder("\"");
            int slashes = 0;
            foreach (char c in arg)
            {
                if (c == '\\') { slashes++; continue; }
                sb.Append('\\', c == '"' ? slashes * 2 + 1 : slashes).Append(c);
                slashes = 0;
            }
            return sb.Append('\\', slashes * 2).Append('"').ToString();
        }
    }
}
