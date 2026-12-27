using System;
using System.Linq;
using System.Text;

namespace MemeAudio
{
    // Checks links, makes file names, and explains download errors in plain words.
    static class VideoLink
    {
        static readonly string[] Hosts = { "tiktok.com", "instagram.com", "youtube.com", "youtu.be" };

        public static string Clean(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length > 0 && !text.Contains("://")) text = "https://" + text;
            Uri uri;
            if (!Uri.TryCreate(text, UriKind.Absolute, out uri) || (uri.Scheme != "https" && uri.Scheme != "http")
                || !Hosts.Any(h => uri.Host == h || uri.Host.EndsWith("." + h)))
                throw new UserError("Paste a TikTok, Instagram or YouTube link.");
            return uri.AbsoluteUri;
        }

        public static string SafeName(string name)
        {
            var sb = new StringBuilder();
            foreach (char c in name ?? "")
            {
                if (sb.Length >= 50) break;
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_') sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
            }
            string result = sb.ToString().Trim();
            return result == "" ? "meme" : result;
        }

        public static string Explain(string stderr)
        {
            string line = ProcessRunner.LastLine(stderr), low = line.ToLowerInvariant();
            string hint = "";
            if (low.Contains("requested format is not available"))
                hint = "No copy without the watermark sound (or no audio at all) was found for this video.\n\n";
            else if (low.Contains("log in") || low.Contains("login") || low.Contains("cookies") || low.Contains("sign in") || low.Contains("empty media response"))
                hint = "The site wants you to be logged in. Log in with Firefox, close it, and set 'Use login from' to Firefox under More options.\n\n";
            else if (low.Contains("private") || low.Contains("unavailable"))
                hint = "This video is private, deleted or blocked in your country.\n\n";
            else
                hint = "Download failed. Open More options, click 'Update downloader', then try again.\n\n";
            return hint + line;
        }
    }
}
