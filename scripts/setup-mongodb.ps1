$ErrorActionPreference = 'Stop'

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

if ($isAdmin) {
    foreach ($package in 'MongoDB.Server', 'MongoDB.Shell', 'MongoDB.Compass.Community') {
        winget list --id $package --exact --accept-source-agreements *> $null
        if ($LASTEXITCODE -ne 0) {
            winget install --id $package --exact --silent --accept-package-agreements --accept-source-agreements
        }
    }

    $config = Get-ChildItem 'C:\Program Files\MongoDB\Server\*\bin\mongod.cfg' | Sort-Object FullName -Descending | Select-Object -First 1
    if (-not (Select-String -Path $config.FullName -Pattern '^replication:' -Quiet)) {
        Add-Content -Path $config.FullName -Value "`nreplication:`n  replSetName: rs0"
        Restart-Service MongoDB
    }
}
else {
    Start-Process powershell -Verb RunAs -Wait -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`""
}

$env:Path = [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('Path', 'User')

$initiate = "try { rs.status() } catch { rs.initiate({ _id: 'rs0', members: [{ _id: 0, host: 'localhost:27017' }] }) }"
mongosh --quiet --eval $initiate | Out-Null

foreach ($attempt in 1..30) {
    mongosh --quiet --eval 'quit(db.hello().isWritablePrimary ? 0 : 1)'
    if ($LASTEXITCODE -eq 0) {
        Write-Host 'MongoDB listo: replica set rs0 en mongodb://localhost:27017'
        exit
    }
    Start-Sleep -Seconds 1
}

throw 'MongoDB no quedó como primario del replica set rs0'
