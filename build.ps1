$ErrorActionPreference="Stop"
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE="false"
$env:DOTNET_CLI_TELEMETRY_OPTOUT="1"
Set-Location $PSScriptRoot
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$sdk=Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$refs=@("mscorlib","System","System.Core","System.Windows.Forms","System.Drawing","System.Xml","Microsoft.CSharp","System.Xaml","WPF\PresentationFramework","WPF\PresentationCore","WPF\WindowsBase") | ForEach-Object {"/r:$fx\$_.dll"}
$target=@("/target:winexe","/win32icon:isle.ico","/win32manifest:app.manifest","/out:DeskIsle.exe","App.cs")
if($args[0] -eq "ui"){$target+="/define:TESTUI"}
if($args[0] -eq "test"){$target=@("/out:Test.exe","Test.cs")}
& dotnet $sdk.FullName /noconfig /nostdlib /nologo /optimize+ /deterministic+ /platform:anycpu /utf8output $refs Engine.cs $target
if($LASTEXITCODE -ne 0){throw "Compile failed"}


