# Shared build helpers. The project uses the in-box .NET Framework compiler, not dotnet restore.
function Get-AssistantFramework {
    $key = 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full'
    $release = (Get-ItemProperty -LiteralPath $key -Name Release -ErrorAction SilentlyContinue).Release
    if ($release -ge 528040) {
        foreach ($kind in 'Framework64','Framework') {
            $folder = Join-Path $env:windir "Microsoft.NET\$kind\v4.0.30319"
            if (Test-Path -LiteralPath (Join-Path $folder 'csc.exe') -PathType Leaf) { return $folder }
        }
    }
    throw 'Requires Windows and .NET Framework 4.8 or later.'
}

function Invoke-AssistantCompile {
    param(
        [Parameter(Mandatory)][string]$EntryPoint,
        [Parameter(Mandatory)][string]$OutputFile,
        [string[]]$ExtraSources = @(),
        [string[]]$References = @(),
        [string[]]$Options = @(),
        [switch]$Application,
        [switch]$Integration,
        [switch]$Launcher
    )
    $framework = Get-AssistantFramework
    $compiler = Join-Path $framework 'csc.exe'
    if ($Integration -and -not [Environment]::Is64BitOperatingSystem) {
        throw 'The full integration fixtures require x64 Windows. Use RunSimulation.ps1 -Pure instead.'
    }
    $core = @(
        'Window.cs','ChatGuard.cs','TrayAction.cs','Rules.cs','Actions.cs','Puzzles.cs',
        'Sweep.cs','Observe.cs','Runner.cs','Wake.cs','InlinePhrase.cs'
    )
    $flags = @('/nologo','/optimize+','/codepage:65001','/utf8output',"/main:$EntryPoint")
    if ($Application) {
        $flags += @('/target:winexe','/win32icon:App.ico','/win32manifest:App.manifest')
    } else {
        $flags += @('/target:exe','/nowarn:0649')
    }
    if ($Integration) { $flags+='/platform:x64' } else { $flags+='/platform:anycpu' }
    if ($Launcher) {
        $core = @()
    } else {
        $flags += @('/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Core.dll','/r:Accessibility.dll')
        foreach ($name in 'WindowsBase','UIAutomationClient','UIAutomationTypes') {
            $flags += "/r:$framework\WPF\$name.dll"
        }
    }
    foreach ($ref in $References) { $flags += "/r:$ref" }
    $files = $core + $ExtraSources
    $destination = Join-Path $PSScriptRoot $OutputFile
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))
    Push-Location -LiteralPath $PSScriptRoot
    try {
        foreach ($file in $files) {
            if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "Required source missing: $file" }
        }
        & $compiler @flags @Options "/out:$OutputFile" @files
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $destination -PathType Leaf)) {
            throw "Build failed for $EntryPoint (csc exit code $LASTEXITCODE)."
        }
    } finally { Pop-Location }
}

function Invoke-AssistantTest {
    param([Parameter(Mandatory)][string]$File,[string[]]$TestArguments=@())
    $path = Join-Path $PSScriptRoot $File
    Push-Location -LiteralPath $PSScriptRoot
    try {
        & $path @TestArguments
        if ($LASTEXITCODE -ne 0) { throw "$File failed with exit code $LASTEXITCODE." }
    } finally { Pop-Location }
}

function Get-AssistantWpfReferences {
    $framework = Get-AssistantFramework
    foreach ($name in 'PresentationFramework','PresentationCore','UIAutomationProvider','WindowsFormsIntegration') {
        Join-Path $framework "WPF\$name.dll"
    }
    Join-Path $framework 'System.Xaml.dll'
}

function Get-AssistantWebViewFiles {
    # The same bytes as the files in the pinned official 1.0.2903.40 package.
    [ordered]@{
        'lib/net462/Microsoft.Web.WebView2.Core.dll'='88A3B62F45225A811CDB85DF6DFD95C2BFF9A0E43E3B04F813B125EACA56CC9F'
        'lib/net462/Microsoft.Web.WebView2.WinForms.dll'='29FC954C3FDE1749817D158F3DD5EBE9EFD3B3CE9708D86092FB1E9F023A1CB0'
        'runtimes/win-x64/native/WebView2Loader.dll'='462B36FD1BE6CA9F7563466A89E57C41EF4A4DEF3E0A84FA885D203AEA4A3AAF'
    }
}

function Copy-AssistantWebView {
    param([Parameter(Mandatory)][string]$SdkRoot,[Parameter(Mandatory)][string]$Folder)
    $destination = Join-Path $PSScriptRoot $Folder
    [void][IO.Directory]::CreateDirectory($destination)
    $manifest = Get-AssistantWebViewFiles
    foreach ($file in $manifest.Keys) {
        $source = Join-Path $SdkRoot $file
        if (-not (Test-Path -LiteralPath $source -PathType Leaf) -or
            (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $manifest[$file]) {
            throw "Missing or mismatched WebView2 1.0.2903.40 file $file. Run Get-WebViewSDK.ps1 or specify -SdkRoot."
        }
        $copy = Join-Path $destination ([IO.Path]::GetFileName($source))
        Copy-Item -LiteralPath $source -Destination $copy -Force
        if ((Get-FileHash -LiteralPath $copy -Algorithm SHA256).Hash -ne $manifest[$file]) {
            throw "Copied SDK file failed verification: $copy"
        }
    }
}
