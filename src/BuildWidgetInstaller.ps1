$ErrorActionPreference = 'Stop'
$stage = Join-Path $PSScriptRoot 'widget-msi'
New-Item -ItemType Directory -Force -Path $stage | Out-Null
$outputDir = Join-Path $PSScriptRoot '..\build'
New-Item -ItemType Directory -Force -Path $outputDir | Out-Null
$msi = [IO.Path]::GetFullPath((Join-Path $outputDir 'Nour RAM Widget Setup.msi'))
$exe = Get-Item -LiteralPath (Join-Path $PSScriptRoot 'Nour RAM Widget.exe')
$cab = Join-Path $stage 'widget.cab'
@"
.OPTION EXPLICIT
.Set CabinetNameTemplate=widget.cab
.Set DiskDirectoryTemplate="$stage"
.Set InfFileName="$stage\layout.inf"
.Set RptFileName="$stage\layout.rpt"
.Set Cabinet=on
.Set Compress=on
.Set CompressionType=MSZIP
"$($exe.FullName)" WidgetExe
"@ | Set-Content -LiteralPath "$stage\cab.ddf" -Encoding ascii
& makecab.exe /f "$stage\cab.ddf" | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Could not build installer cabinet.' }

function Invoke-Com($object, $method, [object[]]$arguments) {
    for ($i=0; $i -lt $arguments.Length; $i++) {
        $arguments[$i] = $arguments[$i].PSObject.BaseObject
    }
    $object.GetType().InvokeMember($method, 'InvokeMethod', $null, $object, $arguments)
}
$installer = New-Object -ComObject WindowsInstaller.Installer
$db = Invoke-Com $installer OpenDatabase @($msi, 3)
function Table([string]$name, [string]$definition) {
    $rows = ($definition.Trim() -split '\r?\n') | ForEach-Object { $_.Trim().Replace('|', [char]9).Replace('~','|') }
    [IO.File]::WriteAllLines("$stage\$name.idt", [string[]]$rows, [Text.Encoding]::ASCII)
    Invoke-Com $db Import @($stage, "$name.idt")
}
function Stream([string]$table, [string]$column, [string]$key, [string]$file) {
    $query = 'INSERT INTO `{0}` (`Name`, `{1}`) VALUES (?, ?)' -f $table,$column
    $view = Invoke-Com $db OpenView @($query)
    $record = Invoke-Com $installer CreateRecord @(2)
    $record.GetType().InvokeMember('StringData','SetProperty',$null,$record,@(1,$key))
    Invoke-Com $record SetStream @(2,$file)
    Invoke-Com $view Execute @($record)
    Invoke-Com $view Close @()
}
Table Property @'
Property|Value
s72|l0
Property|Property
ProductName|Nour RAM Widget
ProductVersion|1.0.0
ProductLanguage|1033
ProductCode|{2867FF28-B911-4A87-B2AB-4A19D23FDB9B}
UpgradeCode|{AF8E0EB2-CF18-40C8-8B96-04D43F17E015}
Manufacturer|Nour
ARPNOMODIFY|1
ARPPRODUCTICON|WidgetIcon
ARPCOMMENTS|Desktop battery, network and RAM monitor.
'@
Table Directory @'
Directory|Directory_Parent|DefaultDir
s72|S72|l255
Directory|Directory
TARGETDIR||SourceDir
LocalAppDataFolder|TARGETDIR|.
UserPrograms|LocalAppDataFolder|Programs
INSTALLDIR|UserPrograms|NOURRAM~Nour RAM Widget
ProgramMenuFolder|TARGETDIR|.
MENUFOLDER|ProgramMenuFolder|NOURRAM~Nour RAM Widget
StartupFolder|TARGETDIR|.
'@
Table Component @'
Component|ComponentId|Directory_|Attributes|Condition|KeyPath
s72|S38|s72|i2|S255|S72
Component|Component
Widget|{C27E52A5-48AC-4202-BBA0-981615EA9922}|INSTALLDIR|4||WidgetPath
'@
Table Feature @'
Feature|Feature_Parent|Title|Description|Display|Level|Directory_|Attributes
s38|S38|L64|L255|I2|i2|S72|i2
Feature|Feature
DesktopWidget||Nour RAM Widget|Desktop widget and Windows shortcuts.|1|1|INSTALLDIR|0
'@
Table FeatureComponents @'
Feature_|Component_
s38|s72
FeatureComponents|Feature_|Component_
DesktopWidget|Widget
'@
Table File @"
File|Component_|FileName|FileSize|Version|Language|Attributes|Sequence
s72|s72|l255|i4|S72|S20|I2|i2
File|File
WidgetExe|Widget|NOURRAM.EXE~Nour RAM Widget.exe|$($exe.Length)|1.0.0.0|0|512|1
"@
Table Media @'
DiskId|LastSequence|DiskPrompt|Cabinet|VolumeLabel|Source
i2|i4|L64|S255|S32|S72
Media|DiskId
1|1||#widget.cab||
'@
Table Registry @'
Registry|Root|Key|Name|Value|Component_
s72|i2|l255|L255|L0|s72
Registry|Registry
WidgetPath|1|Software\Nour\RAM Widget|InstallLocation|[INSTALLDIR]|Widget
'@
Table Icon @'
Name|Data
s72|v0
Icon|Name
'@
Table Shortcut @'
Shortcut|Directory_|Name|Component_|Target|Arguments|Description|Hotkey|Icon_|IconIndex|ShowCmd|WkDir
s72|s72|l128|s72|s72|S255|L255|I2|S72|I2|I2|S72
Shortcut|Shortcut
OpenWidget|MENUFOLDER|NOURRAM~Nour RAM Widget|Widget|[#WidgetExe]||Open Nour RAM Widget.| |WidgetIcon|0|1|INSTALLDIR
SignInWidget|StartupFolder|NOURRAM~Nour RAM Widget|Widget|[#WidgetExe]||Start Nour RAM Widget at sign-in.| |WidgetIcon|0|1|INSTALLDIR
'@.Replace('| |','||')
Table RemoveFile @'
FileKey|Component_|FileName|DirProperty|InstallMode
s72|s72|L255|s72|i2
RemoveFile|FileKey
RemoveMenuDir|Widget||MENUFOLDER|2
'@
Table CustomAction @'
Action|Type|Source|Target
s72|i2|S72|S255
CustomAction|Action
SetInstallLocation|51|ARPINSTALLLOCATION|[INSTALLDIR]
'@
Table InstallExecuteSequence @'
Action|Condition|Sequence
s72|S255|I2
InstallExecuteSequence|Action
ValidateProductID||700
CostInitialize||800
FileCost||900
CostFinalize||1000
SetInstallLocation||1100
InstallValidate||1400
InstallInitialize||1500
ProcessComponents||1600
UnpublishFeatures||1800
RemoveRegistryValues||2600
RemoveShortcuts||3200
RemoveFiles||3500
InstallFiles||4000
CreateShortcuts||4500
WriteRegistryValues||5000
RegisterUser||6000
RegisterProduct||6100
PublishFeatures||6300
PublishProduct||6400
InstallFinalize||6600
'@
Table InstallUISequence @'
Action|Condition|Sequence
s72|S255|I2
InstallUISequence|Action
CostInitialize||800
FileCost||900
CostFinalize||1000
ExecuteAction||1300
'@
Stream _Streams Data 'widget.cab' $cab
Stream Icon Data 'WidgetIcon' (Join-Path $PSScriptRoot 'Orbit.ico')
$summary = $db.GetType().InvokeMember('SummaryInformation','GetProperty',$null,$db,@(20))
$properties = @{2='Installation Database';3='Nour RAM Widget';4='Nour';7='Intel;1033';9=([guid]::NewGuid().ToString('B').ToUpperInvariant());14=200;15=10;18='Nour RAM Widget Setup'}
foreach ($id in $properties.Keys) {
    $summary.GetType().InvokeMember('Property','SetProperty',$null,$summary,@([int]$id,$properties[$id]))
}
Invoke-Com $summary Persist @()
Invoke-Com $db Commit @()
Write-Output $msi
