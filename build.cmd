@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%fx%\csc.exe" set "fx=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
"%fx%\csc.exe" /nologo /codepage:65001 /target:winexe /out:KeilAssistant.exe /resource:Panel.xaml /r:System.Web.Extensions.dll /r:System.Xaml.dll /r:"%fx%\WPF\WindowsBase.dll" /r:"%fx%\WPF\PresentationCore.dll" /r:"%fx%\WPF\PresentationFramework.dll" /r:System.Windows.Forms.dll App.cs Choices.cs Follow.cs Project.cs Server.cs ToolPaths.cs
if errorlevel 1 (
  echo Build failed. Check .NET Framework and close any running copy.
  popd
  if /i not "%~1"=="--quiet" pause
  exit /b 1
)
echo Built KeilAssistant.exe
popd
exit /b 0
