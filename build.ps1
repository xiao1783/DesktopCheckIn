$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The x64 .NET Framework 4.x compiler was not found.'
}
$bin = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Path $bin -Force | Out-Null
$output = Join-Path $bin 'DesktopCheckIn.exe'
$references = 'UIAutomationClient', 'UIAutomationTypes', 'WindowsBase' | ForEach-Object {
    '/reference:' + (Join-Path $framework "WPF\$_.dll")
}
$sources = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File |
    Select-Object -ExpandProperty FullName
& $compiler /nologo /codepage:65001 /target:exe /optimize+ "/out:$output" @references @sources
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Output $output
