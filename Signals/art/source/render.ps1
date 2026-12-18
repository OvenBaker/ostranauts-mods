node sprites.cjs
Add-Type -AssemblyName System.Drawing
$b=[Drawing.Bitmap]::new("$PWD/panel-base.png")
$g=[Drawing.Graphics]::FromImage($b)
$g.TextRenderingHint='AntiAliasGridFit'
$format=[Drawing.StringFormat]::new()
$format.Alignment='Center'
$format.LineAlignment='Center'
function Write-Legend($label,$x,$y,$size,$ink='544F47'){
$font=[Drawing.Font]::new('Arial Narrow',[single]$size,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
$brush=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml("#$ink"))
$g.DrawString($label,$font,$brush,[Drawing.PointF]::new($x,$y),$format)
$font.Dispose()
$brush.Dispose()
}
Write-Legend LIGHT 119 66 16
Write-Legend EMGY 119 146 15
Write-Legend WIRE 89 244 12 D5D1C8
Write-Legend X 149 244 12 D5D1C8
Write-Legend PWR 50 354 12
0..5 | ForEach-Object {Write-Legend ([string]'BORPGW'[$_]) (78+22*$_) 354 12}
$g.Dispose()
$b.Save("$PWD/panel.png",[Drawing.Imaging.ImageFormat]::Png)
$big=[Drawing.Bitmap]::new(714,1419)
$g=[Drawing.Graphics]::FromImage($big)
$g.InterpolationMode='NearestNeighbor'
$g.PixelOffsetMode='Half'
$g.DrawImage($b,0,0,714,1419)
$g.Dispose()
$big.Save("$PWD/panel-3x.png",[Drawing.Imaging.ImageFormat]::Png)
$big.Dispose()
$b.Dispose()
