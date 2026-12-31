$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'BuildTools.ps1')
Invoke-AssistantCompile -Integration -EntryPoint QQNative.ChatFixture -OutputFile 'ChatMock\ChatFixture.exe' -References (Get-AssistantWpfReferences) -ExtraSources 'ChatFixture.cs','Fixture.cs' -Options '/define:CHAT_MOCK'
Invoke-AssistantCompile -Integration -EntryPoint IsolatedRun -OutputFile 'ChatMock\IsolatedRun.exe' -Launcher -ExtraSources 'IsolatedRun.cs'
Invoke-AssistantTest -File 'ChatMock\IsolatedRun.exe'
