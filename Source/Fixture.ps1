$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'BuildTools.ps1')
Invoke-AssistantCompile -Integration -EntryPoint QQNative.Fixture -OutputFile Fixture.exe -References (Get-AssistantWpfReferences) -ExtraSources Fixture.cs -Options '/define:WAKE_FIXTURE'
Invoke-AssistantTest -File Fixture.exe
