@echo off
rem Compiles and runs the unit tests for the update logic (tests\UpdateLogicTests.cs).
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /out:"%~dp0UpdateLogicTests.exe" /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll "%~dp0UpdateLogicTests.cs" "%~dp0..\Updater.cs" || exit /b 1
"%~dp0UpdateLogicTests.exe"
