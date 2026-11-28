# Instala ou atualiza o ai-memory na versão fixada e o liga ao Claude Code (RFC 0013).
# Uso: powershell -File .claude/skills/project-memory/scripts/setup.ps1
# Idempotente. Rode num terminal: o `ai-memory setup` sobe o servidor.
$ErrorActionPreference = 'Stop'
$Version = '3.6.4'
$DataDir = Join-Path $env:USERPROFILE '.ai-memory'
$InstallDir = Join-Path $env:LOCALAPPDATA 'Programs\ai-memory'
$Exe = Join-Path $InstallDir 'ai-memory.exe'

# Fora de %LOCALAPPDATA%: o Claude Desktop (MSIX) redireciona essa pasta para o cache do pacote.
[Environment]::SetEnvironmentVariable('AI_MEMORY_DATA_DIR', $DataDir, 'User')
$env:AI_MEMORY_DATA_DIR = $DataDir

$current = if (Test-Path -LiteralPath $Exe) { ((& $Exe --version) -split ' ')[-1] } else { $null }
if ($current -eq $Version) {
    Write-Host "ai-memory $Version já instalado"
} elseif ($current) {
    Write-Host "ai-memory $current -> $Version"
    & $Exe upgrade --version $Version
} else {
    $work = Join-Path ([IO.Path]::GetTempPath()) ('ai-memory-setup-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $work | Out-Null
    try {
        $base = "https://github.com/akitaonrails/ai-memory/releases/download/v$Version"
        $script = Join-Path $work 'install.ps1'
        Invoke-WebRequest -UseBasicParsing -Uri "$base/install.ps1" -OutFile $script
        Invoke-WebRequest -UseBasicParsing -Uri "$base/install.ps1.sha256" -OutFile "$script.sha256"
        $expected = ((Get-Content -LiteralPath "$script.sha256" -Raw).Trim() -split '\s+')[0].ToLowerInvariant()
        $actual = (Get-FileHash -LiteralPath $script -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($actual -ne $expected) { throw "install.ps1 com checksum divergente ($actual <> $expected)" }
        $env:AI_MEMORY_VERSION = $Version
        & $script
    } finally {
        Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
    }
}

& $Exe setup --yes --agent claude-code --data-dir $DataDir --absolute-paths --language pt-BR

# O setup grava o MCP só com `mcp-bridge`; dentro do Claude Desktop (MSIX) o bridge resolve o data dir no cache
# do pacote, lê outro token e o servidor recusa (CONNECTION_CLOSED). Fixar --data-dir/--config no MCP global.
# O hook SessionStart ai-memory-check.mjs faz a mesma correção e confere o servidor a cada sessão.
node (Join-Path $PSScriptRoot '..\..\..\hooks\ai-memory-check.mjs')
Write-Host 'Reinicie o Claude Code para carregar os hooks e o MCP do ai-memory.'
