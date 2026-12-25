Add-Type -AssemblyName System.Drawing

function New-IconBitmap([int]$s) {
  $bmp = New-Object System.Drawing.Bitmap($s, $s, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.SmoothingMode = 'AntiAlias'
  $g.InterpolationMode = 'HighQualityBicubic'
  $g.Clear([System.Drawing.Color]::Transparent)

  $pad = [Math]::Max(1, [int]($s * 0.055))
  $r = [int]($s * 0.235)
  $w = $s - 2*$pad
  $rect = New-Object System.Drawing.Rectangle($pad, $pad, $w, $w)

  $path = New-Object System.Drawing.Drawing2D.GraphicsPath
  $d = $r * 2
  $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
  $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
  $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
  $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
  $path.CloseFigure()

  $c1 = [System.Drawing.Color]::FromArgb(255, 124, 148, 255)
  $c2 = [System.Drawing.Color]::FromArgb(255, 88,  74, 219)
  $br = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, $c1, $c2, 55.0)
  $g.FillPath($br, $path)

  # ince ust isik
  $gl = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, [System.Drawing.Color]::FromArgb(70,255,255,255), [System.Drawing.Color]::FromArgb(0,255,255,255), 90.0)
  $g.FillPath($gl, $path)

  # check mark
  $pw = [Math]::Max(1.6, $s * 0.105)
  $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, $pw)
  $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
  $p1 = New-Object System.Drawing.PointF(($s*0.305), ($s*0.515))
  $p2 = New-Object System.Drawing.PointF(($s*0.442), ($s*0.652))
  $p3 = New-Object System.Drawing.PointF(($s*0.705), ($s*0.372))
  $g.DrawLines($pen, @($p1,$p2,$p3))

  $g.Dispose(); $br.Dispose(); $gl.Dispose(); $pen.Dispose(); $path.Dispose()
  return $bmp
}

$sizes = @(16,20,24,32,48,64,128,256)
$pngs = @()
foreach ($s in $sizes) {
  $b = New-IconBitmap $s
  $ms = New-Object System.IO.MemoryStream
  $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
  $pngs += ,@($s, $ms.ToArray())
  $b.Dispose(); $ms.Dispose()
}

$out = New-Object System.IO.MemoryStream
$bw  = New-Object System.IO.BinaryWriter($out)
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$pngs.Count)
$offset = 6 + 16 * $pngs.Count
foreach ($p in $pngs) {
  $s = [int]$p[0]; $data = [byte[]]$p[1]
  $bw.Write([byte]($(if ($s -ge 256) {0} else {$s})))
  $bw.Write([byte]($(if ($s -ge 256) {0} else {$s})))
  $bw.Write([byte]0); $bw.Write([byte]0)
  $bw.Write([UInt16]1); $bw.Write([UInt16]32)
  $bw.Write([UInt32]$data.Length); $bw.Write([UInt32]$offset)
  $offset += $data.Length
}
foreach ($p in $pngs) { $bw.Write([byte[]]$p[1]) }
$bw.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $PSScriptRoot '../src/GorevAsistani/app.ico'), $out.ToArray())
$bw.Dispose(); $out.Dispose()
Write-Host "app.ico olusturuldu."
