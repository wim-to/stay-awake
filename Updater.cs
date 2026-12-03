// Automatic updates from the GitHub releases of wimvdon/stay-awake, the same behaviour as the
// other Windows apps (Planner, Time Tracker): check 30 seconds after start and every 6 hours,
// download a newer release in the background, offer "Restart", and otherwise install it when
// the app exits. Builds without a release version (build.cmd, pull requests) never check.
// C# 5 only (the compiler that ships with Windows).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace StayAwake
{
    // What the latest release offers.
    internal sealed class ReleaseInfo
    {
        public Version Version;
        public string DownloadUrl;
        public string Sha256;   // lower-case hex
        public string PageUrl;
    }

    // Plain logic without Windows Forms, files or network, so tests/UpdateLogicTests.cs can run it.
    internal static class UpdateLogic
    {
        public const string Repository = "wimvdon/stay-awake";
        public const string AssetName = "Stay-Awake.exe";
        public const int FirstCheckMs = 30 * 1000;
        public const int CheckEveryMs = 6 * 60 * 60 * 1000;

        // "v1.2.3" or "1.2.3" to a version; anything else is null.
        public static Version ParseTag(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return null;
            string s = tag.StartsWith("v") ? tag.Substring(1) : tag;
            string[] parts = s.Split('.');
            if (parts.Length != 3) return null;
            int[] n = new int[3];
            for (int i = 0; i < 3; i++)
            {
                if (parts[i].Length == 0 || parts[i].Length > 6) return null;
                foreach (char c in parts[i]) if (c < '0' || c > '9') return null;
                n[i] = int.Parse(parts[i]);
            }
            return new Version(n[0], n[1], n[2]);
        }

        // Only a build with a real release version updates itself (0.0.0 is a local or test build).
        public static bool UpdatesEnabled(Version current)
        {
            return current != null && (current.Major > 0 || current.Minor > 0 || current.Build > 0);
        }

        public static bool IsNewer(Version latest, Version current)
        {
            if (latest == null || current == null) return false;
            return new Version(latest.Major, latest.Minor, Math.Max(latest.Build, 0))
                 > new Version(current.Major, current.Minor, Math.Max(current.Build, 0));
        }

        // Reads GitHub's "latest release" answer. Null unless it has the installer file with a
        // SHA-256 checksum, downloaded from github.com over https.
        public static ReleaseInfo ReadRelease(IDictionary<string, object> json)
        {
            if (json == null) return null;
            var version = ParseTag(Str(json, "tag_name"));
            if (version == null) return null;
            var assets = Get(json, "assets") as IEnumerable;
            if (assets == null) return null;
            foreach (object item in assets)
            {
                var asset = item as IDictionary<string, object>;
                if (asset == null || Str(asset, "name") != AssetName) continue;
                string url = Str(asset, "browser_download_url");
                string digest = Str(asset, "digest");
                if (url == null || !url.StartsWith("https://github.com/" + Repository + "/releases/download/")) return null;
                if (digest == null || !digest.StartsWith("sha256:")) return null;
                string hex = digest.Substring("sha256:".Length).ToLowerInvariant();
                if (hex.Length != 64) return null;
                string page = Str(json, "html_url");
                if (page == null || !page.StartsWith("https://github.com/" + Repository + "/releases/")) page = "https://github.com/" + Repository + "/releases/latest";
                return new ReleaseInfo { Version = version, DownloadUrl = url, Sha256 = hex, PageUrl = page };
            }
            return null;
        }

        public static bool HashMatches(byte[] data, string sha256Hex)
        {
            if (data == null || sha256Hex == null) return false;
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                var sb = new System.Text.StringBuilder(64);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString() == sha256Hex.ToLowerInvariant();
            }
        }

        private static object Get(IDictionary<string, object> d, string key)
        {
            object v;
            return d.TryGetValue(key, out v) ? v : null;
        }

        private static string Str(IDictionary<string, object> d, string key)
        {
            return Get(d, key) as string;
        }
    }

    // Checks, downloads and installs. The new version is saved next to the app as
    // "<app>.exe.new"; installing renames the running app to "<app>.exe.old" (Windows allows
    // renaming a running program) and the new file to the app's name.
    internal sealed class Updater
    {
        private readonly Control owner;
        private readonly Action<string> onReady;
        private readonly string exePath;
        private readonly Version current;
        private System.Windows.Forms.Timer firstTimer, everyTimer;
        private int checking;
        private ReleaseInfo ready;          // downloaded and checked, or null
        private bool readyOnlyOnline;       // could not save it next to the app: open the release page instead
        private bool installed;             // swapped in during this run: nothing more to do

        public Updater(Control owner, Action<string> onReady)
        {
            this.owner = owner;
            this.onReady = onReady;
            exePath = Application.ExecutablePath;
            current = Assembly.GetExecutingAssembly().GetName().Version;
        }

        public void Start()
        {
            // Left over from the previous update.
            TryDelete(exePath + ".old");
            TryDelete(exePath + ".new");
            if (!UpdateLogic.UpdatesEnabled(current)) return;

            firstTimer = new System.Windows.Forms.Timer { Interval = UpdateLogic.FirstCheckMs };
            firstTimer.Tick += delegate { firstTimer.Stop(); Check(); };
            firstTimer.Start();
            everyTimer = new System.Windows.Forms.Timer { Interval = UpdateLogic.CheckEveryMs };
            everyTimer.Tick += delegate { Check(); };
            everyTimer.Start();
        }

        public bool IsReady { get { return ready != null; } }

        // Downloads in the background; tells the window on its own thread when it is ready.
        public void Check()
        {
            if (ready != null || Interlocked.Exchange(ref checking, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    var info = UpdateLogic.ReadRelease(FetchLatest());
                    if (info == null || !UpdateLogic.IsNewer(info.Version, current)) return;
                    byte[] data;
                    using (var web = NewClient()) data = web.DownloadData(info.DownloadUrl);
                    if (!UpdateLogic.HashMatches(data, info.Sha256)) { Log("Update download did not match its checksum"); return; }
                    bool saved = true;
                    try { File.WriteAllBytes(exePath + ".new", data); }
                    catch (Exception e) { Log("Could not save the update next to the app: " + e.Message); saved = false; }
                    owner.BeginInvoke(new Action(delegate
                    {
                        ready = info;
                        readyOnlyOnline = !saved;
                        string v = info.Version.ToString(3);
                        onReady(v);
                    }));
                }
                catch (Exception e)
                {
                    // Offline or GitHub unreachable: the next check tries again.
                    Log("Update check failed: " + e.Message);
                }
                finally
                {
                    Interlocked.Exchange(ref checking, 0);
                }
            });
        }

        // "Restart": install and start the new version. False if nothing could be installed.
        public bool InstallAndRestart()
        {
            if (ready == null) return false;
            if (readyOnlyOnline || (!installed && !Swap()))
            {
                OpenReleasePage();
                return false;
            }
            Process.Start(exePath);
            return true;
        }

        // When the app exits: install quietly, so the next start is the new version.
        public void InstallOnExit()
        {
            if (ready != null && !readyOnlyOnline && !installed) Swap();
        }

        private bool Swap()
        {
            string newPath = exePath + ".new", oldPath = exePath + ".old";
            if (!File.Exists(newPath)) return false;
            try
            {
                TryDelete(oldPath);
                File.Move(exePath, oldPath);
                try { File.Move(newPath, exePath); }
                catch { File.Move(oldPath, exePath); throw; }
                installed = true;
                return true;
            }
            catch (Exception e)
            {
                Log("Could not install the update: " + e.Message);
                return false;
            }
        }

        private void OpenReleasePage()
        {
            try { Process.Start(ready != null ? ready.PageUrl : "https://github.com/" + UpdateLogic.Repository + "/releases/latest"); }
            catch (Exception e) { Log("Could not open the release page: " + e.Message); }
        }

        private static IDictionary<string, object> FetchLatest()
        {
            using (var web = NewClient())
            {
                web.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                string body = web.DownloadString("https://api.github.com/repos/" + UpdateLogic.Repository + "/releases/latest");
                return new JavaScriptSerializer().DeserializeObject(body) as IDictionary<string, object>;
            }
        }

        private static WebClient NewClient()
        {
            var web = new WebClient();
            // GitHub refuses requests without a User-Agent.
            web.Headers[HttpRequestHeader.UserAgent] = "StayAwake-updater";
            return web;
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }

        private static void Log(string message)
        {
            Trace.WriteLine("Stay Awake: " + message);
        }
    }
}
