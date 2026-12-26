param(
    [string]$KeyPath = (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'CatCursorPublishing\release-private.bin'),
    [string]$PublicKeyPath = (Join-Path (Split-Path -Parent $PSScriptRoot) 'windows\UpdatePublicKey.txt')
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -lt 7) { throw '请使用 PowerShell 7 (pwsh) 运行签名密钥脚本' }

$rsa = [Security.Cryptography.RSA]::Create(3072)
$privateBytes = $null
try {
    if (Test-Path -LiteralPath $KeyPath) {
        $privateBytes = [Security.Cryptography.ProtectedData]::Unprotect(
            [IO.File]::ReadAllBytes($KeyPath), $null, [Security.Cryptography.DataProtectionScope]::CurrentUser)
        $bytesRead = 0
        $rsa.ImportPkcs8PrivateKey($privateBytes, [ref]$bytesRead)
    } else {
        if (Test-Path -LiteralPath $PublicKeyPath) {
            throw '客户端信任公钥已存在，请恢复原发布私钥，不要静默替换公钥。'
        }
        New-Item -ItemType Directory -Path (Split-Path -Parent $KeyPath) -Force | Out-Null
        $privateBytes = $rsa.ExportPkcs8PrivateKey()
        $encrypted = [Security.Cryptography.ProtectedData]::Protect(
            $privateBytes, $null, [Security.Cryptography.DataProtectionScope]::CurrentUser)
        [IO.File]::WriteAllBytes($KeyPath, $encrypted)
    }
    $publicKey = $rsa.ExportSubjectPublicKeyInfoPem()
    if ((Test-Path -LiteralPath $PublicKeyPath) -and
        [IO.File]::ReadAllText($PublicKeyPath).Replace("`r`n", "`n").Trim() -ne $publicKey.Replace("`r`n", "`n").Trim()) {
        throw '本机 DPAPI 私钥与客户端信任公钥不匹配'
    }
    New-Item -ItemType Directory -Path (Split-Path -Parent $PublicKeyPath) -Force | Out-Null
    [IO.File]::WriteAllText($PublicKeyPath, $publicKey.Replace("`r`n", "`n").Trim() + "`n", [Text.UTF8Encoding]::new($false))
    Write-Host "公钥已就绪：$PublicKeyPath"
    Write-Host "私钥已由当前 Windows 用户 DPAPI 加密保存于仓库外：$KeyPath"
} finally {
    if ($privateBytes) { [Array]::Clear($privateBytes, 0, $privateBytes.Length) }
    $rsa.Dispose()
}
