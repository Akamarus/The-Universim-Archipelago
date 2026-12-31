BeforeAll {
    $script:VerifierPath = Join-Path $PSScriptRoot '..\verify_game_contract.ps1'
    $script:PowerShellPath = Join-Path $PSHOME 'pwsh.exe'

    function New-TestContract {
        param(
            [Parameter(Mandatory)]
            [string] $Root,

            [Parameter(Mandatory)]
            [object[]] $Assemblies
        )

        $contractPath = Join-Path $Root 'contract.json'
        @{
            contractVersion = 1
            gameVersion     = 'test-build'
            assemblies      = $Assemblies
        } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $contractPath -Encoding utf8

        return $contractPath
    }

    function Invoke-TestVerifier {
        param(
            [Parameter(Mandatory)]
            [string] $ManagedPath,

            [Parameter(Mandatory)]
            [string] $ContractPath,

            [int] $DotNetExitCode = 0
        )

        $dotNetPath = Join-Path $script:TestRoot 'fake-dotnet.ps1'
        $contractTestProject = Join-Path $script:TestRoot 'Contract.Tests.csproj'
        $markerPath = Join-Path $script:TestRoot 'dotnet-arguments.txt'
        [System.IO.File]::WriteAllText($contractTestProject, '<Project />')
        [System.IO.File]::WriteAllText(
            $dotNetPath,
            "param([Parameter(ValueFromRemainingArguments=`$true)][string[]] `$Arguments)`n" +
            "[System.IO.File]::WriteAllText('$($markerPath.Replace("'", "''"))', (`$Arguments -join [Environment]::NewLine))`n" +
            "exit $DotNetExitCode`n")

        $output = & $script:PowerShellPath -NoProfile -File $script:VerifierPath `
            -ManagedPath $ManagedPath `
            -ContractPath $ContractPath `
            -DotNetPath $dotNetPath `
            -ContractTestProject $contractTestProject 2>&1

        return [pscustomobject]@{
            ExitCode = $LASTEXITCODE
            Output   = ($output -join [Environment]::NewLine)
            Marker   = $markerPath
        }
    }
}

Describe 'verify_game_contract.ps1' {
    BeforeEach {
        $script:TestRoot = Join-Path ([System.IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N'))
        $script:ManagedPath = Join-Path $script:TestRoot 'Managed'
        New-Item -ItemType Directory -Path $script:ManagedPath -Force | Out-Null
    }

    AfterEach {
        Remove-Item -LiteralPath $script:TestRoot -Recurse -Force
    }

    It 'accepts a managed directory whose required assembly hashes match' {
        [System.IO.File]::WriteAllBytes((Join-Path $script:ManagedPath 'Empty.dll'), [byte[]]::new(0))
        [System.IO.File]::WriteAllBytes((Join-Path $script:ManagedPath 'Abc.dll'), [Text.Encoding]::ASCII.GetBytes('abc'))
        $contractPath = New-TestContract -Root $script:TestRoot -Assemblies @(
            @{ file = 'Empty.dll'; sha256 = 'E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855' }
            @{ file = 'Abc.dll'; sha256 = 'BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD' }
        )

        $result = Invoke-TestVerifier -ManagedPath $script:ManagedPath -ContractPath $contractPath

        $result.ExitCode | Should -Be 0
        $result.Output | Should -Match 'Contract verified: 2 assemblies match test-build'
        $result.Output | Should -Match 'Executable symbol contract verified'
        $result.Marker | Should -Exist
        (Get-Content -LiteralPath $result.Marker -Raw) | Should -Match 'test'
    }

    It 'rejects a missing required assembly' {
        $contractPath = New-TestContract -Root $script:TestRoot -Assemblies @(
            @{ file = 'Missing.dll'; sha256 = 'E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855' }
        )

        $result = Invoke-TestVerifier -ManagedPath $script:ManagedPath -ContractPath $contractPath

        $result.ExitCode | Should -Not -Be 0
        $result.Output | Should -Match 'Missing required assembly: Missing.dll'
        $result.Marker | Should -Not -Exist
    }

    It 'rejects an assembly whose hash does not match' {
        [System.IO.File]::WriteAllBytes((Join-Path $script:ManagedPath 'Changed.dll'), [Text.Encoding]::ASCII.GetBytes('abc'))
        $contractPath = New-TestContract -Root $script:TestRoot -Assemblies @(
            @{ file = 'Changed.dll'; sha256 = 'E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855' }
        )

        $result = Invoke-TestVerifier -ManagedPath $script:ManagedPath -ContractPath $contractPath

        $result.ExitCode | Should -Not -Be 0
        $result.Output | Should -Match 'Hash mismatch: Changed.dll'
        $result.Marker | Should -Not -Exist
    }

    It 'propagates failure from executable symbol verification' {
        [System.IO.File]::WriteAllBytes((Join-Path $script:ManagedPath 'Empty.dll'), [byte[]]::new(0))
        $contractPath = New-TestContract -Root $script:TestRoot -Assemblies @(
            @{ file = 'Empty.dll'; sha256 = 'E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855' }
        )

        $result = Invoke-TestVerifier `
            -ManagedPath $script:ManagedPath `
            -ContractPath $contractPath `
            -DotNetExitCode 9

        $result.ExitCode | Should -Not -Be 0
        $result.Output | Should -Match 'Executable symbol contract verification failed'
        $result.Marker | Should -Exist
    }
}
