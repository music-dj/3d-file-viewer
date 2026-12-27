# Drives the thumbnail library the way File Explorer does (a stream in, a bitmap out) and checks colour and transparency.
# Also checks how a GitHub release is read. Needs a build in dist\ and Python.
param([string[]]$Files, [int]$Size = 256)   # with -Files: only draws those files into obj\thumbs\out
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $work = "$root\obj\thumbs"; $app = "$root\dist\3DFileViewer"
New-Item -ItemType Directory -Force "$work\in", "$work\out" | Out-Null
Add-Type -Path "$app\3DFileViewer.Thumbnails.dll"
Add-Type -ReferencedAssemblies "$app\3DFileViewer.Thumbnails.dll", System.Drawing -TypeDefinition @'
using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices; using System.Runtime.InteropServices.ComTypes;
public static class Shell32 {
    [DllImport("shlwapi", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateStreamOnFileEx(string f, uint mode, uint a, bool create, IntPtr t, out IStream s);
    [DllImport("gdi32")] static extern int GetObject(IntPtr h, int n, ref BITMAP b);
    [DllImport("gdi32")] static extern bool DeleteObject(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int type, w, h, stride; public short planes, bpp; public IntPtr bits; }
    // "corner alpha, share of drawn pixels, mean R, G, B of drawn pixels"
    public static double[] Draw(string file, uint size, string png) {
        IStream s; SHCreateStreamOnFileEx(file, 0x40, 0, false, IntPtr.Zero, out s);
        var p = new ThumbnailProvider(); IntPtr h; int alpha;
        p.Initialize(s, 0); p.GetThumbnail(size, out h, out alpha);
        var b = new BITMAP(); GetObject(h, Marshal.SizeOf(b), ref b);
        var px = new byte[b.w * b.h * 4]; Marshal.Copy(b.bits, px, 0, px.Length); DeleteObject(h);
        double n = 0, r = 0, g = 0, bl = 0;
        for (int i = 0; i < px.Length; i += 4) if (px[i + 3] > 200) { n++; bl += px[i]; g += px[i + 1]; r += px[i + 2]; }
        using (var o = new Bitmap(b.w, b.h, PixelFormat.Format32bppPArgb)) {
            var d = o.LockBits(new Rectangle(0, 0, b.w, b.h), ImageLockMode.WriteOnly, o.PixelFormat); Marshal.Copy(px, 0, d.Scan0, px.Length); o.UnlockBits(d);
            o.RotateFlip(RotateFlipType.RotateNoneFlipY); o.Save(png); }
        return new[] { px[3], n / (b.w * b.h), r / n, g / n, bl / n, b.w };
    }
}
'@
if ($Files) {
    foreach ($f in $Files) {
        $t = [Diagnostics.Stopwatch]::StartNew()
        try { $v = [Shell32]::Draw($f, $Size, "$work\out\$([IO.Path]::GetFileName($f)).png"); $say = 'filled {0:P0} rgb {1:N0},{2:N0},{3:N0}' -f $v[1], $v[2], $v[3], $v[4] } catch { $say = 'none: ' + $_.Exception.InnerException.Message }
        '{0,6} ms  {1}  {2}' -f $t.ElapsedMilliseconds, $say, [IO.Path]::GetFileName($f)
    }
    return
}

$wrong = 0
function Test-That($what, $ok) { if (-not $ok) { $script:wrong++ }; Write-Output ("{0} {1}" -f $(if ($ok) { 'OK  ' } else { 'FAIL' }), $what) }
python "$PSScriptRoot\make-samples.py" "$work\in"
$red = { param($r, $g, $b) $r -gt 2 * $g -and $r -gt 2 * $b }; $any = { $true }
$cases = [ordered]@{
    'colored.3mf' = $red; 'colored.step' = { param($r, $g, $b) $r -gt $g -and $g -gt $b }; 'model.glb' = { param($r, $g, $b) $b -gt $g -and $g -gt $r }
    'picture.3mf' = { param($r, $g, $b) $g -gt 2 * $r }; 'binary.stl' = $any; 'model.obj' = $any; 'bambu-style.3mf' = $any; 'ring.gcode' = $any
}
$cases['حامل طابعة.stl'] = $any
foreach ($name in $cases.Keys) {
    $v = [Shell32]::Draw("$work\in\$name", $Size, "$work\out\$name.png")
    $clear = $name -eq 'picture.3mf' -or $v[0] -eq 0
    Test-That "$name  filled $($v[1].ToString('P0')), rgb $([int]$v[2]) $([int]$v[3]) $([int]$v[4])" ($v[5] -eq $Size -and $clear -and $v[1] -gt 0.05 -and (& $cases[$name] $v[2] $v[3] $v[4]))
}
foreach ($name in 'bad-noise.3mf', 'bad-empty.stl') {
    $refused = $false; try { [Shell32]::Draw("$work\in\$name", $Size, "$work\out\$name.png") | Out-Null } catch { $refused = $true }
    Test-That "$name  keeps its plain icon" $refused
}
Test-That 'no temporary files left' (-not (Get-ChildItem $env:TEMP -Filter '3DFileViewer-*' | Where-Object { $_.Extension -ne '.exe' -and $_.Extension -ne '.old' }))

Add-Type -ReferencedAssemblies System.Web.Extensions -TypeDefinition ([IO.File]::ReadAllText("$root\src\Update.cs") + @'
public static class UpdateCheck { public static string Read(string json, string current) { var r = Updater.Parse(json, current); return r == null ? "" : r.Version + " " + r.Sha256; } }
'@)
$json = '{"tag_name":"v1.10.0","assets":[{"name":"3DFileViewer-Setup-1.10.0.exe","browser_download_url":"https://github.com/x","digest":"sha256:ab"}]}'
Test-That 'update: 1.10.0 is newer than 1.9.0' ([UpdateCheck]::Read($json, '1.9.0') -eq '1.10.0 ab')
Test-That 'update: the same version is not offered' ([UpdateCheck]::Read($json, '1.10.0') -eq '')
Test-That 'update: a release without its installer is not offered' ([UpdateCheck]::Read('{"tag_name":"v2.0.0","assets":[]}', '1.0.0') -eq '')

# Registration, with HKEY_CURRENT_USER pointed at a scratch key so the real settings are never touched.
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Hive { [DllImport("advapi32")] public static extern int RegOverridePredefKey(IntPtr key, IntPtr to); }
"@
$scratch = "Software\3DFileViewerTest-$PID"; $hkcu = [IntPtr]::new(-2147483647)
$key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($scratch)
if ([Hive]::RegOverridePredefKey($hkcu, $key.Handle.DangerousGetHandle())) { throw 'Could not redirect the registry.' }
try {
    $user = [Microsoft.Win32.Registry]::CurrentUser
    $slot = { param($ext) $k = $user.OpenSubKey("Software\Classes\.$ext\shellex\{e357fccd-a995-4576-b01f-234630154e96}"); if ($k) { $k.GetValue(''); $k.Close() } }
    $k = $user.CreateSubKey('Software\Classes\.stl\shellex\{e357fccd-a995-4576-b01f-234630154e96}'); $k.SetValue('', '{OTHER}'); $k.Close()
    $shell = [Reflection.Assembly]::LoadFrom("$app\3DFileViewer.exe").GetType('Shell'); $ours = '{5D0B8B0E-3C0B-4C57-9B0E-6C1F6E2B7A31}'
    $shell.GetMethod('Register').Invoke($null, $null); $shell.GetMethod('Register').Invoke($null, $null)
    Test-That 'register: STL, 3MF and GLB use our thumbnails' ((& $slot stl) -eq $ours -and (& $slot 3mf) -eq $ours -and (& $slot glb) -eq $ours)
    $k = $user.OpenSubKey("Software\Classes\CLSID\$ours\InprocServer32"); $base = $k.GetValue('CodeBase'); $k.Close()
    Test-That 'register: the library address is not percent-encoded' ($base -eq 'file:///' + (Resolve-Path "$app\3DFileViewer.Thumbnails.dll").Path.Replace('\', '/'))
    $shell.GetMethod('Unregister').Invoke($null, $null)
    Test-That 'unregister: STL gets its earlier program back, 3MF is cleared' ((& $slot stl) -eq '{OTHER}' -and -not (& $slot 3mf))
} finally {
    [Hive]::RegOverridePredefKey($hkcu, [IntPtr]::Zero) | Out-Null; $key.Close()
    [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($scratch)
}

if ($wrong) { Write-Output "FAILED: $wrong wrong"; exit 1 }
Write-Output 'PASSED'
