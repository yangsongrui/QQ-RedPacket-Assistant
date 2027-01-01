# No QQ client or assistant is launched. -Pure skips all graphical fixtures and the SDK.
param([switch]$Pure,[string]$SdkRoot)
$ErrorActionPreference='Stop'
if ([string]::IsNullOrWhiteSpace($SdkRoot)) { $SdkRoot=Join-Path $PSScriptRoot 'WebViewSDK' }
$source=Join-Path $PSScriptRoot 'Source'
$results=Join-Path $PSScriptRoot 'Results'
[void][IO.Directory]::CreateDirectory($results)
$groups=@(
    @{Id='policy'; Script='ProtectionTests.ps1'; Pass='^PASS '; Count=203; Params=@{}},
    @{Id='rules'; Script='Build.ps1'; Pass='^OK '; Count=137; Params=@{Tests=$true}},
    @{Id='upgrade'; Script='UpgradeTests.ps1'; Pass='^PASS '; Count=298; Params=@{}}
)
if (-not $Pure) {
    $groups+=@(
        @{Id='native'; Script='ChatFixture.ps1'; Pass='^PASS '; Count=10; Params=@{}},
        @{Id='web'; Script='GuardWebFixture.ps1'; Pass='^PASS '; Count=81; Params=@{SdkRoot=$SdkRoot}},
        @{Id='controls'; Script='Fixture.ps1'; Pass='^PASS '; Count=10; Params=@{}},
        @{Id='tray'; Script='TrayFixture.ps1'; Pass='^PASS '; Count=12; Params=@{SdkRoot=$SdkRoot}}
    )
}
$passed=0
$expected=0
foreach ($group in $groups) {
    $id=$group.Id
    $script=Join-Path $source $group.Script
    $parameters=$group.Params
    Write-Output "Running $id"
    # A native fixture may emit FAIL and then exit nonzero. Preserve that
    # output even when Invoke-AssistantTest throws before we can count it.
    $lines=New-Object 'System.Collections.Generic.List[string]'
    $resultPath=Join-Path $results ($id+'.txt')
    try {
        & $script @parameters | ForEach-Object { $lines.Add([string]$_) }
    } catch {
        $lines.Add("ERROR $($_.Exception.Message)")
        throw
    } finally {
        $lines | Set-Content -LiteralPath $resultPath -Encoding UTF8
    }
    $n=@($lines | Select-String -Pattern $group.Pass).Count
    if ($n -ne $group.Count -or ($lines -match '^FAIL|^ERROR')) {
        throw "Unexpected $id result. $n of $($group.Count) tests passed."
    }
    Write-Output "PASS $id $n / $($group.Count)"
    $passed+=$n
    $expected+=$group.Count
}
Write-Output "SIMULATION PASS $passed / $expected"
