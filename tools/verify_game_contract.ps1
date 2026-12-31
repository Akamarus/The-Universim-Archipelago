[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $ManagedPath,

    [string] $ContractPath = (Join-Path $PSScriptRoot '..\contracts\the-universim-1.1.16.49201.json'),

    [string] $DotNetPath = 'dotnet',

    [string] $ContractTestProject = (Join-Path $PSScriptRoot '..\client\tests\TheUniversim.Archipelago.Contract.Tests\TheUniversim.Archipelago.Contract.Tests.csproj')
)

$ErrorActionPreference = 'Stop'

try {
    $resolvedManagedPath = (Resolve-Path -LiteralPath $ManagedPath).Path
    $resolvedContractPath = (Resolve-Path -LiteralPath $ContractPath).Path
    $resolvedContractTestProject = (Resolve-Path -LiteralPath $ContractTestProject).Path
    $resolvedDotNetPath = (Get-Command -Name $DotNetPath -ErrorAction Stop).Source
    $contract = Get-Content -LiteralPath $resolvedContractPath -Raw | ConvertFrom-Json

    if ($contract.contractVersion -ne 1) {
        throw "Unsupported contract version: $($contract.contractVersion)"
    }

    $failures = [System.Collections.Generic.List[string]]::new()
    foreach ($assembly in $contract.assemblies) {
        $assemblyPath = Join-Path $resolvedManagedPath $assembly.file
        if (-not (Test-Path -LiteralPath $assemblyPath -PathType Leaf)) {
            $failures.Add("Missing required assembly: $($assembly.file)")
            continue
        }

        $actualHash = (Get-FileHash -LiteralPath $assemblyPath -Algorithm SHA256).Hash
        if ($actualHash -ne $assembly.sha256) {
            $failures.Add("Hash mismatch: $($assembly.file) (expected $($assembly.sha256), got $actualHash)")
        }
    }

    if ($failures.Count -gt 0) {
        $failures | ForEach-Object { Write-Error $_ }
        exit 1
    }

    Write-Output "Contract verified: $($contract.assemblies.Count) assemblies match $($contract.gameVersion)"

    $previousManagedPath = $env:UNIVERSIM_MANAGED_DIR
    try {
        $env:UNIVERSIM_MANAGED_DIR = $resolvedManagedPath
        $symbolOutput = & $resolvedDotNetPath test $resolvedContractTestProject `
            --no-restore `
            --configuration Release 2>&1
        $symbolExitCode = $LASTEXITCODE
        $symbolOutput | Write-Output

        if ($symbolExitCode -ne 0) {
            throw "Executable symbol contract verification failed with exit code $symbolExitCode."
        }
    }
    finally {
        $env:UNIVERSIM_MANAGED_DIR = $previousManagedPath
    }

    Write-Output 'Executable symbol contract verified.'
    exit 0
}
catch {
    Write-Error $_
    exit 2
}

