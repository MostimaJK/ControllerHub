param([switch]$Live,[switch]$Bridge,[switch]$Cycles,[switch]$Profiles)
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $sdk = & ./scripts/resolve-dotnet.ps1
    & ./scripts/restore-maestro.ps1
    & $sdk build tests/HidMaestroProbe -p:Platform=x64 -c Release -v:q
    if ($LASTEXITCODE) { throw 'Probe build failed' }
    & $sdk (Resolve-Path tests/HidMaestroProbe/bin/x64/Release/net10.0-windows10.0.19041.0/HidMaestroProbe.dll).Path
    if ($LASTEXITCODE) { throw 'Probe failed' }
    if ($Bridge -or $Cycles -or $Profiles) {
        $mode=if ($Profiles) { "--profiles" } elseif ($Cycles) { "--cycles" } else { "--bridge" }
        & $sdk (Resolve-Path tests/HidMaestroProbe/bin/x64/Release/net10.0-windows10.0.19041.0/HidMaestroProbe.dll).Path $mode
        if ($LASTEXITCODE) {throw 'Virtual output probe failed'}
    }
    if ($Live) {
        $probe=(Resolve-Path tests/HidMaestroProbe/bin/x64/Release/net10.0-windows10.0.19041.0/HidMaestroProbe.dll).Path
        $log=Join-Path $PWD ("artifacts/hm-live-"+(Get-Date -Format yyyyMMdd-HHmmss)+".txt")
        Write-Host $log
        $proc=Start-Process -FilePath $sdk -Verb RunAs -WindowStyle Hidden -ArgumentList @("`"$probe`"","--live","`"$log`"") -Wait -PassThru
        if(Test-Path $log){Get-Content $log}
        if($proc.ExitCode){throw "Live test failed: $($proc.ExitCode)"}
    }
} finally { Pop-Location }
