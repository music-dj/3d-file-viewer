# Opens one sample of each format offscreen. Good files must be visible; bad-* files must be refused without a crash.
$ErrorActionPreference = 'Stop'
$work = "$PSScriptRoot\..\obj\test"
New-Item -ItemType Directory -Force "$work\in", "$work\out" | Out-Null
python "$PSScriptRoot\make-samples.py" "$work\in"
$files = (Get-ChildItem "$work\in" -File).FullName
$quoted = ($files + "" | Where-Object { $_ } | ForEach-Object { "`"$_`"" }) -join ' '
$p = Start-Process "$PSScriptRoot\..\dist\3DFileViewer\3DFileViewer.exe" "--check `"$work\out`" $quoted" -PassThru
if (-not $p.WaitForExit(60000)) { $p.Kill(); throw 'The check did not finish within a minute.' }
$lines = @(Get-Content "$work\out\results.txt" -Encoding UTF8)
$wrong = @($lines | Where-Object { ($_ -match '^OK') -eq ($_ -match '^\w+\s+bad-') })
$lines
if ($wrong.Count -or $lines.Count -ne $files.Count) { Write-Output "FAILED: $($wrong.Count) wrong, $($lines.Count) of $($files.Count) checked"; exit 1 }
Write-Output "PASSED: $($lines.Count) files"
