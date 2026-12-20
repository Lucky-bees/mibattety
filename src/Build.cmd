@echo off
cd /d "%~dp0"
set "fx=%windir%\Microsoft.NET\Framework64\v4.0.30319"
"%fx%\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32icon:mibattety.ico /out:..\mibattety.exe /lib:"%fx%\WPF" /r:Microsoft.CSharp.dll,PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Management.dll /resource:Panel.xaml,Panel.xaml /resource:Mark.png,Mark.png SystemPower.cs Tray.cs Panel.cs Cleanup.cs
