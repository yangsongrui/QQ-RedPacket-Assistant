# No process discovery or UI. Only the synthetic policy test entry point is run.
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'BuildTools.ps1')
Invoke-AssistantCompile -EntryPoint QQNative.ProtectionTests -OutputFile ProtectionTests.exe -ExtraSources ProtectionTests.cs
Invoke-AssistantTest -File ProtectionTests.exe
