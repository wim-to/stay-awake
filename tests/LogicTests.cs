// Unit tests for the window's plain logic in Logic.cs (AwakeLogic, ColorLogic). No test framework
// is needed: tests/run-tests.cmd compiles this file with Logic.cs and runs it; it exits with 1 on
// a failure. C# 5 only (the compiler that ships with Windows).

using System;
using System.Drawing;

namespace StayAwake.Tests
{
    internal static class LogicTests
    {
        private static int failures;

        private static void Check(bool ok, string what)
        {
            Console.WriteLine((ok ? "ok   " : "FAIL ") + what);
            if (!ok) failures++;
        }

        // A date or time as the window shows it: its spaces do not break.
        private static string Shown(DateTime time, string format)
        {
            return time.ToString(format).Replace(' ', '\u00A0');
        }

        private static int Main()
        {
            // The choices in the dropdowns
            Check(AwakeLogic.KeepAwakeChoices.Length == 2
                && AwakeLogic.KeepAwakeChoices[AwakeLogic.UntilStopped] == "Until stopped"
                && AwakeLogic.KeepAwakeChoices[AwakeLogic.Timed] == "For a set time",
                "Keep awake offers Until stopped and For a set time");
            Check(AwakeLogic.ScreenChoices.Length == 3
                && AwakeLogic.ScreenChoices[AwakeLogic.ScreenTimeout] == "Turn off after normal time-out"
                && AwakeLogic.ScreenChoices[AwakeLogic.ScreenOffNow] == "Turn off now"
                && AwakeLogic.ScreenChoices[AwakeLogic.ScreenOn] == "Keep screen on",
                "Screen offers the three screen choices");

            // Start is allowed
            Check(AwakeLogic.CanStart(false, AwakeLogic.UntilStopped, 0, 0), "until stopped can always start");
            Check(AwakeLogic.CanStart(false, AwakeLogic.Timed, 0, 1), "a set time of 1 minute can start");
            Check(AwakeLogic.CanStart(false, AwakeLogic.Timed, 2, 0), "a set time of 2 hours can start");
            Check(!AwakeLogic.CanStart(false, AwakeLogic.Timed, 0, 0), "a set time of 0 minutes cannot start");
            Check(AwakeLogic.CanStart(true, AwakeLogic.Timed, 0, 0), "Stop is always possible while active");
            Check(AwakeLogic.Duration(1, 30) == TimeSpan.FromMinutes(90), "1 hour and 30 minutes is 90 minutes");

            // Texts
            Check(AwakeLogic.Clock(new TimeSpan(0, 42, 10)) == "0:42:10", "the clock shows hours, minutes and seconds");
            Check(AwakeLogic.Clock(new TimeSpan(4, 4, 5, 9)) == "100:05:09", "the clock counts past 24 hours");
            Check(AwakeLogic.Clock(TimeSpan.FromSeconds(-5)) == "0:00:00", "the clock never goes below zero");

            var start = new DateTime(2026, 1, 2, 10, 0, 0);
            var now = new DateTime(2026, 1, 2, 10, 42, 10);
            DateTime? noEnd = null;
            DateTime? end = new DateTime(2026, 1, 2, 11, 0, 0);
            Check(AwakeLogic.BigText(false, now, start, noEnd) == "Off", "off shows Off");
            Check(AwakeLogic.BigText(true, now, start, noEnd) == "On for 0:42:10", "until stopped shows how long it has been on");
            Check(AwakeLogic.BigText(true, now, start, end) == "0:17:50 left", "a set time shows what is left");

            Check(AwakeLogic.IdleDetail(AwakeLogic.Timed, 0, 0) == "Choose at least 1 minute.", "a set time of 0 minutes asks for at least 1 minute");
            Check(AwakeLogic.IdleDetail(AwakeLogic.Timed, 0, 5) == "Normal power settings apply.", "a valid set time shows the normal text");
            Check(AwakeLogic.IdleDetail(AwakeLogic.UntilStopped, 0, 0) == "Normal power settings apply.", "until stopped shows the normal text");

            Check(AwakeLogic.ActiveDetail(AwakeLogic.ScreenOn, noEnd, now) == "PC and screen kept on. Runs until you press Stop.", "screen on, until stopped");
            Check(AwakeLogic.ActiveDetail(AwakeLogic.ScreenOffNow, noEnd, now).StartsWith("PC kept awake, screen turned off."), "screen turned off");
            Check(AwakeLogic.ActiveDetail(AwakeLogic.ScreenTimeout, noEnd, now).StartsWith("PC kept awake, screen follows normal time-out."), "screen follows the time-out");
            Check(AwakeLogic.ActiveDetail(AwakeLogic.ScreenOn, end, now) == "PC and screen kept on. Until " + Shown(end.Value, "t") + ".", "a set time says until when");

            // The tray icon uses the window's words: Off, On, until stopped
            Check(AwakeLogic.TrayTip(false, noEnd, now) == "Stay Awake: off", "tray text while off");
            Check(AwakeLogic.TrayTip(true, noEnd, now) == "Stay Awake: on until stopped", "tray text until stopped");
            Check(AwakeLogic.TrayTip(true, end, now) == "Stay Awake: on until " + Shown(end.Value, "t"), "tray text for a set time");
            Check(AwakeLogic.TrayTip(true, end, now).Length <= 63, "tray text fits what Windows allows");

            // A set time that ends on another day says which day
            DateTime? endTomorrow = new DateTime(2026, 1, 3, 15, 0, 0);
            DateTime? endAfterMidnight = new DateTime(2026, 1, 3, 0, 10, 0);
            Check(AwakeLogic.EndText(end.Value, now) == Shown(end.Value, "t"), "an end later today shows the time only");
            Check(AwakeLogic.EndText(endTomorrow.Value, now) == Shown(endTomorrow.Value, "g"), "an end on another day shows the date and the time");
            Check(AwakeLogic.EndText(endTomorrow.Value, now) != AwakeLogic.EndText(new DateTime(2026, 1, 2, 15, 0, 0), now), "3 PM tomorrow does not read as 3 PM today");
            Check(AwakeLogic.EndText(endAfterMidnight.Value, new DateTime(2026, 1, 2, 23, 50, 0)) == Shown(endAfterMidnight.Value, "g"), "an end just after midnight shows the date");
            Check(AwakeLogic.ActiveDetail(AwakeLogic.ScreenOn, endTomorrow, now) == "PC and screen kept on. Until " + Shown(endTomorrow.Value, "g") + ".", "the window says the day of an end on another day");
            Check(AwakeLogic.TrayTip(true, endTomorrow, now) == "Stay Awake: on until " + Shown(endTomorrow.Value, "g"), "the tray text says the day of an end on another day");
            Check(AwakeLogic.TrayTip(true, endTomorrow, now).Length <= 63, "tray text with a date fits what Windows allows");

            Check(!AwakeLogic.EndText(endTomorrow.Value, now).Contains(" ") && !AwakeLogic.EndText(new DateTime(2026, 1, 3, 15, 0, 0), now).Contains(" "),
                "the date and the time of an end are never split over two lines");
            Check(AwakeLogic.TrayTip(true, new DateTime(2026, 1, 3, 15, 0, 0), now).Length <= 63 && AwakeLogic.TrayTip(true, null, now).Length <= 63, "every tray text fits what Windows allows");

            // What Windows is asked for
            Check(AwakeLogic.ExecutionFlags(AwakeLogic.ScreenOn) == 0x80000003, "Keep screen on asks Windows to keep the PC and the screen on");
            Check(AwakeLogic.ExecutionFlags(AwakeLogic.ScreenTimeout) == 0x80000001, "Turn off after normal time-out asks for the PC only");
            Check(AwakeLogic.ExecutionFlags(AwakeLogic.ScreenOffNow) == 0x80000001, "Turn off now asks for the PC only");
            Check(AwakeLogic.ReleaseFlags == 0x80000000, "Stop asks for nothing any more");

            // The end of a set time
            DateTime endUtc = new DateTime(2026, 1, 2, 15, 0, 0, DateTimeKind.Utc);
            Check(!AwakeLogic.IsOver(endUtc, endUtc.AddSeconds(-1)), "a set time is not over one second before its end");
            Check(AwakeLogic.IsOver(endUtc, endUtc), "a set time is over at its end");
            Check(AwakeLogic.IsOver(endUtc, endUtc.AddHours(5)), "a set time is over when the PC wakes up after its end");
            Check(!AwakeLogic.IsOver(null, endUtc.AddYears(5)), "until stopped is never over");

            // A click on a dropdown right after its list closed
            Check(AwakeLogic.ClosedJustNow(1000, 900), "a click 100 ms after the list closed is the click that closed it");
            Check(!AwakeLogic.ClosedJustNow(1000, 700), "a click 300 ms later opens the list");
            Check(!AwakeLogic.ClosedJustNow(unchecked(1000 + 25 * 24 * 3600 * 1000), 1000), "after 25 days without a click the list still opens");
            Check(!AwakeLogic.ClosedJustNow(unchecked(1000 + 40 * 24 * 3600 * 1000), 1000), "after 40 days without a click the list still opens");
            Check(AwakeLogic.ClosedJustNow(int.MinValue + 50, int.MaxValue - 50), "the guard still works when Windows' counter starts again");
            Check(!AwakeLogic.ClosedJustNow(int.MinValue + 500, int.MaxValue - 50), "and it ends 250 ms later then too");

            // The keys a duration field takes
            Check(AwakeLogic.IsPlainDigit('0') && AwakeLogic.IsPlainDigit('9'), "0 to 9 can be typed in a duration field");
            Check(!AwakeLogic.IsPlainDigit('\u0663') && !AwakeLogic.IsPlainDigit('\uFF13') && !AwakeLogic.IsPlainDigit('a') && !AwakeLogic.IsPlainDigit('-'),
                "digits the field cannot read, letters and signs cannot be typed");
            Check(AwakeLogic.TypedNumber("\u0663", 0, 59) == null, "a digit that cannot be typed changes nothing when pasted");

            // What is typed in a duration field
            Check(AwakeLogic.TypedNumber("5", 0, 59) == 5 && AwakeLogic.TypedNumber("59", 0, 59) == 59 && AwakeLogic.TypedNumber("0", 0, 59) == 0, "a number inside the range is taken as typed");
            Check(AwakeLogic.TypedNumber("90", 0, 59) == 59 && AwakeLogic.TypedNumber("600", 0, 59) == 59, "more minutes than fit become 59, not the first digit");
            Check(AwakeLogic.TypedNumber("999", 0, 999) == 999, "999 hours is the most");
            Check(AwakeLogic.TypedNumber("3", 5, 9) == 5, "a number below the range becomes the lowest");
            Check(!AwakeLogic.TypedNumber("", 0, 59).HasValue && !AwakeLogic.TypedNumber(null, 0, 59).HasValue, "an empty field keeps the value it had");
            Check(!AwakeLogic.TypedNumber("-5", 0, 59).HasValue && !AwakeLogic.TypedNumber("1e2", 0, 59).HasValue && !AwakeLogic.TypedNumber(" 7", 0, 59).HasValue
                && !AwakeLogic.TypedNumber("abc", 0, 59).HasValue && !AwakeLogic.TypedNumber("99999999999999999999", 0, 59).HasValue, "pasted text that is not a plain number keeps the value it had");

            // The end is kept in UTC and shown in local time
            var setEnd = new DateTime(2026, 3, 29, 0, 30, 0, DateTimeKind.Utc);
            Check(AwakeLogic.LocalEnd(setEnd).Value == setEnd.ToLocalTime() && AwakeLogic.LocalEnd(setEnd).Value.Kind == DateTimeKind.Local, "the end is shown in local time");
            Check(!AwakeLogic.LocalEnd(null).HasValue, "until stopped has no end to show");
            Check(AwakeLogic.BigText(true, setEnd.AddMinutes(-90), setEnd.AddHours(-2), setEnd) == "1:30:00 left", "what is left is counted in UTC, so a clock change does not move it");

            // "Restart to update" hands the running session to the new version
            var nowUtc = new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc);
            DateTime in2Hours = nowUtc.AddHours(2);
            DateTime hourAgo = nowUtc.AddHours(-1);
            Check(AwakeLogic.ResumeArguments(null, AwakeLogic.ScreenOn, hourAgo) == "--resume 0 2 " + hourAgo.Ticks, "until stopped is handed on as --resume 0, the screen choice and the start");
            Check(AwakeLogic.ResumeArguments(in2Hours, AwakeLogic.ScreenTimeout, hourAgo) == "--resume " + in2Hours.Ticks + " 0 " + hourAgo.Ticks, "a set time is handed on as its end, the screen choice and the start");
            ResumeState resumed = AwakeLogic.ParseResume(AwakeLogic.ResumeArguments(in2Hours, AwakeLogic.ScreenOffNow, hourAgo).Split(' '), nowUtc);
            Check(resumed != null && resumed.EndUtc == in2Hours && resumed.EndUtc.Value.Kind == DateTimeKind.Utc && resumed.Screen == AwakeLogic.ScreenOffNow, "the new version reads the end and the screen choice back");
            Check(resumed != null && resumed.StartUtc == hourAgo && resumed.StartUtc.Value.Kind == DateTimeKind.Utc, "the new version reads the start back, so \"On for\" counts on");
            resumed = AwakeLogic.ParseResume(new[] { "--resume", "0", "2", nowUtc.Ticks.ToString() }, nowUtc);
            Check(resumed != null && resumed.StartUtc == nowUtc, "a start of this very moment is accepted");
            resumed = AwakeLogic.ParseResume(new[] { "--resume", in2Hours.Ticks.ToString(), "1" }, nowUtc);
            Check(resumed != null && resumed.EndUtc == in2Hours && !resumed.StartUtc.HasValue, "a session handed on by an older version, without a start, is still carried on");
            foreach (string badStart in new[] { nowUtc.AddSeconds(1).Ticks.ToString(), "0", "-1", "soon", "", "9223372036854775807", "99999999999999999999", "--other" })
            {
                resumed = AwakeLogic.ParseResume(new[] { "--resume", in2Hours.Ticks.ToString(), "1", badStart }, nowUtc);
                Check(resumed != null && resumed.EndUtc == in2Hours && resumed.Screen == AwakeLogic.ScreenOffNow && !resumed.StartUtc.HasValue, "a start that makes no sense (" + badStart + ") is left out and the session is carried on");
            }
            Check(AwakeLogic.SetTime(hourAgo, in2Hours) == TimeSpan.FromHours(3), "the set time is the time from start to end");
            Check(AwakeLogic.SetTime(nowUtc.AddMilliseconds(3), nowUtc.AddMinutes(90)) == TimeSpan.FromMinutes(90), "the set time is in whole minutes");
            Check(AwakeLogic.SetTime(in2Hours, hourAgo) == TimeSpan.Zero, "an end before the start gives no set time");
            resumed = AwakeLogic.ParseResume(new[] { "--resume", "0", "2" }, nowUtc);
            Check(resumed != null && !resumed.EndUtc.HasValue && resumed.Screen == AwakeLogic.ScreenOn, "the new version reads until stopped back");
            resumed = AwakeLogic.ParseResume(new[] { "--resume", nowUtc.AddHours(1000).Ticks.ToString(), "0" }, nowUtc);
            Check(resumed != null, "an end exactly 1000 hours away is accepted");
            string good = in2Hours.Ticks.ToString();
            Check(AwakeLogic.ParseResume(new string[0], nowUtc) == null && AwakeLogic.ParseResume(null, nowUtc) == null, "without --resume the app starts as Off");
            Check(AwakeLogic.ParseResume(new[] { "--resume" }, nowUtc) == null && AwakeLogic.ParseResume(new[] { "--resume", good }, nowUtc) == null, "--resume with a part missing is ignored");
            Check(AwakeLogic.ParseResume(new[] { "--resume", nowUtc.Ticks.ToString(), "2" }, nowUtc) == null
                && AwakeLogic.ParseResume(new[] { "--resume", nowUtc.AddMinutes(-1).Ticks.ToString(), "2" }, nowUtc) == null
                && AwakeLogic.ParseResume(new[] { "--resume", "1", "2" }, nowUtc) == null, "an end that has passed is ignored");
            Check(AwakeLogic.ParseResume(new[] { "--resume", (nowUtc.AddHours(1000).Ticks + 1).ToString(), "2" }, nowUtc) == null
                && AwakeLogic.ParseResume(new[] { "--resume", "9223372036854775807", "2" }, nowUtc) == null
                && AwakeLogic.ParseResume(new[] { "--resume", "99999999999999999999", "2" }, nowUtc) == null, "an end more than 1000 hours away is ignored");
            Check(AwakeLogic.ParseResume(new[] { "--resume", "-1", "2" }, nowUtc) == null
                && AwakeLogic.ParseResume(new[] { "--resume", " " + good, "2" }, nowUtc) == null
                && AwakeLogic.ParseResume(new[] { "--resume", "1e18", "2" }, nowUtc) == null
                && AwakeLogic.ParseResume(new[] { "--resume", "forever", "2" }, nowUtc) == null
                && AwakeLogic.ParseResume(new[] { "--resume", "", "2" }, nowUtc) == null, "an end that is not a plain number is ignored");
            Check(AwakeLogic.ParseResume(new[] { "--resume", good, "3" }, nowUtc) == null
                && AwakeLogic.ParseResume(new[] { "--resume", good, "-1" }, nowUtc) == null
                && AwakeLogic.ParseResume(new[] { "--resume", good, "02" }, nowUtc) == null
                && AwakeLogic.ParseResume(new[] { "--resume", good, "on" }, nowUtc) == null, "a screen choice that does not exist is ignored");

            // Only one Stay Awake runs at a time; after "Restart to update" the new one waits for the old one
            Check(AwakeLogic.RestartArguments(false, null, AwakeLogic.ScreenOn, hourAgo, false) == "--restarted", "a restart while off is handed on as --restarted");
            Check(AwakeLogic.RestartArguments(false, in2Hours, AwakeLogic.ScreenOn, hourAgo, false) == "--restarted", "a restart while off hands on no session");
            Check(AwakeLogic.RestartArguments(true, null, AwakeLogic.ScreenOn, hourAgo, false) == "--restarted --resume 0 2 " + hourAgo.Ticks, "a restart while on until stopped hands on the session");
            Check(AwakeLogic.RestartArguments(true, in2Hours, AwakeLogic.ScreenTimeout, hourAgo, false) == "--restarted --resume " + in2Hours.Ticks + " 0 " + hourAgo.Ticks, "a restart during a set time hands on its end");
            resumed = AwakeLogic.ParseResume(AwakeLogic.RestartArguments(true, in2Hours, AwakeLogic.ScreenOffNow, hourAgo, false).Split(' '), nowUtc);
            Check(resumed != null && resumed.EndUtc == in2Hours && resumed.Screen == AwakeLogic.ScreenOffNow && resumed.StartUtc == hourAgo, "the new version reads the session back after --restarted");
            Check(AwakeLogic.ParseResume(AwakeLogic.RestartArguments(false, null, AwakeLogic.ScreenOn, hourAgo, false).Split(' '), nowUtc) == null, "after a restart while off the app starts as Off");
            Check(AwakeLogic.InstanceWaitMs(new string[0]) == 0 && AwakeLogic.InstanceWaitMs(null) == 0, "a copy started by a person does not wait for the running one");
            Check(AwakeLogic.InstanceWaitMs(new[] { "--show-update-notice", "1.5.0" }) == 0 && AwakeLogic.InstanceWaitMs(new[] { "restarted" }) == 0, "other arguments do not make it wait");
            Check(AwakeLogic.InstanceWaitMs(AwakeLogic.RestartArguments(false, null, AwakeLogic.ScreenOn, hourAgo, false).Split(' ')) == 10000, "after a restart while off the new copy waits up to 10 seconds");
            Check(AwakeLogic.InstanceWaitMs(AwakeLogic.RestartArguments(true, in2Hours, AwakeLogic.ScreenOn, hourAgo, false).Split(' ')) == 10000, "after a restart while on the new copy waits up to 10 seconds");
            Check(AwakeLogic.InstanceWaitMs(new[] { "--resume", "0", "2" }) == 10000, "a copy that only gets --resume waits too");

            // "Start automatically when opened" is for a person or Windows opening the app, not for a restart
            Check(AwakeLogic.StartsWhenOpened(true, new string[0]) && AwakeLogic.StartsWhenOpened(true, null) && AwakeLogic.StartsWhenOpened(true, new[] { "--tray" }), "with the setting on, opening the app starts keeping awake");
            Check(!AwakeLogic.StartsWhenOpened(false, new string[0]), "with the setting off, opening the app stays Off");
            Check(!AwakeLogic.StartsWhenOpened(true, AwakeLogic.RestartArguments(false, null, AwakeLogic.ScreenOn, hourAgo, false).Split(' ')), "a restart to update while Off stays Off, also with the setting on");
            Check(!AwakeLogic.StartsWhenOpened(true, new[] { "--restarted", "--resume", nowUtc.AddSeconds(-1).Ticks.ToString(), "2" }), "a set time that ended during the restart does not start again without an end");

            // Opened by Windows at sign-in: only the tray icon
            Check(AwakeLogic.StartsInTray(new[] { "--tray" }) && !AwakeLogic.StartsInTray(new string[0]) && !AwakeLogic.StartsInTray(null) && !AwakeLogic.StartsInTray(new[] { "tray" }), "--tray opens the app without its window");
            Check(AwakeLogic.InstanceWaitMs(new[] { "--tray" }) == 0, "a copy opened at sign-in does not wait for a running one");
            string hiddenRestart = AwakeLogic.RestartArguments(true, in2Hours, AwakeLogic.ScreenOffNow, hourAgo, true);
            Check(AwakeLogic.StartsInTray(hiddenRestart.Split(' ')) && AwakeLogic.InstanceWaitMs(hiddenRestart.Split(' ')) == 10000, "a restart from the tray stays in the tray");
            resumed = AwakeLogic.ParseResume(hiddenRestart.Split(' '), nowUtc);
            Check(resumed != null && resumed.EndUtc == in2Hours && resumed.StartUtc == hourAgo, "a restart from the tray hands on the session as well");

            // The entry in Windows' list of startup apps
            string exe = @"C:\Users\Jo Doe\Programs\Stay Awake.exe";
            Check(SignInLogic.Command(exe) == "\"" + exe + "\" --tray", "the startup entry has the path in quotes, so a space in it does no harm");
            Check(SignInLogic.ExePath(SignInLogic.Command(exe)) == exe, "the path is read back from the startup entry");
            Check(SignInLogic.ExePath(null) == null && SignInLogic.ExePath("") == null && SignInLogic.ExePath("C:\\app.exe") == null && SignInLogic.ExePath("\"C:\\app.exe") == null && SignInLogic.ExePath("\"\"") == null, "an entry that this app did not write has no path");
            Check(SignInLogic.IsOn(SignInLogic.Command(exe), null, exe), "an entry that Windows says nothing about is on");
            Check(!SignInLogic.IsOn(null, null, exe) && !SignInLogic.IsOn("", new byte[] { 2, 0, 0 }, exe), "no entry is off");
            Check(SignInLogic.IsOn(SignInLogic.Command(exe), new byte[] { 2, 0, 0, 0 }, exe) && SignInLogic.IsOn(SignInLogic.Command(exe), new byte[] { 6, 0, 0, 0 }, exe) && SignInLogic.IsOn(SignInLogic.Command(exe), new byte[0], exe), "an entry that is allowed in Windows Settings is on");
            Check(!SignInLogic.IsOn(SignInLogic.Command(exe), new byte[] { 3, 0, 0, 0 }, exe) && !SignInLogic.IsOn(SignInLogic.Command(exe), new byte[] { 7, 0, 0, 0 }, exe), "an entry that is turned off in Windows Settings or Task Manager is off");

            Check(SignInLogic.IsOn(SignInLogic.Command(exe.ToLowerInvariant()), null, exe), "Windows paths are the same in capitals and small letters");
            Check(!SignInLogic.IsOn(SignInLogic.Command(@"C:\Users\Jo Doe\Downloads\Stay-Awake.exe"), null, exe), "an entry for a copy in another folder does not show as on");

            // Small screens: lower setting cards when the window would not fit
            Check(AwakeLogic.CardHeight(600, 1000, 64, 48) == 64 && AwakeLogic.CardHeight(1000, 1000, 64, 48) == 64, "a window that fits keeps its normal cards");
            Check(AwakeLogic.CardHeight(1001, 1000, 64, 48) == 48, "a window that is higher than the screen gets lower cards");
            Check(AwakeLogic.TopThatFits(100, 500, 0, 700) == 100, "a window that is on the screen stays where it is");
            Check(AwakeLogic.TopThatFits(300, 500, 0, 700) == 200, "a window that grows past the bottom of the screen moves up");
            Check(AwakeLogic.TopThatFits(300, 900, 40, 700) == 40, "the title bar never goes above the screen");

            // The update notice: saved next to the app, or only on the release page
            Check(AwakeLogic.UpdateMessage("1.5.0", true) == "Version 1.5.0 is ready to install.", "a saved update is ready to install");
            Check(AwakeLogic.UpdateMessage("1.5.0", false) == "Version 1.5.0 is available.", "an update that could not be saved is only available");
            Check(AwakeLogic.UpdateButton(true) == "Restart" && AwakeLogic.UpdateButtonName(true) == "Restart to update", "a saved update offers Restart");
            Check(AwakeLogic.UpdateButton(false) == "Download" && AwakeLogic.UpdateButtonName(false) == "Download update", "an update that could not be saved offers Download");
            Check(AwakeLogic.UpdateMenuText("1.5.0", true) == "Restart to update to 1.5.0" && AwakeLogic.UpdateMenuText("1.5.0", false) == "Download version 1.5.0", "the tray menu offers the same");
            Check(AwakeLogic.UpdateBalloon("1.5.0", true).Contains("installs when you exit") && AwakeLogic.UpdateBalloon("1.5.0", true).Contains("Restart to update"), "the tray message for a saved update says it installs on exit");
            Check(!AwakeLogic.UpdateBalloon("1.5.0", false).Contains("install") && AwakeLogic.UpdateBalloon("1.5.0", false).Contains("Download version 1.5.0"), "the tray message for an update that could not be saved does not promise an install");

            Check(AwakeLogic.VersionText(new Version(1, 4, 0, 0)) == "Version 1.4.0", "the version caption has three numbers");
            foreach (string text in new[] { AwakeLogic.IdleDetail(0, 0, 0), AwakeLogic.IdleDetail(1, 0, 0), AwakeLogic.ActiveDetail(0, noEnd, now), AwakeLogic.ActiveDetail(1, end, now), AwakeLogic.ActiveDetail(2, noEnd, now),
                AwakeLogic.TrayTip(false, noEnd, now), AwakeLogic.TrayTip(true, noEnd, now), AwakeLogic.TrayTip(true, end, now) })
                Check(text.IndexOf('\u2014') < 0 && text.IndexOf('\u2013') < 0, "no long dashes in: " + text);

            // Up and Down in a dropdown
            Check(AwakeLogic.Step(0, 1, 3) == 1 && AwakeLogic.Step(1, 1, 3) == 2, "Down goes to the next choice");
            Check(AwakeLogic.Step(2, 1, 3) == 2, "Down stops at the last choice");
            Check(AwakeLogic.Step(1, -1, 3) == 0 && AwakeLogic.Step(0, -1, 3) == 0, "Up stops at the first choice");
            Check(AwakeLogic.Step(7, 0, 3) == 2 && AwakeLogic.Step(-4, 0, 3) == 0, "a choice outside the list becomes the nearest one");

            // Colours
            Check(Math.Abs(ColorLogic.Contrast(Color.Black, Color.White) - 21.0) < 0.01, "black on white is 21:1");
            Check(Math.Abs(ColorLogic.Contrast(Color.White, Color.White) - 1.0) < 0.01, "a colour on itself is 1:1");
            Check(Math.Abs(ColorLogic.Contrast(ColorTranslator.FromHtml("#767676"), Color.White) - 4.54) < 0.02, "#767676 on white is about 4.54:1");
            Check(ColorLogic.Mix(Color.Black, Color.White, 0.5f).R == 128, "mixing black and white halfway gives grey");

            Color blue = ColorTranslator.FromHtml("#0066B4");
            Check(ColorLogic.ReadableFill(blue, Color.White, 4.5).ToArgb() == blue.ToArgb(), "a fill that is readable already stays as it is");
            Color yellow = ColorTranslator.FromHtml("#FFB900");
            Color darker = ColorLogic.ReadableFill(yellow, Color.White, 4.5);
            Check(ColorLogic.Contrast(darker, Color.White) >= 4.5, "a yellow accent is darkened until white text is readable on it");
            Color navy = ColorTranslator.FromHtml("#00188F");
            Color lighter = ColorLogic.ReadableFill(navy, Color.Black, 4.5);
            Check(ColorLogic.Contrast(lighter, Color.Black) >= 4.5, "a dark accent is lightened until black text is readable on it");

            // The app's own text colours on their backgrounds, light and dark, with the default
            // accent and with accents that are hard to read on (at least 4.5:1).
            foreach (bool dark in new[] { false, true })
            {
                foreach (string accent in new[] { "#0078D4", "#FFB900", "#00188F", "#FFFFFF", "#000000" })
                {
                    Palette p = Palette.For(dark, ColorTranslator.FromHtml(accent));
                    string where = (dark ? "dark" : "light") + ", accent " + accent + ": ";
                    Check(ColorLogic.Contrast(p.Fg1, p.Hero) >= 4.5 && ColorLogic.Contrast(p.Fg2, p.Hero) >= 4.5, where + "text on the status card is readable");
                    Check(ColorLogic.Contrast(p.Fg1, p.Card) >= 4.5 && ColorLogic.Contrast(p.Fg2, p.Card) >= 4.5, where + "text on a setting card is readable");
                    Check(ColorLogic.Contrast(p.Fg1, p.Control) >= 4.5 && ColorLogic.Contrast(p.Fg1, p.ControlHover) >= 4.5 && ColorLogic.Contrast(p.Fg1, p.ControlPressed) >= 4.5, where + "text in a dropdown or neutral button is readable");
                    Check(ColorLogic.Contrast(p.Fg2, p.App) >= 4.5, where + "the version caption is readable");
                    Check(ColorLogic.Contrast(p.Fg1, p.SuccessFill) >= 4.5, where + "text on the update notice is readable");
                    Check(ColorLogic.Contrast(p.Fg1, p.Flyout) >= 4.5 && ColorLogic.Contrast(p.Fg1, p.SubtleHover) >= 4.5 && ColorLogic.Contrast(p.Fg1, p.SubtleSelected) >= 4.5, where + "text in a menu is readable");
                    Check(ColorLogic.Contrast(p.OnAccent, p.Accent) >= 4.5 && ColorLogic.Contrast(p.OnAccent, p.AccentHover) >= 4.5 && ColorLogic.Contrast(p.OnAccent, p.AccentPressed) >= 4.5, where + "text on the Start button is readable");
                    Check(ColorLogic.Contrast(p.Accent, p.Card) >= 3.0, where + "the switch that is on stands out from its card");
                }
            }

            // A Windows contrast theme: only the theme's own colours, each text on its own background
            Color back = Color.Black, fore = Color.White, chosen = ColorTranslator.FromHtml("#8EE3F0"), onChosen = ColorTranslator.FromHtml("#263B50"), grey = ColorTranslator.FromHtml("#A6A6A6");
            Palette hc = Palette.HighContrast(back, fore, chosen, onChosen, grey);
            foreach (Color c in new[] { hc.App, hc.Hero, hc.Card, hc.Control, hc.ControlHover, hc.ControlPressed, hc.ControlDisabled, hc.InputActive, hc.SuccessFill, hc.Flyout, hc.SubtleSelected })
                Check(c == back, "contrast theme: every surface has the theme's background");
            foreach (Color c in new[] { hc.Fg1, hc.Fg2, hc.CardStroke, hc.ControlStroke, hc.ControlStrokeBottom, hc.ControlStrokeStrong, hc.ButtonStroke, hc.SuccessStroke, hc.SuccessIcon, hc.FlyoutStroke })
                Check(c == fore, "contrast theme: every text and line has the theme's text colour");
            Check(hc.Accent == chosen && hc.AccentHover == chosen && hc.AccentPressed == chosen && hc.OnAccent == onChosen, "contrast theme: Start has the theme's highlight colours");
            Check(hc.SubtleHover == chosen && hc.FgHover == onChosen, "contrast theme: the menu item under the pointer has the theme's highlight colours");
            Check(hc.FgDisabled == grey, "contrast theme: disabled text has the theme's grey");
            Check(Palette.For(false, chosen).FgHover == Palette.For(false, chosen).Fg1 && Palette.For(true, chosen).FgHover == Palette.For(true, chosen).Fg1, "without a contrast theme, menu text keeps its colour under the pointer");

            Console.WriteLine(failures == 0 ? "All tests passed." : failures + " test(s) failed.");
            return failures == 0 ? 0 : 1;
        }
    }
}
