# Dibuja el icono de Vitral Dock y lo guarda en src\vitral.ico
Add-Type -AssemblyName System.Drawing
$partes = foreach ($n in 256, 64, 48, 32, 24, 16) {
  $b = New-Object Drawing.Bitmap $n, $n; $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.ScaleTransform($n / 256, $n / 256)
  # Una vidriera: cuatro cristales de color dentro de un marco redondeado.
  $p = New-Object Drawing.Drawing2D.GraphicsPath
  $p.AddArc(12, 12, 112, 112, 180, 90); $p.AddArc(132, 12, 112, 112, 270, 90); $p.AddArc(132, 132, 112, 112, 0, 90); $p.AddArc(12, 132, 112, 112, 90, 90); $p.CloseFigure()
  $g.SetClip($p); $c = [Drawing.Point]::new(146, 112)
  $vidrios = @(
    @{ P = @(0,0, 112,0, 146,112, 0,150); A = '#8CF0DC'; B = '#1E9CA8' }, @{ P = @(112,0, 256,0, 256,84, 146,112); A = '#FFD98A'; B = '#F08A4B' },
    @{ P = @(256,84, 256,256, 178,256, 146,112); A = '#F59AB5'; B = '#B4487F' }, @{ P = @(178,256, 0,256, 0,150, 146,112); A = '#7DB8FF'; B = '#3457C8' })
  foreach ($v in $vidrios) {
    $q = for ($k = 0; $k -lt 8; $k += 2) { [Drawing.Point]::new($v.P[$k], $v.P[$k + 1]) }
    $f = New-Object Drawing.Drawing2D.LinearGradientBrush ([Drawing.Point]::new(0, -1)), ([Drawing.Point]::new(256, 257)), ([Drawing.ColorTranslator]::FromHtml($v.A)), ([Drawing.ColorTranslator]::FromHtml($v.B))
    $g.FillPolygon($f, [Drawing.Point[]]$q)
  }
  $plomo = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(255, 22, 34, 48)), 13
  foreach ($e in @(112,-8), @(264,82), @(180,264), @(-8,152)) { $g.DrawLine($plomo, $c, [Drawing.Point]::new($e[0], $e[1])) }
  $g.ResetClip(); $plomo.Width = 16; $g.DrawPath($plomo, $p)
  $lapiz = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(210, 255, 255, 255)), 11; $lapiz.StartCap = $lapiz.EndCap = 'Round'; $g.DrawArc($lapiz, 36, 36, 84, 84, 186, 68)
  $m = New-Object IO.MemoryStream; $b.Save($m, [Drawing.Imaging.ImageFormat]::Png); [pscustomobject]@{ N = $n; D = $m.ToArray() }; $g.Dispose(); $b.Dispose()
}
$s = New-Object IO.MemoryStream; $e = New-Object IO.BinaryWriter $s
$e.Write([uint16]0); $e.Write([uint16]1); $e.Write([uint16]$partes.Count); $pos = 6 + 16 * $partes.Count
foreach ($x in $partes) { $l = [byte]($x.N % 256); $e.Write($l); $e.Write($l); $e.Write([uint16]0); $e.Write([uint16]1); $e.Write([uint16]32); $e.Write([uint32]$x.D.Length); $e.Write([uint32]$pos); $pos += $x.D.Length }
foreach ($x in $partes) { $e.Write([byte[]]$x.D) }
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'src\vitral.ico'), $s.ToArray())
