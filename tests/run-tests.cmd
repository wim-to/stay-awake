@echo off
rem Compiles and runs the unit tests: the update logic (tests\UpdateLogicTests.cs) and the window's
rem plain logic (tests\LogicTests.cs). Both always run; a failure in either one fails the run.
set CSC="%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
%CSC% /nologo /target:exe /out:"%~dp0UpdateLogicTests.exe" /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll "%~dp0UpdateLogicTests.cs" "%~dp0..\Updater.cs" || exit /b 1
%CSC% /nologo /target:exe /out:"%~dp0LogicTests.exe" /r:System.Drawing.dll "%~dp0LogicTests.cs" "%~dp0..\Logic.cs" || exit /b 1
set FAILED=0
"%~dp0UpdateLogicTests.exe" || set FAILED=1
"%~dp0LogicTests.exe" || set FAILED=1
exit /b %FAILED%
