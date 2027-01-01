param(
    [string]$SdkRoot,
    [switch]$Diagnostics,[switch]$ShapeOnly,[switch]$RangeOnly,[switch]$SpeedOnly,[switch]$ArrivalsOnly
)
$ErrorActionPreference='Stop'
if ([string]::IsNullOrWhiteSpace($SdkRoot)) { $SdkRoot=Join-Path $PSScriptRoot '..\WebViewSDK' }
. (Join-Path $PSScriptRoot 'BuildTools.ps1')
Copy-AssistantWebView -SdkRoot $SdkRoot -Folder GuardWebMock
$refs='GuardWebMock\Microsoft.Web.WebView2.Core.dll','GuardWebMock\Microsoft.Web.WebView2.WinForms.dll'
$defines = if ($ShapeOnly) {'/define:CHAT_MOCK,QA_SHAPE'} else {'/define:CHAT_MOCK'}
Invoke-AssistantCompile -Integration -EntryPoint QQNative.GuardWebFixture -OutputFile 'GuardWebMock\GuardWebFixture.exe' -References $refs -ExtraSources 'GuardWebFixture.cs','SweepFixture.cs' -Options $defines
$testArgs=@()
if ($Diagnostics) { $testArgs+='-v' }
if ($RangeOnly) { $testArgs+='-range' }
if ($SpeedOnly) { $testArgs+='-speed' }
if ($ArrivalsOnly) { $testArgs+='-arrivals' }
Invoke-AssistantTest -File 'GuardWebMock\GuardWebFixture.exe' -TestArguments $testArgs
