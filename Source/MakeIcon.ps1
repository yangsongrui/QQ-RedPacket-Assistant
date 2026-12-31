$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$bitmap=[Drawing.Bitmap]::new(64,64)
$gfx=[Drawing.Graphics]::FromImage($bitmap)
$gfx.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
$gfx.Clear([Drawing.Color]::Transparent)
$c=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(204,60,43))
$l=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(243,86,56))
$g=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(255,220,141))
$r=[Drawing.Drawing2D.GraphicsPath]::new()
$r.AddArc(6,3,16,16,180,90);$r.AddArc(42,3,16,16,270,90);$r.AddArc(42,45,16,16,0,90);$r.AddArc(6,45,16,16,90,90);$r.CloseFigure()
$gfx.FillPath($c,$r)
$p=[Drawing.Drawing2D.GraphicsPath]::new()
$p.AddArc(6,3,16,16,180,90);$p.AddArc(42,3,16,16,270,90);$p.AddLine(58,11,58,20);$p.AddBezier(58,20,48,38,16,38,6,20);$p.CloseFigure()
$gfx.FillPath($l,$p)
$gfx.FillEllipse($g,20,21,24,24)
$pen=[Drawing.Pen]::new($c.Color,3.3);$pen.StartCap=$pen.EndCap=[Drawing.Drawing2D.LineCap]::Round
$gfx.DrawLine($pen,26,33,30,37);$gfx.DrawLine($pen,30,37,38,29)
$gfx.Dispose()
$encoded=[IO.MemoryStream]::new()
$bitmap.Save($encoded,[Drawing.Imaging.ImageFormat]::Png)
$writer=[IO.BinaryWriter]::new([IO.File]::Open((Join-Path $PSScriptRoot 'App.ico'),[IO.FileMode]::Create))
$writer.Write([byte[]](0,0,1,0,1,0,64,64,0,0,1,0,32,0))
$writer.Write([int]$encoded.Length);$writer.Write([int]22);$writer.Write($encoded.ToArray());$writer.Dispose()
foreach($x in @($p,$r,$pen,$g,$c,$l,$bitmap,$encoded)){$x.Dispose()}
