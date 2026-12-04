param(
    [ValidateSet('All', 'Prepare', 'Restore', 'Build', 'Inspect', 'Test', 'Pack')]
    [string]$Stage = 'All',
    [switch]$AllowEmptyTests,
    [switch]$CleanInspectCache
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

if ($PSVersionTable.PSVersion.Major -lt 7) {
    throw 'PowerShell 7 or later is required.'
}
if (-not $IsWindows) {
    throw 'The solution pipeline requires Windows.'
}

$PSNativeCommandUseErrorActionPreference = $false
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$root = $PSScriptRoot
$artifacts = Join-Path $root 'artifacts'
$logs = Join-Path $artifacts 'logs'
$reports = Join-Path $artifacts 'reports'
$publish = Join-Path $root 'Publish'
$solution = Join-Path $root 'VSExtensions.FormatXaml.slnx'
$toolProject = Join-Path $root 'VSExtensions.FormatXaml.Tools/VSExtensions.FormatXaml.Tools.csproj'
$testProject = Join-Path $root 'VSExtensions.FormatXaml.Tests/VSExtensions.FormatXaml.Tests.csproj'

function Reset-Directory([string]$Path) {
    $resolved = [IO.Path]::GetFullPath($Path)
    if (-not $resolved.StartsWith($root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Cleanup target is outside the repository: $resolved"
    }
    if (Test-Path -LiteralPath $resolved) {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
    New-Item -ItemType Directory -Path $resolved -Force | Out-Null
}

function Invoke-Native([string]$Command, [string[]]$Arguments, [string]$LogName, [int[]]$AllowedExitCodes = @(0)) {
    New-Item -ItemType Directory -Path $logs -Force | Out-Null
    & $Command @Arguments 2>&1 | Tee-Object -FilePath (Join-Path $logs $LogName) | ForEach-Object { Write-Host $_ }
    $result = $LASTEXITCODE
    if ($result -notin $AllowedExitCodes) {
        throw "$Command failed with exit code $result. See artifacts/logs/$LogName."
    }
    return $result
}

function Read-ZipText($Archive, [string]$EntryName) {
    $entry = $Archive.GetEntry($EntryName)
    if ($null -eq $entry) {
        throw "Package entry is missing: $EntryName"
    }
    $reader = [IO.StreamReader]::new($entry.Open())
    try {
        return $reader.ReadToEnd()
    }
    finally {
        $reader.Dispose()
    }
}

Push-Location $root
try {
    $stages = if ($Stage -eq 'All') { @('Prepare', 'Restore', 'Build', 'Inspect', 'Test', 'Pack') } else { @($Stage) }
    foreach ($current in $stages) {
        Write-Host "== $current =="
        switch ($current) {
            'Prepare' {
                foreach ($command in @('dotnet', 'jb')) {
                    Get-Command $command -ErrorAction Stop | Out-Null
                }
                foreach ($path in @($logs, $reports, (Join-Path $artifacts 'tests'), (Join-Path $artifacts 'tool-smoke'), $publish)) {
                    Reset-Directory $path
                }
                if ($CleanInspectCache) {
                    Reset-Directory (Join-Path $artifacts 'resharper-cache')
                }
                $null = Invoke-Native 'dotnet' @('--info') 'environment.log'
            }
            'Restore' {
                $null = Invoke-Native 'dotnet' @('restore', $solution, '-p:Configuration=Release', '--locked-mode', '-warnaserror') 'restore.log'
            }
            'Build' {
                $null = Invoke-Native 'dotnet' @('build', $solution, '-c', 'Release', '--no-restore', '-warnaserror', '-nodeReuse:false', '-v', 'minimal') 'build.log'
            }
            'Inspect' {
                New-Item -ItemType Directory -Path $reports -Force | Out-Null
                $inspectionPath = Join-Path $reports 'inspect.xml'
                if (Test-Path -LiteralPath $inspectionPath) {
                    Remove-Item -LiteralPath $inspectionPath
                }
                $null = Invoke-Native 'jb' @('inspectcode', $solution, '--format=Xml', "--output=$inspectionPath", '--no-build', '--no-swea', '--properties=Configuration=Release', "--caches-home=$(Join-Path $artifacts 'resharper-cache')", '-e=WARNING', '--no-updates') 'inspect.log'
                [xml]$inspection = Get-Content -LiteralPath $inspectionPath -Raw
                if ($inspection.DocumentElement.Name -ne 'Report') {
                    throw 'InspectCode did not produce a valid report.'
                }
                if ($inspection.SelectNodes('//Issues/Project/Issue').Count -gt 0) {
                    throw 'InspectCode reported warnings or errors.'
                }
            }
            'Test' {
                $results = Join-Path $artifacts 'tests'
                Reset-Directory $results
                New-Item -ItemType Directory -Path $reports -Force | Out-Null
                foreach ($name in @('test-summary.json', 'tests-present', 'coverage-present')) {
                    $path = Join-Path $reports $name
                    if (Test-Path -LiteralPath $path) {
                        Remove-Item -LiteralPath $path
                    }
                }
                $result = Invoke-Native 'dotnet' @('run', '--project', $testProject, '-c', 'Release', '--no-build', '--no-restore', '--', '--report-xunit-trx', '--report-xunit-trx-filename', 'tests.trx', '--results-directory', $results, '--coverage', '--coverage-output', 'coverage.cobertura.xml', '--coverage-output-format', 'cobertura', '--coverage-settings', (Join-Path $root 'CodeCoverage.runsettings')) 'test.log' @(0, 2, 8)
                [xml]$testReport = Get-Content -LiteralPath (Join-Path $results 'tests.trx') -Raw
                $counters = $testReport.SelectSingleNode('//*[local-name()="Counters"]')
                if ($null -eq $counters) {
                    throw 'The test report has no counters.'
                }
                $total = [int]$counters.GetAttribute('total')
                $executed = [int]$counters.GetAttribute('executed')
                $passed = [int]$counters.GetAttribute('passed')
                $failed = [int]$counters.GetAttribute('failed')
                @{ total = $total; executed = $executed; passed = $passed; failed = $failed; exitCode = $result } |
                    ConvertTo-Json | Set-Content -LiteralPath (Join-Path $reports 'test-summary.json') -Encoding utf8
                if ($total -gt 0) {
                    New-Item -ItemType File -Path (Join-Path $reports 'tests-present') -Force | Out-Null
                }
                if ($failed -ne 0 -or $executed -ne $passed) {
                    throw 'The test report contains unsuccessful tests.'
                }
                if ($total -eq 0) {
                    if ($result -ne 8 -or -not $AllowEmptyTests) {
                        throw 'No tests were discovered. AllowEmptyTests is only for the initial scaffold.'
                    }
                    Write-Host 'No tests implemented yet; the scaffold allowance was applied. Coverage is not measured.'
                }
                else {
                    if ($result -ne 0) {
                        throw "The test runner failed with exit code $result."
                    }
                }
                [xml]$coverage = Get-Content -LiteralPath (Join-Path $results 'coverage.cobertura.xml') -Raw
                if ($coverage.DocumentElement.Name -ne 'coverage') {
                    throw 'Coverage output is invalid.'
                }
                if ($total -gt 0 -and $coverage.SelectNodes('//class/lines/line').Count -gt 0) {
                    New-Item -ItemType File -Path (Join-Path $reports 'coverage-present') -Force | Out-Null
                }
            }
            'Pack' {
                Reset-Directory $publish
                $null = Invoke-Native 'dotnet' @('pack', $toolProject, '-c', 'Release', '--no-build', '--no-restore', '-warnaserror', '-o', $publish) 'pack.log'
                $packages = @(Get-ChildItem -LiteralPath $publish -Filter '*.nupkg' -File)
                if ($packages.Count -ne 1) {
                    throw 'Expected exactly one tool package.'
                }
                $archive = [IO.Compression.ZipFile]::OpenRead($packages[0].FullName)
                try {
                    [xml]$specification = Read-ZipText $archive 'VSExtensions.FormatXaml.Tool.nuspec'
                    $version = $specification.SelectSingleNode('//*[local-name()="metadata"]/*[local-name()="version"]').InnerText
                    foreach ($entry in @('tools/net10.0/any/VSExtensions.FormatXaml.Core.dll', 'tools/net10.0/any/VSExtensions.FormatXaml.Tools.dll', 'tools/net10.0/any/DotnetToolSettings.xml')) {
                        if ($null -eq $archive.GetEntry($entry)) {
                            throw "Tool package entry is missing: $entry"
                        }
                    }
                }
                finally {
                    $archive.Dispose()
                }
                $vsixPath = Join-Path $root 'VSExtensions.FormatXaml.VisualStudio/bin/Release/vs18_11/VSExtensions.FormatXaml.VisualStudio.vsix'
                $archive = [IO.Compression.ZipFile]::OpenRead($vsixPath)
                try {
                    [xml]$manifest = Read-ZipText $archive 'extension.vsixmanifest'
                    $identity = $manifest.SelectSingleNode('//*[local-name()="Identity"]')
                    $target = $manifest.SelectSingleNode('//*[local-name()="InstallationTarget"]')
                    if ($identity.GetAttribute('Id') -ne 'VSExtensions.FormatXaml' -or $target.GetAttribute('Version') -ne '[18.12,19.0)') {
                        throw 'VSIX identity or supported Visual Studio version is incorrect.'
                    }
                    if (@($archive.Entries | Where-Object { $_.Name -eq 'VSExtensions.FormatXaml.Core.dll' }).Count -ne 1) {
                        throw 'The VSIX must contain the shared core.'
                    }
                }
                finally {
                    $archive.Dispose()
                }
                Copy-Item -LiteralPath $vsixPath -Destination $publish
                $smoke = Join-Path $artifacts 'tool-smoke'
                Reset-Directory $smoke
                $config = Join-Path $smoke 'NuGet.Config'
                $source = [Security.SecurityElement]::Escape($publish)
                [IO.File]::WriteAllText($config, "<configuration><packageSources><clear /><add key=`"local`" value=`"$source`" /></packageSources></configuration>`r`n", [Text.UTF8Encoding]::new($false))
                $install = Join-Path $smoke 'installed'
                $null = Invoke-Native 'dotnet' @('tool', 'install', 'VSExtensions.FormatXaml.Tool', '--version', $version, '--tool-path', $install, '--configfile', $config, '--no-cache') 'tool-install.log'
                try {
                    $null = Invoke-Native (Join-Path $install 'format-xaml.exe') @('--version') 'tool-run.log'
                }
                finally {
                    $null = Invoke-Native 'dotnet' @('tool', 'uninstall', 'VSExtensions.FormatXaml.Tool', '--tool-path', $install) 'tool-uninstall.log'
                }
                Get-ChildItem -LiteralPath $publish -File | Get-FileHash -Algorithm SHA256 |
                    ForEach-Object { "$($_.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($_.Path))" } |
                    Set-Content -LiteralPath (Join-Path $publish 'SHA256SUMS.txt') -Encoding utf8
            }
        }
    }
}
finally {
    Pop-Location
}

