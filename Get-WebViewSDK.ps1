# Optional. Only the WebView2 fixtures require this SDK. No global installation.
[CmdletBinding()]
param(
    [string]$SdkRoot,
    [string]$PackagePath
)
$ErrorActionPreference='Stop'
if ([string]::IsNullOrWhiteSpace($SdkRoot)) { $SdkRoot=Join-Path $PSScriptRoot 'WebViewSDK' }
. (Join-Path $PSScriptRoot 'Source\BuildTools.ps1')
$uri='https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.2903.40/microsoft.web.webview2.1.0.2903.40.nupkg'
$pin='EF128016DD1E51C59178C827ED5B8AA3322C57AFA8675D930F8109505542AD74'
$SdkRoot=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($SdkRoot)
$temporary=$null
$archive=$null
try {
    if (-not $PackagePath) {
        [void][IO.Directory]::CreateDirectory($SdkRoot)
        $temporary=Join-Path $SdkRoot ([guid]::NewGuid().ToString('N')+'.nupkg')
        $PackagePath=$temporary
        $oldTls=[Net.ServicePointManager]::SecurityProtocol
        try {
            [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
            Invoke-WebRequest -Uri $uri -OutFile $temporary -UseBasicParsing -TimeoutSec 90 -MaximumRedirection 0
        } finally { [Net.ServicePointManager]::SecurityProtocol=$oldTls }
    } else {
        $PackagePath=(Get-Item -LiteralPath $PackagePath -ErrorAction Stop).FullName
    }
    # Verify the entire NuGet package before parsing any archives or loading code.
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $PackagePath).Hash -ne $pin) {
        throw 'WebView2 1.0.2903.40 NuGet SHA-256 mismatch. No files extracted.'
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive=[IO.Compression.ZipFile]::OpenRead($PackagePath)
    $manifest=Get-AssistantWebViewFiles
    $manifest['LICENSE.txt']='0AF8F1B807512AAE39C2AC1AA4D0CAE65CABECB6FD554B8439A5162A0D6ECA55'
    $manifest['NOTICE.txt']='106423785C5B7EBA0A8E61D1837F2132E9C828E20AD530F565D981C1DF60DD90'
    # Use only fixed names, never a path from the downloaded archive.
    foreach ($name in $manifest.Keys) {
        $entry=$archive.GetEntry($name)
        if ($null -eq $entry) { throw "Required SDK entry missing: $name" }
        $file=Join-Path $SdkRoot $name
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($file))
        if (-not (Test-Path -LiteralPath $file)) {
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$file,$false)
        }
        if ((Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash -ne $manifest[$name]) {
            throw "Unexpected file at $file. Specify a fresh -SdkRoot directory."
        }
    }
    Write-Output "Verified Microsoft.Web.WebView2 1.0.2903.40 in $SdkRoot"
} finally {
    if ($null -ne $archive) { $archive.Dispose() }
    if ($temporary -and (Test-Path -LiteralPath $temporary -PathType Leaf)) {
        Remove-Item -LiteralPath $temporary -Force
    }
}
