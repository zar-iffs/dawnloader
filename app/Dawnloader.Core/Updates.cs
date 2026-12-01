// "Check for updates" (About): looks at the newest GitHub release and, if it is newer, hands back the page to download it from.
// (Windows and Linux then replace themselves - see SelfUpdate; on the unsigned Mac app the person downloads the new version.)
using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace Dawnloader.Core
{
    public class UpdateInfo { public bool Newer; public string Latest, Url, Error, AssetUrl; }

    public static class Updates
    {
        // versions look like 2026.12.1 - compare piece by piece
        public static bool IsNewer(string latest, string current)
        {
            var a = (latest ?? "").TrimStart('v', 'V').Split('.'); var b = (current ?? "").TrimStart('v', 'V').Split('.');
            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                int x = 0, y = 0;
                if (i < a.Length) int.TryParse(a[i], out x);
                if (i < b.Length) int.TryParse(b[i], out y);
                if (x != y) return x > y;
            }
            return false;
        }

        public static async Task<UpdateInfo> Check(string apiUrl = null)
        {
            var r = new UpdateInfo();
            try
            {
                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("Dawnloader/" + AppInfo.Version);
                    string txt = await http.GetStringAsync(apiUrl ?? Environment.GetEnvironmentVariable("DAWNLOADER_UPDATE_API") ?? ("https://api.github.com/repos/" + AppInfo.Repo + "/releases?per_page=10"));
                    // the whole list is read, not ".../releases/latest": that address hides pre-releases, so a preview would never see its next version
                    var parsed = Json.Parse(txt); var d = parsed as System.Collections.Generic.Dictionary<string, object>;
                    var list = parsed as object[];
                    if (list != null)
                    {
                        d = null;
                        foreach (var o in list)
                        {
                            var rel = o as System.Collections.Generic.Dictionary<string, object>; object tg, dr;
                            if (rel == null || !rel.TryGetValue("tag_name", out tg)) continue;
                            if (rel.TryGetValue("draft", out dr) && dr is bool && (bool)dr) continue;
                            object cur; if (d == null || (d.TryGetValue("tag_name", out cur) && IsNewer(Convert.ToString(tg), Convert.ToString(cur)))) d = rel;
                        }
                    }
                    object tag, url;
                    if (d == null || !d.TryGetValue("tag_name", out tag)) { r.Error = "no release found"; return r; }
                    r.Latest = Convert.ToString(tag).TrimStart('v', 'V');
                    r.Url = d.TryGetValue("html_url", out url) ? Convert.ToString(url) : "https://github.com/" + AppInfo.Repo + "/releases/latest";
                    string done = SelfUpdate.InstalledVersion();
                    r.Newer = IsNewer(r.Latest, AppInfo.Version) && (done == null || IsNewer(r.Latest, done));   // not the release we just installed
                    object assets; d.TryGetValue("assets", out assets); r.AssetUrl = SelfUpdate.PickAsset(assets, SelfUpdate.AssetSuffix());
                }
            }
            catch (Exception ex) { r.Error = ex.InnerException != null ? ex.InnerException.Message : ex.Message; }
            return r;
        }
    }
}
