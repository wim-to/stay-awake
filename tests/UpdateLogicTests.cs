// Unit tests for the update logic in Updater.cs (UpdateLogic). No test framework is needed:
// tests/run-tests.cmd compiles this file with Updater.cs and runs it; it exits with 1 on a failure.
// C# 5 only (the compiler that ships with Windows).

using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace StayAwake.Tests
{
    internal static class UpdateLogicTests
    {
        private static int failures;

        private static void Check(bool ok, string what)
        {
            Console.WriteLine((ok ? "ok   " : "FAIL ") + what);
            if (!ok) failures++;
        }

        private static string Sha256Hex(byte[] data)
        {
            using (var sha = SHA256.Create())
            {
                var sb = new StringBuilder();
                foreach (byte b in sha.ComputeHash(data)) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        private static Dictionary<string, object> Release(string tag, string name, string url, string digest)
        {
            var asset = new Dictionary<string, object> { { "name", name }, { "browser_download_url", url }, { "digest", digest } };
            return new Dictionary<string, object>
            {
                { "tag_name", tag },
                { "html_url", "https://github.com/wim-to/stay-awake/releases/tag/" + tag },
                { "assets", new object[] { asset } },
            };
        }

        private static int Main()
        {
            // Versions
            Check(UpdateLogic.ParseTag("v1.2.3").Equals(new Version(1, 2, 3)), "a tag like v1.2.3 is a version");
            Check(UpdateLogic.ParseTag("1.2.3").Equals(new Version(1, 2, 3)), "a tag without v is a version too");
            Check(UpdateLogic.ParseTag("v1.2") == null && UpdateLogic.ParseTag("v1.2.3-beta") == null && UpdateLogic.ParseTag("") == null && UpdateLogic.ParseTag(null) == null,
                "anything else is not a version");
            Check(UpdateLogic.IsNewer(new Version(1, 2, 4), new Version(1, 2, 3, 0)), "1.2.4 is newer than 1.2.3");
            Check(UpdateLogic.IsNewer(new Version(1, 10, 0), new Version(1, 9, 9, 0)), "1.10.0 is newer than 1.9.9");
            Check(!UpdateLogic.IsNewer(new Version(1, 2, 3), new Version(1, 2, 3, 0)), "the same version is not newer");
            Check(!UpdateLogic.IsNewer(new Version(1, 2, 2), new Version(1, 2, 3, 0)), "an older version is not newer");
            Check(!UpdateLogic.UpdatesEnabled(new Version(0, 0, 0, 0)), "a 0.0.0 build (build.cmd, pull requests) never updates");
            Check(UpdateLogic.UpdatesEnabled(new Version(1, 0, 0, 0)), "a released build updates");
            Check(UpdateLogic.FirstCheckMs == 30 * 1000 && UpdateLogic.CheckEveryMs == 6 * 60 * 60 * 1000, "checks 30 seconds after start and every 6 hours");

            // The update notice for the screenshots
            var testBuild = new Version(0, 0, 0, 0);
            Check(UpdateLogic.PreviewVersion(new[] { "--show-update-notice", "1.5.0" }, testBuild) == "1.5.0", "a test build shows the update notice for the screenshots");
            Check(UpdateLogic.PreviewVersion(new[] { "--show-update-notice", "v1.5.0" }, testBuild) == "1.5.0", "the notice shows the version without the v");
            Check(UpdateLogic.PreviewVersion(new[] { "--show-update-notice", "1.5.0" }, new Version(1, 4, 0, 0)) == null, "a released build ignores --show-update-notice");
            Check(UpdateLogic.PreviewVersion(new[] { "--show-update-notice", "anything at all" }, testBuild) == null
                && UpdateLogic.PreviewVersion(new[] { "--show-update-notice" }, testBuild) == null
                && UpdateLogic.PreviewVersion(new string[0], testBuild) == null
                && UpdateLogic.PreviewVersion(null, testBuild) == null,
                "--show-update-notice only shows a real version number");

            // Release answer from GitHub
            byte[] exe = Encoding.UTF8.GetBytes("pretend program");
            string hex = Sha256Hex(exe);
            string url = "https://github.com/wim-to/stay-awake/releases/download/v1.3.0/Stay-Awake.exe";
            var info = UpdateLogic.ReadRelease(Release("v1.3.0", "Stay-Awake.exe", url, "sha256:" + hex.ToUpperInvariant()));
            Check(info != null && info.Version.Equals(new Version(1, 3, 0)) && info.DownloadUrl == url && info.Sha256 == hex, "reads the version, download and checksum");
            Check(UpdateLogic.ReadRelease(Release("v1.3.0", "Other.exe", url, "sha256:" + hex)) == null, "ignores a release without Stay-Awake.exe");
            Check(UpdateLogic.ReadRelease(Release("v1.3.0", "Stay-Awake.exe", url, null)) == null, "refuses a file without a checksum");
            Check(UpdateLogic.ReadRelease(Release("v1.3.0", "Stay-Awake.exe", "https://example.com/Stay-Awake.exe", "sha256:" + hex)) == null, "refuses a download from anywhere but this repository's releases");
            Check(UpdateLogic.ReadRelease(Release("v1.3.0", "Stay-Awake.exe", url.Replace("/wim-to/", "/wimvdon/"), "sha256:" + hex)) == null, "refuses a download from the old repository address");
            Check(UpdateLogic.ReadRelease(Release("latest", "Stay-Awake.exe", url, "sha256:" + hex)) == null, "refuses a release without a version tag");
            Check(UpdateLogic.ReadRelease(null) == null, "no answer, no update");
            Check(UpdateLogic.ReadRelease(Release("v1.3.0", "Stay-Awake.exe", url.Replace("https://github.com/", "HTTPS://GITHUB.COM/"), "sha256:" + hex)) == null, "the download address is compared letter for letter");
            Check(UpdateLogic.ReadRelease(Release("v1.3.0", "Stay-Awake.exe", url, "SHA256:" + hex)) == null, "the checksum must be written as sha256:");
            Check(UpdateLogic.ParseTag("V1.2.3") == null, "a tag with a capital V is not a version");

            // Checksum
            Check(UpdateLogic.HashMatches(exe, hex), "a download with the right checksum is accepted");
            Check(!UpdateLogic.HashMatches(Encoding.UTF8.GetBytes("changed"), hex), "a changed download is refused");

            Console.WriteLine(failures == 0 ? "All tests passed." : failures + " test(s) failed.");
            return failures == 0 ? 0 : 1;
        }
    }
}
