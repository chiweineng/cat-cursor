param(
    [Parameter(Mandatory)][string]$Executable,
    [ValidateSet('auto', 'prompt', 'force')][string]$Mode = 'prompt',
    [string]$MinimumVersion = '1.3.0',
    [string]$Notes = '优化体验与稳定性。',
    [ValidateRange(1, 90)][int]$ValidDays = 30,
    [string]$FeedBaseUrl = 'https://cat.icodex.fun/updates/windows',
    [string]$KeyPath = (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'CatCursorPublishing\release-private.bin'),
    [string]$OutputDirectory = (Join-Path (Split-Path -Parent $PSScriptRoot) 'dist\update-feed'),
    [long]$Sequence = 0,
    [switch]$SkipVerify
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -lt 7) { throw '请使用 PowerShell 7 (pwsh) 运行发布签名脚本' }

$Executable = [IO.Path]::GetFullPath($Executable)
if (!(Test-Path -LiteralPath $Executable -PathType Leaf)) { throw "未找到待发布的可执行文件：$Executable" }
if (!(Test-Path -LiteralPath $KeyPath -PathType Leaf)) { throw "未找到发布私钥：$KeyPath（可先运行 scripts/new-update-signing-key.ps1）" }

$versionInfo = [Diagnostics.FileVersionInfo]::GetVersionInfo($Executable)
if ($versionInfo.OriginalFilename -ne 'Cat Cursor.exe') {
    throw "仅支持签发 Cat Cursor.exe（当前 OriginalFilename=$($versionInfo.OriginalFilename)）"
}
$latest = ([version]$versionInfo.FileVersion).ToString(3)
if ($MinimumVersion -notmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$') {
    throw 'MinimumVersion 必须为三段版本号 major.minor.patch'
}
if ($Mode -eq 'force') { $MinimumVersion = $latest }
if ([version]$MinimumVersion -gt [version]$latest) { throw 'MinimumVersion 不能高于当前发布版本' }
if ($Notes.Length -gt 4000) { throw '更新说明长度不能超过 4000 字' }

$size = (Get-Item -LiteralPath $Executable).Length
if ($size -lt 1 -or $size -gt 50MB) { throw 'EXE 体积必须在 1 字节至 50 MiB 之间' }
$sha256 = (Get-FileHash -LiteralPath $Executable -Algorithm SHA256).Hash.ToLowerInvariant()
$now = [DateTimeOffset]::UtcNow
if ($Sequence -le 0) { $Sequence = $now.ToUnixTimeMilliseconds() }

$manifestPath = Join-Path $OutputDirectory 'stable.json'
if (Test-Path -LiteralPath $manifestPath) {
    $prior = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $priorRelease = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($prior.payload)) | ConvertFrom-Json
    if ($Sequence -le [long]$priorRelease.sequence) {
        throw "Sequence($Sequence) 必须严格大于旧清单序号($($priorRelease.sequence))"
    }
}

$baseUrl = $FeedBaseUrl.TrimEnd('/')
$fileName = "CatCursor-$latest-win.exe"
$manifest = [ordered]@{
    schema = 1
    product = 'CatCursor'
    architecture = 'win-anycpu'
    sequence = $Sequence
    latestVersion = $latest
    minimumVersion = $MinimumVersion
    mode = $(if ($Mode -eq 'auto') { 'auto' } else { 'prompt' })
    notes = $Notes
    downloadUrl = "$baseUrl/$fileName"
    size = $size
    sha256 = $sha256
    publishedAt = $now.ToUnixTimeSeconds()
    expiresAt = $now.AddDays($ValidDays).ToUnixTimeSeconds()
}

$rsa = [Security.Cryptography.RSA]::Create()
$privateBytes = $null
try {
    $privateBytes = [Security.Cryptography.ProtectedData]::Unprotect(
        [IO.File]::ReadAllBytes($KeyPath), $null, [Security.Cryptography.DataProtectionScope]::CurrentUser)
    $bytesRead = 0
    $rsa.ImportPkcs8PrivateKey($privateBytes, [ref]$bytesRead)
    $pinPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'windows\UpdatePublicKey.txt'
    $pin = [IO.File]::ReadAllText($pinPath)
    if ($rsa.ExportSubjectPublicKeyInfoPem().Replace("`r`n", "`n").Trim() -ne $pin.Replace("`r`n", "`n").Trim()) {
        throw '发布私钥与客户端内嵌公钥不匹配'
    }
    $payload = [Text.Encoding]::UTF8.GetBytes(($manifest | ConvertTo-Json -Compress))
    $signature = $rsa.SignData($payload, [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    $envelope = [ordered]@{
        payload = [Convert]::ToBase64String($payload)
        signature = [Convert]::ToBase64String($signature)
    }
    New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
    $packagePath = [IO.Path]::GetFullPath((Join-Path $OutputDirectory $fileName))
    if ((Test-Path -LiteralPath $packagePath) -and
        (Get-FileHash -LiteralPath $packagePath -Algorithm SHA256).Hash.ToLowerInvariant() -ne $sha256) {
        throw "目录中已存在不同字节的同版本文件 $fileName，请递增版本号后再发布。"
    }
    if ($packagePath -ne $Executable) { Copy-Item -LiteralPath $Executable -Destination $packagePath -Force }
    [IO.File]::WriteAllText($manifestPath + '.new', ($envelope | ConvertTo-Json), [Text.UTF8Encoding]::new($false))
    Move-Item -LiteralPath ($manifestPath + '.new') -Destination $manifestPath -Force
    [IO.File]::WriteAllText((Join-Path $OutputDirectory 'SHA256SUMS.txt'), "$sha256  $fileName`n", [Text.UTF8Encoding]::new($false))
    if (!$SkipVerify) {
        $p = Start-Process -FilePath $Executable -ArgumentList '--verify-release', "`"$manifestPath`"", "`"$packagePath`"" -Wait -PassThru -NoNewWindow
        if ($p.ExitCode -ne 0) { throw "离线发布核验失败（退出码 $($p.ExitCode)）" }
    }
    Write-Host "已签发 v$latest（策略：$Mode，序号：$Sequence，有效期至 UTC $($now.AddDays($ValidDays).ToString('yyyy-MM-dd HH:mm:ss'))）"
    Write-Host "请先上传 $fileName 与 SHA256SUMS.txt，再原子替换 stable.json 至 /updates/windows/（本脚本不执行上传）。"
} finally {
    if ($privateBytes) { [Array]::Clear($privateBytes, 0, $privateBytes.Length) }
    $rsa.Dispose()
}
