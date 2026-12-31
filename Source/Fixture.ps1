$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'BuildTools.ps1')
Invoke-AssistantCompile -Integration -EntryPoint QQNative.Fixture -OutputFile Fixture.exe -References (Get-AssistantWpfReferences) -ExtraSources Fixture.cs
Invoke-AssistantTest -File Fixture.exe
