# Draws app.ico. Run it only when the icon itself changes.
Add-Type -AssemblyName System.Drawing
$pngs = foreach ($n in 16, 24, 32, 48, 64, 256) {
    $b = New-Object Drawing.Bitmap $n, $n
    $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'
    $s = $n / 64.0
    $g.Clear([Drawing.Color]::FromArgb(38, 63, 150))
    $pen = New-Object Drawing.Pen ([Drawing.Color]::White), ([Math]::Max(1.6, 4 * $s)); $pen.LineJoin = 'Round'
    function P($x, $y) { New-Object Drawing.PointF ($x * $s), ($y * $s) }
    $hex = [Drawing.PointF[]]@((P 32 9), (P 52 20.5), (P 52 43.5), (P 32 55), (P 12 43.5), (P 12 20.5))
    $top = [Drawing.PointF[]]@((P 32 9), (P 52 20.5), (P 32 32), (P 12 20.5))
    $g.FillPolygon((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(150, 170, 230))), $top)
    $g.DrawPolygon($pen, $hex); $g.DrawPolygon($pen, $top); $g.DrawLine($pen, (P 32 32), (P 32 55))
    $m = New-Object IO.MemoryStream; $b.Save($m, [Drawing.Imaging.ImageFormat]::Png)
    [pscustomobject]@{ Size = $n; Bytes = $m.ToArray() }
}
$w = New-Object IO.BinaryWriter ([IO.File]::Create("$PSScriptRoot\app.ico"))
$w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$pngs.Count)
$offset = 6 + 16 * $pngs.Count
foreach ($p in $pngs) {
    $w.Write([byte]($p.Size % 256)); $w.Write([byte]($p.Size % 256)); $w.Write([int16]0)
    $w.Write([int16]1); $w.Write([int16]32); $w.Write([int]$p.Bytes.Length); $w.Write([int]$offset)
    $offset += $p.Bytes.Length
}
foreach ($p in $pngs) { $w.Write([byte[]]$p.Bytes) }
$w.Close()
