param([switch]$Checks)
$ErrorActionPreference = 'Stop'
$framework = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$libraries = 'System.Core','System.Xml','System.Xml.Linq','System.Drawing','System.Windows.Forms' |
    ForEach-Object { "/r:$framework\$_.dll" }
$libraries += 'PresentationCore','PresentationFramework','WindowsBase','System.Xaml' | ForEach-Object {
    if (Test-Path "$framework\WPF\$_.dll") { "/r:$framework\WPF\$_.dll" } else { "/r:$framework\$_.dll" }
}
$files = 'Orbit.cs','OrbitReadings.cs','OrbitPreferences.cs' | ForEach-Object { Join-Path $PSScriptRoot $_ }
$entry = '/main:OrbitDesktop.Program'
$output = Join-Path $PSScriptRoot 'Nour RAM Widget.exe'
$kind = '/target:winexe'
if ($Checks) {
    $entry='/main:OrbitDesktop.Checks'
    $kind='/target:exe'
    $files += Join-Path $PSScriptRoot 'OrbitChecks.cs'
    $output=Join-Path $PSScriptRoot 'OrbitChecks.exe'
}
& "$framework\csc.exe" /nologo /optimize+ $kind $entry "/out:$output" "/win32icon:$PSScriptRoot\Orbit.ico" "/win32manifest:$PSScriptRoot\Orbit.manifest" "/resource:$PSScriptRoot\Orbit.xaml,Orbit.xaml" @libraries @files
exit $LASTEXITCODE
