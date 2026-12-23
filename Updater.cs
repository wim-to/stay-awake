// Automatic updates from the GitHub releases of wim-to/stay-awake, the same behaviour as the
// other Windows apps (Planner, Time Tracker): check 30 seconds after start and every 6 hours,
// download a newer release in the background, offer "Restart", and otherwise install it when
// the app exits. When the app's folder cannot be written to, nothing is downloaded and the
// window offers "Download" (the release page) instead. Builds without a release version
// (build.cmd, pull requests) never check.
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
        public const string Repository = "wim-to/stay-awake";
        public const string AssetName = "Stay-Awake.exe";
        public const int FirstCheckMs = 30 * 1000;
        public const int CheckEveryMs = 6 * 60 * 60 * 1000;
        // The app is about 0.1 MB. A release file far bigger than that is not downloaded.
        public const long MaxDownloadBytes = 20 * 1024 * 1024;

        // "v1.2.3" or "1.2.3" to a version; anything else is null.
        public static Version ParseTag(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return null;
            string s = tag.StartsWith("v", StringComparison.Ordinal) ? tag.Substring(1) : tag;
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
        // SHA-256 checksum, downloaded from github.com over https, of a size the app can be.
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
                if (url == null || !url.StartsWith("https://github.com/" + Repository + "/releases/download/", StringComparison.Ordinal)) return null;
                if (digest == null || !digest.StartsWith("sha256:", StringComparison.Ordinal)) return null;
                string hex = digest.Substring("sha256:".Length).ToLowerInvariant();
                if (hex.Length != 64) return null;
                if (!SizeAllowed(Get(asset, "size"))) return null;
                string page = Str(json, "html_url");
                if (page == null || !page.StartsWith("https://github.com/" + Repository + "/releases/", StringComparison.Ordinal)) page = "https://github.com/" + Repository + "/releases/latest";
                return new ReleaseInfo { Version = version, DownloadUrl = url, Sha256 = hex, PageUrl = page };
            }
            return null;
        }

        // The size GitHub lists for the file. A release without one is still taken: the checksum
        // decides what is installed, the size only keeps a huge file from being downloaded.
        public static bool SizeAllowed(object size)
        {
            if (size == null) return true;
            long bytes;
            if (size is int) bytes = (int)size;
            else if (size is long) bytes = (long)size;
            else return false;
            return bytes > 0 && bytes <= MaxDownloadBytes;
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

        // For the screenshots only: "--show-update-notice 1.5.0" shows the update notice for that
        // version. Null in a build that updates itself (a release), and for anything that is not
        // a version.
        public const string PreviewSwitch = "--show-update-notice";

        public static string PreviewVersion(string[] args, Version current)
        {
            if (args == null || UpdatesEnabled(current)) return null;
            int at = Array.IndexOf(args, PreviewSwitch);
            if (at < 0 || at + 1 >= args.Length) return null;
            Version version = ParseTag(args[at + 1]);
            return version == null ? null : version.ToString(3);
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

    // The file steps of an update, on the paths they are given, so tests/UpdateLogicTests.cs can
    // run them in a folder of its own.
    internal static class UpdateFiles
    {
        // Installs "<app>.new" as the app: the running app is renamed to "<app>.old" (Windows
        // allows renaming a running program) and the new file gets the app's name. False, with
        // the app left as it was, when the new file is missing, no longer matches its checksum
        // or cannot be moved.
        public static bool Swap(string exePath, string sha256Hex, Action<string> log)
        {
            string newPath = exePath + ".new", oldPath = exePath + ".old";
            if (!File.Exists(newPath)) return false;
            try
            {
                // The file has been on disk since the download: check it again before it becomes the app.
                if (!UpdateLogic.HashMatches(File.ReadAllBytes(newPath), sha256Hex))
                {
                    log("The saved update no longer matches its checksum; it is not installed");
                    TryDelete(newPath);
                    return false;
                }
                TryDelete(oldPath);
                File.Move(exePath, oldPath);
                try { File.Move(newPath, exePath); }
                catch
                {
                    try { File.Move(oldPath, exePath); }
                    catch (Exception e) { log("Could not put the app back after a failed update; it is now at " + oldPath + ": " + e.Message); }
                    throw;
                }
                return true;
            }
            catch (Exception e)
            {
                log("Could not install the update: " + e.Message);
                return false;
            }
        }

        // Saves a download as "<app>.new", but only when it matches its checksum. False when it
        // does not match or cannot be written; nothing is left behind then.
        public static bool SaveVerified(string exePath, byte[] data, string sha256Hex, Action<string> log)
        {
            string newPath = exePath + ".new";
            if (!UpdateLogic.HashMatches(data, sha256Hex))
            {
                log("Update download did not match its checksum");
                TryDelete(newPath);
                return false;
            }
            try
            {
                File.WriteAllBytes(newPath, data);
                return true;
            }
            catch (Exception e)
            {
                log("Could not save the update next to the app: " + e.Message);
                TryDelete(newPath);
                return false;
            }
        }

        // Left over from the previous update.
        public static void CleanUp(string exePath)
        {
            TryDelete(exePath + ".old");
            UpdateFiles.TryDelete(exePath + ".new");
        }

        public static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }

    // Checks, downloads and installs. The new version is saved next to the app as
    // "<app>.exe.new"; installing renames the running app to "<app>.exe.old" (Windows allows
    // renaming a running program) and the new file to the app's name.
    internal sealed class Updater
    {
        private readonly Control owner;
        private readonly Action<string, bool> onReady;   // version, and whether it is saved next to the app
        private readonly string exePath;
        private readonly Version current;
        private System.Windows.Forms.Timer firstTimer, everyTimer;
        private int checking;
        private ReleaseInfo ready;          // the newer release the window was told about, or null
        private bool readyOnlyOnline;       // it is not saved next to the app: open the release page instead
        private bool installed;             // swapped in during this run: nothing more to do

        public Updater(Control owner, Action<string, bool> onReady)
        {
            this.owner = owner;
            this.onReady = onReady;
            exePath = Application.ExecutablePath;
            current = Assembly.GetExecutingAssembly().GetName().Version;
        }

        public void Start()
        {
            UpdateFiles.CleanUp(exePath);
            if (!UpdateLogic.UpdatesEnabled(current)) return;

            firstTimer = new System.Windows.Forms.Timer { Interval = UpdateLogic.FirstCheckMs };
            firstTimer.Tick += delegate { firstTimer.Stop(); Check(); };
            firstTimer.Start();
            everyTimer = new System.Windows.Forms.Timer { Interval = UpdateLogic.CheckEveryMs };
            everyTimer.Tick += delegate { Check(); };
            everyTimer.Start();
        }

        // Downloads in the background; tells the window on its own thread when it is ready. Once
        // the window knows about a newer version, nothing is checked or downloaded again in this run.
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
                    // No download when it cannot be saved (the app is in a folder that cannot be
                    // written to): the window then offers the release page.
                    bool saved = CanSave(exePath + ".new");
                    if (saved)
                    {
                        byte[] data;
                        using (var web = NewClient()) data = web.DownloadData(info.DownloadUrl);
                        // A download that does not match, or a file that is held by something
                        // else for a moment: nothing is offered, and the next check tries again.
                        if (!UpdateFiles.SaveVerified(exePath, data, info.Sha256, Log)) return;
                    }
                    owner.BeginInvoke(new Action(delegate
                    {
                        ready = info;
                        readyOnlyOnline = !saved;
                        onReady(info.Version.ToString(3), saved);
                    }));
                }
                catch (Exception e)
                {
                    // Offline or GitHub unreachable: the next check tries again.
                    Log("Update check failed: " + e.Message);
                    UpdateFiles.TryDelete(exePath + ".new");
                }
                finally
                {
                    Interlocked.Exchange(ref checking, 0);
                }
            });
        }

        // "Restart": install and start the new version, with these command-line arguments (the
        // session to carry on with). False if it could not be installed or started; the app then
        // keeps running.
        public bool InstallAndRestart(string arguments)
        {
            if (ready == null) return false;
            if (readyOnlyOnline)
            {
                OpenReleasePage();
                return false;
            }
            if (!installed && !Swap())
            {
                // It cannot be installed from here any more: the window offers the release page.
                readyOnlyOnline = true;
                onReady(ready.Version.ToString(3), false);
                OpenReleasePage();
                return false;
            }
            try
            {
                Process.Start(exePath, arguments ?? "");
                return true;
            }
            catch (Exception e)
            {
                Log("The update is installed, but the new version could not be started: " + e.Message);
                return false;
            }
        }

        // When the app exits: install quietly, so the next start is the new version.
        public void InstallOnExit()
        {
            if (ready != null && !readyOnlyOnline && !installed) Swap();
        }

        private bool Swap()
        {
            if (!UpdateFiles.Swap(exePath, ready.Sha256, Log)) return false;
            installed = true;
            return true;
        }

        public void OpenReleasePage()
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

        // Whether a file can be written at this path. Leaves an empty file behind when it can;
        // the download then replaces it.
        private static bool CanSave(string path)
        {
            try
            {
                using (new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None)) { }
                return true;
            }
            catch (Exception e)
            {
                Log("Cannot save an update next to the app: " + e.Message);
                return false;
            }
        }

        private static void Log(string message)
        {
            Trace.WriteLine("Stay Awake: " + message);
        }
    }
}
