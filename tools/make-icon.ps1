# Draws assets/moonbar.ico (a crescent on a violet tile).
Add-Type -AssemblyName System.Drawing
$out = Join-Path $PSScriptRoot '..\assets\moonbar.ico'
$pngs = foreach ($s in 16,24,32,48,64,256) {
  $b = New-Object Drawing.Bitmap $s,$s; $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'
  $p = New-Object Drawing.Drawing2D.GraphicsPath; $d = $s*0.46; $e = $s-1
  $p.AddArc(0,0,$d,$d,180,90); $p.AddArc($e-$d,0,$d,$d,270,90); $p.AddArc($e-$d,$e-$d,$d,$d,0,90); $p.AddArc(0,$e-$d,$d,$d,90,90); $p.CloseFigure()
  $br = New-Object Drawing.Drawing2D.LinearGradientBrush (New-Object Drawing.Rectangle 0,0,$s,$s),([Drawing.Color]::FromArgb(122,70,240)),([Drawing.Color]::FromArgb(20,8,60)),70
  $g.FillPath($br,$p)
  $m = New-Object Drawing.Drawing2D.GraphicsPath; $m.AddEllipse([single]($s*.22),[single]($s*.22),[single]($s*.56),[single]($s*.56)); $r = New-Object Drawing.Region $m
  $c = New-Object Drawing.Drawing2D.GraphicsPath; $c.AddEllipse([single]($s*.40),[single]($s*.13),[single]($s*.50),[single]($s*.50)); $r.Exclude($c); $g.FillRegion([Drawing.Brushes]::White,$r)
  $g.FillEllipse((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(242,184,75))),[single]($s*.60),[single]($s*.27),[single]($s*.15),[single]($s*.15)); $g.Dispose()
  $ms = New-Object IO.MemoryStream; $b.Save($ms,[Drawing.Imaging.ImageFormat]::Png); ,@($s,$ms.ToArray())
}
$w = New-Object IO.BinaryWriter ([IO.File]::Create($out)); $w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$pngs.Count); $o = 6 + 16*$pngs.Count
foreach ($x in $pngs) { $w.Write([byte]($x[0] % 256)); $w.Write([byte]($x[0] % 256)); $w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]32); $w.Write([int]$x[1].Length); $w.Write([int]$o); $o += $x[1].Length }
foreach ($x in $pngs) { $w.Write([byte[]]$x[1]) }; $w.Close()
