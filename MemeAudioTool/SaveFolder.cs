using System;
using System.Linq;

namespace MemeAudio
{
    // Checks and converts the folder that audio is saved in. Unity only imports files inside Assets.
    static class SaveFolder
    {
        public static string Clean(string folder)
        {
            return (folder ?? "").Replace('\\', '/').Trim().TrimEnd('/');
        }

        public static bool IsValid(string folder)
        {
            string f = Clean(folder);
            return (f == "Assets" || f.StartsWith("Assets/")) && !f.Split('/').Contains("..");
        }

        // "C:/MyProject/Assets/Sounds" becomes "Assets/Sounds". Null if it is outside the project.
        public static string FromFullPath(string fullPath, string assetsPath)
        {
            string path = Clean(fullPath), root = Clean(assetsPath);
            if (!(path + "/").StartsWith(root + "/", StringComparison.OrdinalIgnoreCase)) return null;
            return "Assets" + path.Substring(root.Length);
        }
    }
}
