param(
    [switch]$Test,
    [switch]$DesktopTest
)

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path -LiteralPath "$framework\csc.exe")) {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
}
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'The Windows .NET Framework compiler is required.'
}

Push-Location -LiteralPath $PSScriptRoot
try {
    New-Item -ItemType Directory -Path build -Force | Out-Null
    & .\tools\icon.ps1 -Path "$PSScriptRoot\build\Keycurse.ico"
    $options = @(
        '/nologo', '/optimize+', '/warn:4', '/warnaserror+', '/platform:anycpu',
        '/codepage:65001', '/win32manifest:src\app.manifest', '/win32icon:build\Keycurse.ico',
        '/resource:src\Guide.xaml,Guide.xaml', '/reference:System.Drawing.dll',
        '/reference:System.Windows.Forms.dll', '/reference:System.Xaml.dll',
        "/reference:$framework\WPF\WindowsBase.dll",
        "/reference:$framework\WPF\PresentationCore.dll",
        "/reference:$framework\WPF\PresentationFramework.dll"
    )
    $sources = @(Get-ChildItem -LiteralPath .\src -Filter '*.cs' | ForEach-Object { $_.FullName })
    if ($Test -or $DesktopTest) {
        $tests = @(Get-ChildItem -LiteralPath .\tests -Filter '*.cs' | ForEach-Object { $_.FullName })
        & $compiler @options '/target:exe' '/main:Keycurse.Tests' '/out:build\Tests.exe' @sources @tests
        if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
        if ($DesktopTest) { & .\build\Tests.exe --desktop } else { & .\build\Tests.exe }
        if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
    }
    & $compiler @options '/target:winexe' '/out:build\Keycurse.exe' @sources
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    Copy-Item -LiteralPath .\build\Keycurse.exe -Destination .\Keycurse.exe -Force
    Write-Output "Built $PSScriptRoot\Keycurse.exe"
}
finally {
    Pop-Location
}
