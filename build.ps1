<#
Builds the viewer, the portable zip and the installer into dist\.
  .\build.ps1                 new update: raises 1.0.0 to 1.0.1
  .\build.ps1 -Bump minor     new feature: 1.0.1 to 1.1.0
  .\build.ps1 -Bump none      rebuild the same version
  .\build.ps1 -Note "text"    adds the text to CHANGELOG.md
  .\build.ps1 -Quick          compiles the viewer only, for testing (about a second)
#>
param([ValidateSet('patch','minor','major','none')][string]$Bump = 'patch', [string]$Note = 'Update.', [switch]$Quick)
if ($Quick) { $Bump = 'none' }
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$root = $PSScriptRoot
$engineName = 'F3D-4.0.1-Windows-x86_64'
$engineHash = '7C36B7ABC2929DAFB7D93FC132354D69DBC1EA05C6BF858E7C70D75676CA56F8'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

# VERSION is the only place the number lives. It is saved only after a successful build.
$old = [IO.File]::ReadAllText("$root\VERSION").Trim()
$v = [Version]$old
$version = switch ($Bump) {
    'major' { "$($v.Major + 1).0.0" }
    'minor' { "$($v.Major).$($v.Minor + 1).0" }
    'patch' { "$($v.Major).$($v.Minor).$($v.Build + 1)" }
    'none'  { $old }
}

$dist = "$root\dist"; $app = "$dist\3DFileViewer"
$reuse = $Quick -and (Test-Path "$app\engine\f3d_c_api.dll")
if (-not $reuse) {
# Engine: official F3D release, checked against its published SHA-256 on every build.
$zip = "$root\vendor\$engineName.zip"
if (-not (Test-Path $zip)) {
    New-Item -ItemType Directory -Force "$root\vendor" | Out-Null
    $ProgressPreference = 'SilentlyContinue'
    Invoke-WebRequest -UseBasicParsing "https://github.com/f3d-app/f3d/releases/download/v4.0.1/$engineName.zip" -OutFile $zip
}
if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $engineHash) { throw "The engine download does not match its published checksum: $zip" }

if (Test-Path $app) { Remove-Item $app -Recurse -Force -Confirm:$false }
New-Item -ItemType Directory -Force "$app\engine", "$app\licenses", "$root\obj" | Out-Null

# Left out: the F3D programs, and osmesa.dll (54 MB software renderer the viewer never loads).
$skip = 'f3d.exe','f3d-console.exe','F3DShellExtension.dll','osmesa.dll'
$map = @{ "$engineName/bin/" = 'engine'; "$engineName/share/licenses/" = 'licenses' }
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    foreach ($e in $archive.Entries) {
        if (-not $e.Name -or $skip -contains $e.Name) { continue }
        foreach ($from in $map.Keys) {
            if (-not $e.FullName.StartsWith($from)) { continue }
            $to = Join-Path "$app\$($map[$from])" $e.FullName.Substring($from.Length).Replace('/', '\')
            [IO.Directory]::CreateDirectory((Split-Path $to)) | Out-Null
            [IO.Compression.ZipFileExtensions]::ExtractToFile($e, $to, $true)
        }
    }
} finally { $archive.Dispose() }
}

$info = "$root\obj\Version.cs"
Set-Content $info -Encoding UTF8 @"
using System.Reflection;
[assembly: AssemblyTitle("3D File Viewer")]
[assembly: AssemblyProduct("3D File Viewer")]
[assembly: AssemblyVersion("$version.0")]
[assembly: AssemblyInformationalVersion("$version")]
"@
$common = '-nologo', '-optimize+', '-platform:x64', '-target:winexe', "-win32icon:$root\assets\app.ico", "-win32manifest:$root\src\app.manifest"

& $csc $common "-out:$app\3DFileViewer.exe" '-r:Microsoft.CSharp.dll' '-r:System.IO.Compression.dll' '-r:System.IO.Compression.FileSystem.dll' '-r:System.Web.Extensions.dll' $info (Get-ChildItem "$root\src\*.cs").FullName
if ($LASTEXITCODE) { throw 'The viewer did not compile.' }
& $csc -nologo -optimize+ -platform:x64 -target:library "-out:$app\3DFileViewer.Thumbnails.dll" $info "$root\thumbs\Thumbnails.cs"
if ($LASTEXITCODE) { throw 'The thumbnail library did not compile.' }
if ($Quick) { Write-Output "Compiled $version (no installer)"; return }

Get-ChildItem $dist -File | Where-Object { $_.Name -match '^3DFileViewer-(Setup-)?\d+\.\d+\.\d+(-portable\.zip|\.exe)$' } | Remove-Item -Force -Confirm:$false
$portable = "$dist\3DFileViewer-$version-portable.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($app, $portable, 'Optimal', $false)
& $csc $common "-out:$dist\3DFileViewer-Setup-$version.exe" '-r:System.IO.Compression.dll' '-r:System.IO.Compression.FileSystem.dll' "-resource:$portable,payload.zip" $info "$root\setup\Setup.cs"
if ($LASTEXITCODE) { throw 'The installer did not compile.' }

if ($version -ne $old) {
    [IO.File]::WriteAllText("$root\VERSION", $version)
    $log = "$root\CHANGELOG.md"
    $entry = "# Changelog`n`n## $version ($(Get-Date -Format yyyy-MM-dd))`n`n- $Note`n"
    [IO.File]::WriteAllText($log, [IO.File]::ReadAllText($log).Replace("`r`n", "`n").Replace("# Changelog`n", $entry))
}
Write-Output "Built $version"
Get-ChildItem $dist -File | ForEach-Object { '{0}  {1:N1} MB' -f $_.Name, ($_.Length / 1MB) }
