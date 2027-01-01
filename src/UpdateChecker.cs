using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace DropShelf
{
    public sealed class UpdateCheckResult
    {
        public bool Success { get; set; }
        public bool UpdateAvailable { get; set; }
        public string LatestVersion { get; set; }
        public string ReleaseUrl { get; set; }
        public string DirectDownloadUrl { get; set; }
        public string ErrorMessage { get; set; }
    }

    public static class UpdateChecker
    {
        private const string ReleasesApiUrl = "https://api.github.com/repos/srvLocal/DropShelf/releases/latest";
        private const int RequestTimeoutMs = 6000;

        public static bool TryParseVersion(string raw, out Version version)
        {
            version = null;
            if (string.IsNullOrWhiteSpace(raw)) return false;

            string cleaned = raw.Trim();
            if (cleaned.StartsWith("v", StringComparison.OrdinalIgnoreCase)) cleaned = cleaned.Substring(1);
            int dashIdx = cleaned.IndexOf('-');
            if (dashIdx >= 0) cleaned = cleaned.Substring(0, dashIdx);
            int plusIdx = cleaned.IndexOf('+');
            if (plusIdx >= 0) cleaned = cleaned.Substring(0, plusIdx);

            string[] parts = cleaned.Split('.');
            if (parts.Length < 2 || parts.Length > 4) return false;

            int[] nums = new int[4];
            for (int i = 0; i < parts.Length; i++)
            {
                int n;
                if (!int.TryParse(parts[i], out n) || n < 0) return false;
                nums[i] = n;
            }

            version = new Version(nums[0], nums[1], nums[2], nums[3]);
            return true;
        }

        public static bool IsNewerVersion(string currentVersion, string latestTag)
        {
            Version cur;
            Version lat;
            return TryParseVersion(currentVersion, out cur) && TryParseVersion(latestTag, out lat) && lat.CompareTo(cur) > 0;
        }

        public static string ExtractJsonStringField(string json, string fieldName)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(fieldName)) return null;
            Match m = Regex.Match(json, "\"" + Regex.Escape(fieldName) + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            return m.Groups[1].Value.Replace("\\/", "/").Replace("\\\"", "\"").Replace("\\\\", "\\");
        }

        public static string ExtractAssetDownloadUrl(string json, bool preferPortable, string fallbackReleaseUrl)
        {
            if (string.IsNullOrEmpty(json)) return fallbackReleaseUrl;
            string preferred = preferPortable ? "DropShelf.exe" : "DropShelf-Setup.exe";
            string secondary = preferPortable ? "DropShelf-Setup.exe" : "DropShelf.exe";

            MatchCollection matches = Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"", RegexOptions.IgnoreCase);
            string secMatch = null;
            for (int i = 0; i < matches.Count; i++)
            {
                string raw = matches[i].Groups[1].Value.Replace("\\/", "/").Replace("\\\"", "\"").Replace("\\\\", "\\");
                int q = raw.IndexOf('?');
                string clean = q >= 0 ? raw.Substring(0, q) : raw;
                if (clean.EndsWith("/" + preferred, StringComparison.OrdinalIgnoreCase)) return raw;
                if (secMatch == null && clean.EndsWith("/" + secondary, StringComparison.OrdinalIgnoreCase)) secMatch = raw;
            }
            return secMatch ?? fallbackReleaseUrl;
        }

        public static void CheckAsync(string currentVersion, bool preferPortable, Action<UpdateCheckResult> callback)
        {
            if (callback == null) return;
            ThreadPool.QueueUserWorkItem(delegate { callback(CheckSync(currentVersion, preferPortable)); });
        }

        private static UpdateCheckResult CheckSync(string currentVersion, bool preferPortable)
        {
            UpdateCheckResult result = new UpdateCheckResult();
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(ReleasesApiUrl);
                req.Method = "GET";
                req.UserAgent = "DropShelf/" + (currentVersion ?? "1.0.0");
                req.Accept = "application/vnd.github+json";
                req.Timeout = RequestTimeoutMs;
                req.ReadWriteTimeout = RequestTimeoutMs;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream stream = resp.GetResponseStream())
                {
                    if (stream == null)
                    {
                        result.ErrorMessage = "Empty response";
                        return result;
                    }
                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        string json = reader.ReadToEnd();
                        string tag = ExtractJsonStringField(json, "tag_name");
                        string htmlUrl = ExtractJsonStringField(json, "html_url");
                        if (string.IsNullOrEmpty(tag))
                        {
                            result.ErrorMessage = "Missing release tag";
                            return result;
                        }
                        result.Success = true;
                        result.LatestVersion = tag;
                        result.ReleaseUrl = string.IsNullOrEmpty(htmlUrl) ? "https://github.com/srvLocal/DropShelf/releases" : htmlUrl;
                        result.DirectDownloadUrl = ExtractAssetDownloadUrl(json, preferPortable, result.ReleaseUrl);
                        result.UpdateAvailable = IsNewerVersion(currentVersion, tag);
                        return result;
                    }
                }
            }
            catch (WebException ex)
            {
                result.ErrorMessage = ex.Message;
                return result;
            }
            catch (Exception ex)
            {
                AppLogger.LogError("UpdateChecker", ex);
                result.ErrorMessage = ex.Message;
                return result;
            }
        }
    }
}
