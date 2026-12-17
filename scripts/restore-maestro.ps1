param([switch]$VerifyOnly)
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $dll = 'artifacts/hm242/HIDMaestro.Core.dll'
    if (!(Test-Path $dll)) {
        if ($VerifyOnly) {throw "Run scripts/bootstrap.ps1 to restore HIDMaestro"}
        New-Item -ItemType Directory -Force artifacts | Out-Null
        Invoke-WebRequest 'https://github.com/hifihedgehog/HIDMaestro/releases/download/v2.4.2/HIDMaestro-v2.4.2.zip' -OutFile artifacts/hm242.zip
        if ((Get-FileHash artifacts/hm242.zip).Hash -ne '3ad70c8e93a8984eb340faab3cbc72549432971cb8677b9c5eae5faa51a15f36') { throw 'Archive hash mismatch' }
        Expand-Archive artifacts/hm242.zip artifacts/hm242 -Force
    }
    if ((Get-FileHash $dll).Hash -ne 'AD4CA788F37A29CC4EF23E4D43E71F7352712CF7593AFEEE69580C2EAD6072B0') { throw 'SDK hash mismatch' }
} finally { Pop-Location }
