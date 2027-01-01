# Run only against a trusted local source tree. No GUI, QQ client or network required.
[CmdletBinding()]
param([string]$SourceRoot)
$ErrorActionPreference='Stop'
if([string]::IsNullOrWhiteSpace($SourceRoot)){ $SourceRoot=$PSScriptRoot }
. (Join-Path $PSScriptRoot 'Source\BuildTools.ps1')
$framework=Get-AssistantFramework
$core=(Get-Item -LiteralPath (Join-Path $SourceRoot 'Source')).FullName
$files=@('Window','ChatGuard','TrayAction','Rules','Actions','Puzzles','Sweep','Observe','Runner') |
    ForEach-Object { Join-Path $core ($_+'.cs') }
# The notification worker was added in 1.5. Both revisions use the same fixtures.
if(Test-Path -LiteralPath (Join-Path $core 'Wake.cs')) { $files+=Join-Path $core 'Wake.cs' }
if(Test-Path -LiteralPath (Join-Path $core 'InlinePhrase.cs')) { $files+=Join-Path $core 'InlinePhrase.cs' }
$files+=Join-Path $PSScriptRoot 'Source\FlowTests.cs'
$files+=Join-Path $PSScriptRoot 'Source\Timing.cs'
$out=Join-Path $PSScriptRoot 'Results\Timing.exe'
[void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($out))
$flags=@('/nologo','/optimize+','/codepage:65001','/utf8output','/main:QQNative.Timing',
    '/target:exe','/platform:anycpu','/define:TIMING','/nowarn:0649','/r:System.Windows.Forms.dll',
    '/r:System.Drawing.dll','/r:System.Core.dll','/r:Accessibility.dll')
foreach ($name in 'WindowsBase','UIAutomationClient','UIAutomationTypes') { $flags+="/r:$framework\WPF\$name.dll" }
if(Test-Path -LiteralPath (Join-Path $core 'HotTests.cs')){
    $files+=Join-Path $PSScriptRoot 'Source\PatrolModel.cs'
    $flags+='/define:WITH_PATROL'
    if(-not (Test-Path -LiteralPath (Join-Path $core 'PatrolModel.cs'))){ $flags+='/define:OLD_PATROL' }
}
& (Join-Path $framework 'csc.exe') @flags "/out:$out" @files
if ($LASTEXITCODE -ne 0) { throw 'Benchmark compilation failed.' }
& $out
if ($LASTEXITCODE -ne 0) { throw 'Benchmark failed.' }
