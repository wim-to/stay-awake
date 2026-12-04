# Baseline (stay-awake)

- CI on `main`: green (checked by the lead); the Build workflow compiles, runs `tests\run-tests.cmd` (UpdateLogicTests + LogicTests), takes screenshots and checks the second-start behaviour on a Windows runner.
- Local gates: **could not run**. No dotnet/mono/csc on this machine, so `tests/run-tests.cmd` (needs the Windows .NET Framework `csc.exe`) is not runnable here. No other test or lint tooling exists.
- I read `tests/UpdateLogicTests.cs` and `tests/LogicTests.cs` to see what is covered: release parsing (tag, asset name, URL prefix, digest), hash matching, `IsNewer`, resume arguments, instance wait. Swap, download, mutex handling, power-request release and the UI are not unit tested (only the screenshot script clicks through the UI).
