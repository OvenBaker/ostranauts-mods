node narrow.cjs
Add-Type -AssemblyName System.Drawing
$b=[Drawing.Bitmap]::new("$PWD/panel-strip-base.png")
$g=[Drawing.Graphics]::FromImage($b)
$g.TextRenderingHint='AntiAliasGridFit'
$format=[Drawing.StringFormat]::new()
$format.Alignment='Center'
$format.LineAlignment='Center'
function Write-Legend($label,$x,$y,$size,$ink='D2CFC6'){
$font=[Drawing.Font]::new('Arial',[single]$size,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
$brush=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml("#$ink"))
$g.DrawString($label,$font,$brush,[Drawing.PointF]::new($x,$y),$format)
$font.Dispose()
$brush.Dispose()
}
Write-Legend EMGY 32 33 13
Write-Legend WIRE 32 92 13
Write-Legend X 32 120 13
Write-Legend PWR 17 166 12
0..5 | ForEach-Object {Write-Legend ([string]'BORPGW'[$_]) 10 (213+42*$_) 13}
$g.Dispose()
$b.Save("$PWD/panel-strip.png",[Drawing.Imaging.ImageFormat]::Png)
$big=[Drawing.Bitmap]::new(192,1419)
$g=[Drawing.Graphics]::FromImage($big)
$g.InterpolationMode='NearestNeighbor'
$g.PixelOffsetMode='Half'
$g.DrawImage($b,0,0,192,1419)
$g.Dispose()
$big.Save("$PWD/panel-strip-3x.png",[Drawing.Imaging.ImageFormat]::Png)
$big.Dispose()
$b.Dispose()


