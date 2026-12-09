Add-Type -AssemblyName System.Drawing
$dest = Join-Path $PSScriptRoot '../Assets/_Can Em All/Art/UI/SpriteSheets'
[IO.Directory]::CreateDirectory($dest) | Out-Null
$bmp = New-Object Drawing.Bitmap 2048,2048
$g = [Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'
$g.Clear([Drawing.Color]::Transparent)
$cream = '#F0F1EE'; $navy = '#242037'; $green = '#804BC2'; $gold = '#16C3BE'; $teal = '#25DBCE'
$entries = [Collections.Generic.List[object]]::new()
function Brush($hex) { [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($hex)) }
function Poly($points,$color) { $g.FillPolygon((Brush $color),[Drawing.PointF[]]($points | ForEach-Object { [Drawing.PointF]::new($_[0],$_[1]) })) }
function Rect($x,$y,$w,$h,$color) { $g.FillRectangle((Brush $color),[single]$x,[single]$y,[single]$w,[single]$h) }
function Line($x,$y,$xx,$yy,$color,$width=5) { $g.DrawLine([Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml($color),$width),[single]$x,[single]$y,[single]$xx,[single]$yy) }
function Entry($name,$x,$y,$w,$h,$border=0) { $entries.Add(@{name=$name;x=$x;y=$y;width=$w;height=$h;border=$border}) }
function Plate($name,$x,$y,$w,$h,$fill,$border=22) {
 Poly @(@(($x+12),($y+7)),@(($x+$w-8),($y+7)),@(($x+$w),($y+$h-16)),@(($x+$w-12),($y+$h)),@(($x),($y+$h)),@(($x),($y+20))) $navy
 Poly @(@(($x+12),($y)),@(($x+$w-14),($y)),@(($x+$w-3),($y+12)),@(($x+$w-12),($y+$h-9)),@(($x),($y+$h-9)),@(($x),($y+13))) $fill
 Line ($x+16) ($y+6) ($x+$w-24) ($y+6) '#F8FAFF' 2
 for($i=0;$i -lt 4;$i++){ $xx=$x+$w-48+$i*9; Line $xx ($y+$h-23) ($xx-4) ($y+$h-14) '#8B80A3' 3 }
 Entry $name $x $y $w $h $border
}
Plate 'ButtonCream' 16 16 480 112 $cream
Plate 'ButtonGold' 512 16 480 112 $gold
Plate 'PanelCream' 1008 16 480 280 $cream 24
Plate 'HudFrame' 16 152 480 96 $cream
Poly @(@(39,167),@(477,167),@(470,225),@(33,225)) $navy
Plate 'ButtonTeal' 512 152 480 112 $teal
Plate 'CardDark' 16 280 480 280 $green 24
Plate 'ButtonDark' 512 288 480 112 $navy
Plate 'BarFrame' 512 424 480 64 $cream 18
Rect 530 434 438 36 $navy
Rect 512 516 480 28 $teal
for($i=0;$i -lt 30;$i++){ $x=518+$i*16; Line $x 517 ($x-9) 543 '#008F93' 3 }
Entry 'BarFill' 512 516 480 28
# A single angled sidebar sprite, with subtle can silhouettes and a turquoise edge.
Poly @(@(1008,320),@(1496,320),@(1344,1320),@(1008,1320)) $gold
Poly @(@(1008,326),@(1484,326),@(1332,1320),@(1008,1320)) $green
for($row=0;$row -lt 10;$row++) { for($col=0;$col -lt 4;$col++) {
 $x=1024+$col*93; $y=350+$row*91
 if($x -gt (1460-($y-320)*.15)) {continue}
 $g.DrawRectangle([Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml('#905ED0'),3),$x,$y,28,38)
 Line ($x-2) $y ($x+30) $y '#905ED0' 3
 Line ($x-2) ($y+38) ($x+30) ($y+38) '#905ED0' 3
}}
Entry 'MenuSidebar' 1008 320 488 1000
# Circular controls and joystick rings.
foreach($spec in @(@('ActionRing',16,600,$cream),@('ActionTeal',176,600,$teal),@('JoystickBase',336,600,'#66607D'),@('JoystickKnob',496,600,$cream))) {
 $n,$x,$y,$c=$spec; $g.FillEllipse((Brush $navy),$x,$y,140,140); $g.FillEllipse((Brush $c),($x+4),($y+4),132,132); $g.FillEllipse((Brush $green),($x+10),($y+10),120,120); Entry $n $x $y 140 140
}
$g.FillEllipse((Brush $teal),518,622,96,96)
Rect 680 600 32 32 '#FFFFFF'; Entry 'White' 680 600 32 32
# Crisp editable-style icons, all stored in this one sheet.
$names=@('Play','Gear','Can','Gift','Back','Close','Pause','Bolt','Sun','Check','Sound','Music','Hand','Jump','Bat','Rotate')
for($i=0;$i -lt $names.Count;$i++) {
 $x=16+($i%8)*120; $y=800+[math]::Floor($i/8)*120; $cx=$x+48; $cy=$y+48; $c=$cream
 switch($names[$i]) {
 'Play' { Poly @(@(($x+25),($y+15)),@(($x+79),($y+48)),@(($x+25),($y+81))) $c }
 'Gear' { for($j=0;$j -lt 8;$j++){ $a=$j*[math]::PI/4; Line ($cx+25*[math]::Cos($a)) ($cy+25*[math]::Sin($a)) ($cx+40*[math]::Cos($a)) ($cy+40*[math]::Sin($a)) $c 15 }; $g.DrawEllipse([Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml($c),13),($x+21),($y+21),54,54) }
 'Can' { Rect ($x+24) ($y+18) 48 63 $c; Rect ($x+29) ($y+28) 38 44 $green; Line ($x+20) ($y+18) ($x+76) ($y+18) $gold 7; Line ($x+20) ($y+81) ($x+76) ($y+81) $gold 7; Poly @(@(($x+46),($y+33)),@(($x+35),($y+53)),@(($x+48),($y+53)),@(($x+42),($y+69)),@(($x+64),($y+45)),@(($x+51),($y+45))) $gold }
 'Gift' { Rect ($x+17) ($y+43) 62 40 $c; Rect ($x+12) ($y+29) 72 16 $gold; Rect ($x+43) ($y+29) 12 54 $gold; $g.DrawEllipse([Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml($c),6),($x+26),($y+10),22,19); $g.DrawEllipse([Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml($c),6),($x+48),($y+10),22,19) }
 'Back' { Poly @(@(($x+15),($y+48)),@(($x+47),($y+17)),@(($x+47),($y+36)),@(($x+82),($y+36)),@(($x+82),($y+60)),@(($x+47),($y+60)),@(($x+47),($y+79))) $c }
 'Close' { Line ($x+24) ($y+24) ($x+72) ($y+72) $c 12; Line ($x+72) ($y+24) ($x+24) ($y+72) $c 12 }
 'Pause' { Rect ($x+24) ($y+20) 16 58 $c; Rect ($x+57) ($y+20) 16 58 $c }
 'Bolt' { Poly @(@(($x+51),($y+8)),@(($x+21),($y+53)),@(($x+44),($y+53)),@(($x+35),($y+88)),@(($x+78),($y+36)),@(($x+53),($y+36))) $c }
 'Sun' { $g.FillEllipse((Brush $gold),($x+25),($y+25),46,46); for($j=0;$j -lt 10;$j++){ $a=$j*[math]::PI/5; Line ($cx+31*[math]::Cos($a)) ($cy+31*[math]::Sin($a)) ($cx+43*[math]::Cos($a)) ($cy+43*[math]::Sin($a)) $gold 6 } }
 'Check' { Line ($x+18) ($y+46) ($x+39) ($y+68) $c 12; Line ($x+39) ($y+68) ($x+80) ($y+24) $c 12 }
 'Sound' { Poly @(@(($x+18),($y+36)),@(($x+32),($y+36)),@(($x+52),($y+18)),@(($x+52),($y+78)),@(($x+32),($y+60)),@(($x+18),($y+60))) $c; $g.DrawArc([Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml($c),6),($x+35),($y+18),45,60,-65,130) }
 'Music' { Line ($x+36) ($y+20) ($x+36) ($y+70) $c 8; Line ($x+75) ($y+13) ($x+75) ($y+63) $c 8; Line ($x+36) ($y+20) ($x+75) ($y+13) $c 10; $g.FillEllipse((Brush $c),($x+17),($y+62),24,17); $g.FillEllipse((Brush $c),($x+56),($y+55),24,17) }
 'Hand' { Rect ($x+27) ($y+38) 45 39 $c; for($j=0;$j -lt 4;$j++){ Rect ($x+27+$j*12) ($y+17+$j*3) 9 33 $c }; Line ($x+29) ($y+65) ($x+14) ($y+44) $c 12 }
 'Jump' { Poly @(@(($x+48),($y+14)),@(($x+80),($y+46)),@(($x+60),($y+46)),@(($x+60),($y+80)),@(($x+36),($y+80)),@(($x+36),($y+46)),@(($x+16),($y+46))) $c }
 'Bat' { Line ($x+23) ($y+77) ($x+48) ($y+49) $c 9; Line ($x+48) ($y+49) ($x+75) ($y+17) $c 22 }
 'Rotate' { $g.DrawArc([Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml($c),8),($x+20),($y+20),56,56,40,280); Poly @(@(($x+78),($y+16)),@(($x+80),($y+46)),@(($x+53),($y+33))) $c }
 }
 Entry ('Icon'+$names[$i]) $x $y 96 96
}
# Matching settings switches, kept in the same sheet as the other UI controls.
foreach($state in @('On','Off')) {
 $x=16; if($state -eq 'Off'){$x=240}; $y=1100; $fill=$teal; if($state -eq 'Off'){$fill='#9174B2'}
 $g.FillEllipse((Brush $navy),$x,$y,64,64); Rect ($x+32) $y 116 64 $navy; $g.FillEllipse((Brush $navy),($x+116),$y,64,64)
 $g.FillEllipse((Brush $fill),($x+4),($y+4),56,56); Rect ($x+32) ($y+4) 116 56 $fill; $g.FillEllipse((Brush $fill),($x+120),($y+4),56,56)
 $knob=$x+8; if($state -eq 'On'){$knob=$x+124}; $g.FillEllipse((Brush $cream),$knob,($y+8),48,48)
 Entry ('Toggle'+$state) $x $y 180 64
}
$bmp.Save((Join-Path $dest 'FactoryUI.png'),[Drawing.Imaging.ImageFormat]::Png)
$entries | ConvertTo-Json | Set-Content (Join-Path $dest 'FactoryUI.slices.json')
$g.Dispose(); $bmp.Dispose()
Write-Output ('Saved '+$entries.Count+' sprites to '+$dest)



