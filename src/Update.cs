using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

class Release { public Version Version; public string Url, Sha256; }

// Asks GitHub for the latest release. Sends nothing about the user or their files.
static class Updater
{
    const string Repo = "music-dj/3d-file-viewer";
    public const string Page = "https://github.com/" + Repo + "/releases/latest";

    static WebClient Client()
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var c = new WebClient { Encoding = System.Text.Encoding.UTF8 };
        c.Headers["User-Agent"] = "3DFileViewer";
        return c;
    }

    // Null when this version is already the latest.
    public static Release Newer(string current)
    {
        using (var c = Client()) return Parse(c.DownloadString("https://api.github.com/repos/" + Repo + "/releases/latest"), current);
    }

    public static Release Parse(string json, string current)
    {
        var root = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json);
        Version latest = Version.Parse(((string)root["tag_name"]).TrimStart('v'));
        if (latest <= Version.Parse(current)) return null;
        var setup = ((IEnumerable)root["assets"]).Cast<Dictionary<string, object>>().FirstOrDefault(a => (string)a["name"] == "3DFileViewer-Setup-" + latest + ".exe");
        if (setup == null) return null;   // the release is still being uploaded
        return new Release { Version = latest, Url = (string)setup["browser_download_url"], Sha256 = ((string)setup["digest"] ?? "").Replace("sha256:", "") };
    }

    // Saves the installer only if it matches the checksum GitHub published for it.
    public static async Task<string> Download(Release r, Action<int> progress)
    {
        if (!r.Url.StartsWith("https://github.com/" + Repo + "/")) throw new InvalidDataException("The update points to an unexpected address.");
        byte[] data;
        using (var c = Client())
        {
            c.DownloadProgressChanged += (s, e) => progress(e.ProgressPercentage);
            data = await c.DownloadDataTaskAsync(r.Url);
        }
        using (var sha = SHA256.Create())
            if (!BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").Equals(r.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The download doesn't match its published checksum, so it was not installed.");
        string path = Path.Combine(Path.GetTempPath(), "3DFileViewer-Setup-" + r.Version + ".exe");
        File.WriteAllBytes(path, data);
        return path;
    }
}
