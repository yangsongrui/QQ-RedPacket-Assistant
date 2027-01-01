# No desktop, QQ, networking or personal settings are required.
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'BuildTools.ps1')
$sources='FlowTests.cs','HotTests.cs','LatencyTests.cs','PatrolModel.cs','PatrolTests.cs','Settings.cs','SettingsTests.cs','UpgradeTests.cs'
Invoke-AssistantCompile -EntryPoint QQNative.UpgradeTests -OutputFile UpgradeTests.exe -ExtraSources $sources
Invoke-AssistantTest -File UpgradeTests.exe
