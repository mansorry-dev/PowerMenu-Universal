# Windows PowerShell 5.1 + built-in Windows Installer automation. No external toolchain.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$work = Join-Path $root ('local\msi-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
Set-Location -LiteralPath $work
Copy-Item -LiteralPath "$root\dist\PowerMenu\PowerMenu.exe","$root\dist\PowerMenu\README.txt","$root\dist\PowerMenu\LICENSE","$root\dist\PowerMenu\NOTICE.md" -Destination $work
@'
.OPTION EXPLICIT
.Set Cabinet=ON
.Set Compress=ON
.Set CompressionType=MSZIP
.Set CabinetNameTemplate=app.cab
.Set DiskDirectoryTemplate=.
.Set MaxDiskSize=0
PowerMenu.exe AppExe
README.txt Guide
LICENSE Terms
NOTICE.md Notices
'@ | Set-Content payload.ddf -Encoding Ascii
& "$env:SystemRoot\System32\makecab.exe" /F payload.ddf | Out-Null
if($LASTEXITCODE -or !(Test-Path app.cab)){throw 'Cabinet failed'}

New-Item -ItemType Directory -Path unpacked | Out-Null
& "$env:SystemRoot\System32\expand.exe" app.cab '-F:*' unpacked | Out-Null
if($LASTEXITCODE -or (Get-FileHash unpacked\Terms).Hash -ne (Get-FileHash LICENSE).Hash -or
   (Get-FileHash unpacked\Notices).Hash -ne (Get-FileHash NOTICE.md).Hash -or
   (Get-FileHash unpacked\Guide).Hash -ne (Get-FileHash README.txt).Hash -or
   (Get-FileHash unpacked\AppExe).Hash -ne (Get-FileHash PowerMenu.exe).Hash){throw 'CAB verification failed'}
$wi=New-Object -ComObject WindowsInstaller.Installer
$msi=Join-Path $work 'PowerMenu-Universal-v7.1-x64.msi'
$db=$wi.OpenDatabase($msi,3)
function Add-PowerMenuTable([string]$name,[string]$columns,[string]$types,[string]$keys,[string[]]$rows){
    $lines=@($columns,$types,"$name~$keys") + $rows
    $file="$name.idt"
    $lines | ForEach-Object {$_.Replace('~', [char]9)} | Set-Content -LiteralPath $file -Encoding ASCII
    try{$db.Import($work,$file)}catch{throw "Import $name failed. $_"}
}
function Add-PowerMenuStream([string]$table,[string]$id,[string]$path){
    $query='INSERT INTO '+[char]96+$table+[char]96+' ('+[char]96+'Name'+[char]96+','+[char]96+'Data'+[char]96+') VALUES (?, ?)'
    $view=$db.OpenView($query)
    $r=$wi.CreateRecord(2)
    $r.StringData(1)=$id
    $r.SetStream(2,$path)
    $view.Execute($r)
    $view.Close()
}
$summary=$db.SummaryInformation(20)
$summary.Property(2)='Installation Database'
$summary.Property(3)='PowerMenu Universal v7.1'
$summary.Property(4)='mansorry-dev'
$summary.Property(7)='x64;1033'
$summary.Property(9)=[guid]::NewGuid().ToString('B').ToUpperInvariant()
$summary.Property(14)=500
$summary.Property(15)=10
$summary.Property(18)='PowerMenu Universal'
$summary.Persist()
Add-PowerMenuTable Property 'Property~Value' 's72~l0' Property @(
 'ProductCode~{E13E5840-CA9B-4D26-9468-727338F87F1C}',
 'UpgradeCode~{952A355C-69B5-4707-B962-558FC2C37DE8}',
 'SecureCustomProperties~PM_PREVIOUS',
 'ProductLanguage~1033','ProductVersion~7.1.0','Manufacturer~mansorry-dev',
 'ProductName~PowerMenu Universal v7.1','ARPPRODUCTICON~PowerMenu.ico','INSTALLLEVEL~1',
 'ARPNOMODIFY~1','DefaultUIFont~NormalFont')
Add-PowerMenuTable Directory 'Directory~Directory_Parent~DefaultDir' 's72~S72~l255' Directory @(
 'TARGETDIR~~SourceDir','LocalAppDataFolder~TARGETDIR~.','ProgramMenuFolder~TARGETDIR~.',
 'Programs~LocalAppDataFolder~Programs','AppDir~Programs~PMENU|PowerMenu Universal')
Add-PowerMenuTable Feature 'Feature~Feature_Parent~Title~Description~Display~Level~Directory_~Attributes' 's38~S38~L64~L255~I2~i2~S72~i2' Feature @('Main~~PowerMenu~~1~1~AppDir~0')
Add-PowerMenuTable Component 'Component~ComponentId~Directory_~Attributes~Condition~KeyPath' 's72~S38~s72~i2~S255~S72' Component @(
 'Files~{C4D7B3A7-F8F0-4E10-9AA4-CBE251F43164}~AppDir~260~~InstalledKey')
Add-PowerMenuTable Registry 'Registry~Root~Key~Name~Value~Component_' 's72~i2~l255~L255~L0~s72' Registry @(
 'InstalledKey~1~Software\PowerMenuUniversal\Setup~InstallPath~[AppDir]~Files')
Add-PowerMenuTable FeatureComponents 'Feature_~Component_' 's38~s72' 'Feature_~Component_' @('Main~Files')
Add-PowerMenuTable File 'File~Component_~FileName~FileSize~Version~Language~Attributes~Sequence' 's72~s72~l255~i4~S72~S20~I2~i2' File @(
 "AppExe~Files~PMENU.EXE|PowerMenu.exe~$((Get-Item PowerMenu.exe).Length)~7.1.0.0~~512~1",
 "Guide~Files~README.txt~$((Get-Item README.txt).Length)~~~512~2",
 "Terms~Files~LICENSE~$((Get-Item LICENSE).Length)~~~512~3",
 "Notices~Files~NOTICE.md~$((Get-Item NOTICE.md).Length)~~~512~4")
Add-PowerMenuTable Media 'DiskId~LastSequence~DiskPrompt~Cabinet~VolumeLabel~Source' 'i2~i4~L64~S255~S32~S72' DiskId @('1~4~~#app.cab~~')
Add-PowerMenuTable Icon 'Name~Data' 's72~v0' Name @()
Add-PowerMenuStream Icon PowerMenu.ico "$root\src\PowerMenu.ico"
Add-PowerMenuStream _Streams app.cab "$work\app.cab"
Add-PowerMenuTable Shortcut 'Shortcut~Directory_~Name~Component_~Target~Arguments~Description~Hotkey~Icon_~IconIndex~ShowCmd~WkDir' 's72~s72~l128~s72~s72~S255~L255~I2~S72~I2~I2~S72' Shortcut @(
 'StartMenu~ProgramMenuFolder~PMENU|PowerMenu Universal~Files~[#AppExe]~~PowerMenu Universal~~PowerMenu.ico~0~1~AppDir')
Add-PowerMenuTable TextStyle 'TextStyle~FaceName~Size~Color~StyleBits' 's72~l32~i2~I4~I2' TextStyle @('NormalFont~Segoe UI~9~~','TitleFont~Segoe UI~13~~1')
Add-PowerMenuTable Dialog 'Dialog~HCentering~VCentering~Width~Height~Attributes~Title~Control_First~Control_Default~Control_Cancel' 's72~i2~i2~i2~i2~I4~L128~s50~S50~S50' Dialog @(
 'Confirm~50~50~320~158~3~[ProductName]~Install~Install~Cancel')
Add-PowerMenuTable Control 'Dialog_~Control~Type~X~Y~Width~Height~Attributes~Property~Text~Control_Next~Help' 's72~s50~s20~i2~i2~i2~i2~I4~S50~L0~S50~L50' 'Dialog_~Control' @(
 'Confirm~Title~Text~16~12~282~21~3~~{\TitleFont}PowerMenu Universal v7.1~~',
 'Confirm~Intro~Text~16~42~286~70~3~~Install for your Windows account and add a Start menu shortcut? Exit other PowerMenu versions from the tray first. No additional lighting or fan modules will be installed.~~',
 'Confirm~Install~PushButton~151~119~72~24~3~~Install~Cancel~',
 'Confirm~Cancel~PushButton~230~119~72~24~3~~Cancel~Install~')
Add-PowerMenuTable ControlEvent 'Dialog_~Control_~Event~Argument~Condition~Ordering' 's72~s50~s50~l255~S255~I2' 'Dialog_~Control_~Event~Argument~Condition' @(
 'Confirm~Install~EndDialog~Return~1~1','Confirm~Cancel~EndDialog~Exit~1~1')
# Prevent two MSI products from owning the same installation folder.
Add-PowerMenuTable Upgrade 'UpgradeCode~VersionMin~VersionMax~Language~Attributes~Remove~ActionProperty' 's38~S20~S20~S255~i4~S255~s72' 'UpgradeCode~VersionMin~VersionMax~Language~Attributes' @(
 '{952A355C-69B5-4707-B962-558FC2C37DE8}~~7.1.0~~2~~PM_PREVIOUS')
Add-PowerMenuTable LaunchCondition 'Condition~Description' 's255~l255' Condition @(
 'Installed OR NOT PM_PREVIOUS~Uninstall the earlier MSI version of PowerMenu before installing v7.1. Your user settings are kept.')
$cost=@('FindRelatedProducts~~25','LaunchConditions~~100','CostInitialize~~800','FileCost~~900','CostFinalize~~1000')
Add-PowerMenuTable InstallUISequence 'Action~Condition~Sequence' 's72~S255~I2' Action ($cost+@('Confirm~NOT Installed~1200','ExecuteAction~~1300'))
Add-PowerMenuTable InstallExecuteSequence 'Action~Condition~Sequence' 's72~S255~I2' Action ($cost+@(
 'InstallValidate~~1400','InstallInitialize~~1500','ProcessComponents~~1600','UnpublishFeatures~~1800',
 'RemoveShortcuts~~3200','RemoveRegistryValues~~3300','RemoveFiles~~3500','RemoveFolders~~3600',
 'CreateFolders~~3700','InstallFiles~~4000','CreateShortcuts~~4500','WriteRegistryValues~~5000',
 'RegisterUser~~6000','RegisterProduct~~6100','PublishFeatures~~6300','PublishProduct~~6400','InstallFinalize~~6600'))
$db.Commit()
$view=$db.OpenView('SELECT * FROM File')
$view.Execute()
for($i=0;$i -lt 4;$i++){if(!$view.Fetch()){throw 'Missing installed file'}}
if($view.Fetch()){throw 'Unexpected file count'}
$view.Close()
Copy-Item -LiteralPath $msi -Destination "$root\dist" -Force
Write-Output 'MSI created'
