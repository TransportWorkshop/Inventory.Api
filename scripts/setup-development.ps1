$ErrorActionPreference = 'Stop'
$project = Join-Path (Split-Path -Parent $PSScriptRoot) 'src\Inventory.Api\Inventory.Api.csproj'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'No se encontró dotnet. Instale el SDK indicado en global.json.'
}

$secrets = @(dotnet user-secrets list --project $project)
if ($LASTEXITCODE -ne 0) {
    throw 'No se pudieron leer los user-secrets del proyecto.'
}

$existing = @($secrets | Where-Object { $_ -match '^Jwt:Key\s*=' })
if ($existing.Count -gt 0) {
    $value = ($existing[0] -split '\s*=\s*', 2)[1]
    if ([string]::IsNullOrWhiteSpace($value) -or [System.Text.Encoding]::UTF8.GetByteCount($value) -lt 32) {
        throw 'Jwt:Key ya existe pero no es válida. Corríjala manualmente en user-secrets; no se reemplazó.'
    }
    Write-Host 'Jwt:Key ya está configurada; no se modificó.'
    Remove-Variable value
}
else {
    $bytes = New-Object byte[] 48
    $generator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $generator.GetBytes($bytes)
        $json = @{ 'Jwt:Key' = [Convert]::ToBase64String($bytes) } | ConvertTo-Json -Compress
        $json | dotnet user-secrets set --project $project
        if ($LASTEXITCODE -ne 0) {
            throw 'No se pudo guardar Jwt:Key en user-secrets.'
        }
        Write-Host 'Se creó Jwt:Key en user-secrets sin mostrarla.'
    }
    finally {
        $generator.Dispose()
        [Array]::Clear($bytes, 0, $bytes.Length)
        Remove-Variable json -ErrorAction SilentlyContinue
    }
}
