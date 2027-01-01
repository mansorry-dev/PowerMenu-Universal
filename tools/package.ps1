# Run in Windows PowerShell 5.1. All files stay local.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Set-Location -LiteralPath $root
$build=Join-Path $root 'dist\PowerMenu'
New-Item -ItemType Directory -Force -Path $build | Out-Null
& .\src\build.cmd
if($LASTEXITCODE){throw 'Application build failed'}
& .\src\build.cmd test
if($LASTEXITCODE){throw 'Tests failed'}
Copy-Item -LiteralPath 'src\PowerMenu.exe','docs\README.txt','LICENSE','NOTICE.md' -Destination $build -Force
$files=@(Get-ChildItem -LiteralPath $build -Force)
if($files.Count -ne 4){throw 'Unexpected portable files'}
$archive=Join-Path $root 'dist\PowerMenu-Universal-v7.1.zip'
Compress-Archive -LiteralPath $build -DestinationPath $archive -Force
Add-Type -AssemblyName System.IO.Compression.FileSystem
$package=[IO.Compression.ZipFile]::OpenRead($archive)
try {
    if($package.Entries.Count -ne 4){throw 'Unexpected entry count'}
    foreach($entry in $package.Entries){
        if($entry.FullName.Replace('\','/') -notin 'PowerMenu/PowerMenu.exe','PowerMenu/README.txt','PowerMenu/LICENSE','PowerMenu/NOTICE.md'){throw 'Unexpected file'}
        $stream=$entry.Open()
        try {
            if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath (Join-Path $build $entry.Name)).Hash){throw 'ZIP mismatch'}
        }finally{$stream.Dispose()}
    }
}finally{$package.Dispose()}
& powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File installer\build.ps1
if($LASTEXITCODE){throw 'MSI build failed'}
$msi=(Resolve-Path 'dist\PowerMenu-Universal-v7.1-x64.msi').Path
$wi=New-Object -ComObject WindowsInstaller.Installer
$session=$wi.OpenPackage($msi,1)
foreach($action in 'CostInitialize','FileCost','CostFinalize'){
    if($session.DoAction($action) -ne 1){throw "MSI validation failed: $action"}
}
if($session.Property('AppDir').TrimEnd('\') -ne (Join-Path $env:LOCALAPPDATA 'Programs\PowerMenu Universal') -or $session.Property('ALLUSERS')){throw 'Wrong target'}
# Build from the same tree as the executable. Never include local settings or build products.
$source=Join-Path $root 'dist\PowerMenu-Universal-v7.1-source.zip'
$inputs=@(Get-Item -Force -LiteralPath '.gitignore','.gitattributes','LICENSE','NOTICE.md','CHANGELOG.md','README.md','SECURITY.md',
    'tools\package.ps1','installer\build.ps1','src\build.cmd','src\PowerMenu.ico','src\Lighting\AppxManifest.xml','docs\README.txt',
    'ROADMAP.md','.github\ISSUE_TEMPLATE\hardware-ru.yml','.github\ISSUE_TEMPLATE\hardware-en.yml',
    '.github\ISSUE_TEMPLATE\bug-ru.yml','.github\ISSUE_TEMPLATE\bug-en.yml',
    '.github\ISSUE_TEMPLATE\feature-ru.yml','.github\ISSUE_TEMPLATE\feature-en.yml')
$inputs+=Get-ChildItem -File -LiteralPath 'src','src\Lighting','tests' -Filter '*.cs'
$inputs+=Get-ChildItem -File -LiteralPath 'docs' | Where-Object {$_.Extension -in '.md','.png','.svg'}
$zip=[IO.Compression.ZipArchive]::new([IO.File]::Create($source),[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach($item in ($inputs | Sort-Object FullName)){
        if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unexpected link in source'}
        $relative=$item.FullName.Substring($root.Length+1).Replace('\','/')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$item.FullName,$relative)
    }
}finally{$zip.Dispose()}
@($archive,$msi,$source) | ForEach-Object {
    (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($_)
} | Set-Content -LiteralPath 'dist\SHA256SUMS.txt' -Encoding ASCII
Get-Content -LiteralPath 'dist\SHA256SUMS.txt'
