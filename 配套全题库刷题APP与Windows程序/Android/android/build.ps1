# Build locally with only a JDK and the Android SDK. No package downloads.
[CmdletBinding()]
param(
    [string]$AssetDir = (Join-Path $PSScriptRoot '..\app'),
    [string]$OutputApk,
    [string]$Sdk,
    [string]$Jdk,
    [string]$BuildTools = '36.0.0',
    [string]$BuildDir = (Join-Path $PSScriptRoot 'build')
)
$ErrorActionPreference = 'Stop'

function Invoke-ShirohaTool {
    param([string]$Program, [string[]]$Arguments)
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Program exited with code $LASTEXITCODE"
    }
}

function Get-ShirohaJdk {
    # Some Windows machines have an obsolete JAVA_HOME and a java.exe shim.
    if ($Jdk) { return $Jdk }
    $options = @($env:JAVA_HOME, "$env:ProgramFiles\Android\Android Studio\jbr")
    $options += @(Get-ChildItem -Path "$env:ProgramFiles\Java\jdk-*",
        "$env:ProgramFiles\Eclipse Adoptium\jdk-*" -Directory -ErrorAction SilentlyContinue |
        Sort-Object Name -Descending | Select-Object -ExpandProperty FullName)
    $compiler = Get-Command javac.exe -ErrorAction SilentlyContinue
    if ($compiler) {
        $options += [IO.Path]::GetDirectoryName([IO.Path]::GetDirectoryName($compiler.Source))
    }
    foreach ($path in $options) {
        if ($path -and (Test-Path -LiteralPath "$path\bin\keytool.exe") -and
                (Test-Path -LiteralPath "$path\bin\javac.exe") -and
                (Test-Path -LiteralPath "$path\release")) {
            $properties = Get-Content -LiteralPath "$path\release" -Raw
            if ($properties -match '(?m)^JAVA_VERSION="(\d+)' -and [int]$Matches[1] -ge 17) {
                return $path
            }
        }
    }
    throw 'Provide -Jdk pointing to a complete JDK 17 or later.'
}

function Initialize-ShirohaSigner {
    param([string]$JdkPath)
    $signing = Join-Path $PSScriptRoot '.signing'
    $credential = Join-Path $signing 'password.dpapi'
    [void][IO.Directory]::CreateDirectory($signing)

    $hasKey = Test-Path -LiteralPath $keystore -PathType Leaf
    $hasPassword = Test-Path -LiteralPath $credential -PathType Leaf
    if ($hasKey -xor $hasPassword) {
        throw 'Incomplete signing credentials. Restore both shiroha.p12 and password.dpapi.'
    }
    if (!$hasKey) {
        $random = [Security.Cryptography.RandomNumberGenerator]::Create()
        $bytes = New-Object byte[] 32
        try { $random.GetBytes($bytes) } finally { $random.Dispose() }
        $secret = ConvertTo-SecureString ([Convert]::ToBase64String($bytes)) -AsPlainText -Force
        ConvertFrom-SecureString $secret | Set-Content -LiteralPath $credential -Encoding ASCII
    }
    $password = Get-Content -LiteralPath $credential | ConvertTo-SecureString
    $env:SHIROHA_LOCAL_APK_PASSWORD = [Net.NetworkCredential]::new('', $password).Password
    if (!$hasKey) {
        Invoke-ShirohaTool "$JdkPath\bin\keytool.exe" @(
            '-genkeypair', '-keystore', $keystore, '-storetype', 'PKCS12',
            '-alias', 'shiroha', '-dname', 'CN=Shiroha Review Notebook',
            '-storepass:env', 'SHIROHA_LOCAL_APK_PASSWORD',
            '-keypass:env', 'SHIROHA_LOCAL_APK_PASSWORD',
            '-keyalg', 'RSA', '-keysize', '3072', '-validity', '12000', '-noprompt'
        )
    }
}

if (!$Sdk) { $Sdk = $env:ANDROID_HOME }
if (!$Sdk) { $Sdk = $env:ANDROID_SDK_ROOT }
if (!$Sdk) { $Sdk = Join-Path $env:LOCALAPPDATA 'Android\Sdk' }
$tools = Join-Path $Sdk "build-tools\$BuildTools"
$platform = Join-Path $Sdk 'platforms\android-36\android.jar'
$jdkPath = Get-ShirohaJdk
$java = Join-Path $jdkPath 'bin\java.exe'
$keystore = Join-Path $PSScriptRoot '.signing\shiroha.p12'
$manifestPath = Join-Path $PSScriptRoot 'AndroidManifest.xml'
$manifest = [xml][IO.File]::ReadAllText($manifestPath)
if (!$OutputApk) {
    $label = $manifest.manifest.application.label
    $OutputApk = Join-Path $PSScriptRoot "..\release\$label.apk"
}
$OutputApk = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputApk)
$assets = (Resolve-Path -LiteralPath $AssetDir).Path
$icon = Join-Path $assets 'icon.png'
if (!(Test-Path -LiteralPath $icon)) { throw 'Missing custom HUTB icon.png' }
if ((Get-FileHash -LiteralPath $icon -Algorithm SHA256).Hash -ne 'FF17FF51E2D58963160FD19D8DBEF76041C23F0AE219946E6766037BE2381551') { throw 'Unexpected launcher icon; refusing old image' }
foreach ($item in @($platform, "$tools\aapt2.exe", "$tools\lib\d8.jar",
                    "$tools\lib\apksigner.jar", "$tools\zipalign.exe",
                    "$jdkPath\bin\javac.exe", $java, "$assets\index.html", $icon)) {
    if (!(Test-Path -LiteralPath $item -PathType Leaf)) { throw "Missing file: $item" }
}
if (![string]::Equals([IO.Path]::GetExtension($OutputApk), '.apk', 'OrdinalIgnoreCase')) {
    throw 'The output path must end with .apk'
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression
$build = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($BuildDir)
$stage = Join-Path $build ([Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($stage)
$previousPassword = $env:SHIROHA_LOCAL_APK_PASSWORD
Push-Location -LiteralPath $stage
try {
    # Relative paths keep native Android tools working in non-ASCII workspaces.
    # Android's network-disabled WebView can skip https-based image requests
    # before dispatching them to LocalAssets. Bake the two decorative images
    # into the packaged JS/CSS; preserve human-readable frontend source files.
    $inputAssets=$assets
    Copy-Item -LiteralPath $inputAssets -Destination 'assets' -Recurse
    $assets='assets'
    $utf8=[Text.UTF8Encoding]::new($false)
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'res') -Destination 'res' -Recurse
    Copy-Item -LiteralPath $manifestPath -Destination 'AndroidManifest.xml'
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'src\MainActivity.java') -Destination 'MainActivity.java'
    New-Item -ItemType Directory -Path 'res\drawable-nodpi','classes','dex' | Out-Null
    Copy-Item -LiteralPath $icon -Destination 'res\drawable-nodpi\launcher_art.png'
    Invoke-ShirohaTool "$tools\aapt2.exe" @(
        'compile', '--dir', 'res', '--no-crunch', '-o', 'resources.zip'
    )
    Invoke-ShirohaTool "$tools\aapt2.exe" @(
        'link', '-o', 'app.apk', '--manifest', 'AndroidManifest.xml',
        '-I', $platform, '-A', $assets, 'resources.zip'
    )
    Invoke-ShirohaTool "$jdkPath\bin\javac.exe" @(
        '--release', '8', '-Xlint:-options', '-encoding', 'UTF-8', '-g:none',
        '-classpath', $platform, '-d', 'classes', 'MainActivity.java'
    )
    $classes = @(Get-ChildItem -LiteralPath 'classes' -Filter '*.class' -File -Recurse |
        ForEach-Object { Resolve-Path -LiteralPath $_.FullName -Relative })
    $d8 = @(
        '-cp', "$tools\lib\d8.jar", 'com.android.tools.r8.D8', '--release',
        '--lib', $platform, '--min-api', '23', '--output', 'dex'
    )
    Invoke-ShirohaTool $java ($d8 + $classes)
    $zip = [IO.Compression.ZipFile]::Open("$stage\app.apk", [IO.Compression.ZipArchiveMode]::Update)
    try {
        if (!$zip.GetEntry('assets/index.html')) { throw 'Missing entry in APK: assets/index.html' }
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $zip, "$stage\dex\classes.dex", 'classes.dex'
        )
    } finally {
        $zip.Dispose()
    }
    Invoke-ShirohaTool "$tools\zipalign.exe" @('-f', '4', 'app.apk', 'aligned.apk')
    Initialize-ShirohaSigner $jdkPath
    Invoke-ShirohaTool $java @(
        '-jar', "$tools\lib\apksigner.jar", 'sign', '--ks', $keystore,
        '--ks-key-alias', 'shiroha', '--ks-pass', 'env:SHIROHA_LOCAL_APK_PASSWORD',
        '--key-pass', 'env:SHIROHA_LOCAL_APK_PASSWORD', '--v4-signing-enabled', 'false',
        '--out', 'signed.apk', 'aligned.apk'
    )
    Invoke-ShirohaTool $java @(
        '-jar', "$tools\lib\apksigner.jar", 'verify', '--verbose', 'signed.apk'
    )
    Invoke-ShirohaTool "$tools\zipalign.exe" @('-c', '4', 'signed.apk')
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($OutputApk))
    Copy-Item -LiteralPath 'signed.apk' -Destination $OutputApk -Force
    Write-Host "Verified APK: $OutputApk"
} finally {
    $env:SHIROHA_LOCAL_APK_PASSWORD = $previousPassword
    Pop-Location
    $target = (Resolve-Path -LiteralPath $stage).Path
    if ([IO.Path]::GetDirectoryName($target) -eq $build -and
            [IO.Path]::GetFileName($target) -match '^[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $target -Recurse -Force
    }
}
