[CmdletBinding(DefaultParameterSetName='Build')]
param(
    [Parameter(ParameterSetName='Tests')][switch]$Tests,
    [Parameter(ParameterSetName='Diag')][switch]$Diag
)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'BuildTools.ps1')
$extra = @('Form.cs','Compatibility.cs','Settings.cs')
if ($Tests) {
    Invoke-AssistantCompile -EntryPoint QQNative.Tests -OutputFile Verify.exe -ExtraSources ($extra+'Tests.cs')
    Invoke-AssistantTest -File Verify.exe
} elseif ($Diag) {
    # Explicitly requested diagnostic. This is never used by RunSimulation or CI.
    Invoke-AssistantCompile -EntryPoint QQNative.Check -OutputFile Check.exe -ExtraSources ($extra+'Check.cs')
    Invoke-AssistantTest -File Check.exe
} else {
    Invoke-AssistantCompile -EntryPoint QQNative.Program -OutputFile QQNative.exe -ExtraSources $extra -Application
    Write-Output ('Built ' + (Join-Path $PSScriptRoot 'QQNative.exe'))
}
