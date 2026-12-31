param([string]$SdkRoot,[switch]$Diagnostics)
$ErrorActionPreference='Stop'
if ([string]::IsNullOrWhiteSpace($SdkRoot)) { $SdkRoot=Join-Path $PSScriptRoot '..\WebViewSDK' }
. (Join-Path $PSScriptRoot 'BuildTools.ps1')
Copy-AssistantWebView -SdkRoot $SdkRoot -Folder TrayMock
$refs='TrayMock\Microsoft.Web.WebView2.Core.dll','TrayMock\Microsoft.Web.WebView2.WinForms.dll'
Invoke-AssistantCompile -Integration -EntryPoint QQNative.TrayFixture -OutputFile 'TrayMock\TrayFixture.exe' -References $refs -ExtraSources TrayFixture.cs
$testArgs=@()
if ($Diagnostics) { $testArgs+='-v' }
Invoke-AssistantTest -File 'TrayMock\TrayFixture.exe' -TestArguments $testArgs
