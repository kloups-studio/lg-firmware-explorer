param([Parameter(Mandatory=$true)][string]$Destination)
$ErrorActionPreference = 'Stop'
$demoRoot = Join-Path ([IO.Path]::GetFullPath($Destination)) '00.00.00-DEMONSTRATION'
if (Test-Path -LiteralPath $demoRoot) { throw 'La démonstration existe déjà. Choisissez un nouveau dossier.' }
New-Item -ItemType Directory -Path $demoRoot | Out-Null

function Add-U16BE([IO.BinaryWriter]$Writer, [int]$Value) {
    $Writer.Write([byte](($Value -shr 8) -band 255)); $Writer.Write([byte]($Value -band 255))
}
function Add-U32BE([IO.BinaryWriter]$Writer, [int]$Value) {
    foreach ($shift in @(24,16,8,0)) { $Writer.Write([byte](($Value -shr $shift) -band 255)) }
}

$blobs = [Collections.Generic.List[byte[]]]::new()
$palette = @(0x1084,0x1CE7,0x7FFF,0x272E,0x3BF4,0x219B,0x463D,0x7E68,0x67C9)
for ($tile = 0; $tile -lt 12; $tile++) {
    $width = 128; $height = 88
    $indices = [Collections.Generic.List[byte]]::new()
    for ($y=0; $y -lt $height; $y++) {
        for ($x=0; $x -lt $width; $x++) {
            $dx=$x-64; $dy=$y-44; $color=0
            if ($x -gt 7 -and $x -lt 120 -and $y -gt 7 -and $y -lt 80) { $color=1 }
            $kind=$tile%6; $ink=3+($tile%6)
            $inside = switch ($kind) {
                0 { ($dx*$dx+$dy*$dy) -lt 900 }
                1 { [Math]::Abs($dx) -lt 37 -and [Math]::Abs($dy) -lt 22 }
                2 { $dy -gt -29 -and $dy -lt 28 -and [Math]::Abs($dx) -lt ($dy+30)*0.65 }
                3 { [Math]::Abs($dy-[Math]::Sin($x/11.0)*16) -lt 5 -and $x -gt 22 -and $x -lt 106 }
                4 { [Math]::Abs($dx) -lt 35 -and [Math]::Abs($dy) -lt 25 -and (([int][Math]::Floor($x/10)+[int][Math]::Floor($y/10))%2 -eq 0) }
                5 { ([Math]::Abs($dx) -lt 7 -and [Math]::Abs($dy) -lt 28) -or ([Math]::Abs($dy) -lt 7 -and [Math]::Abs($dx) -lt 35) }
            }
            if ($inside) { $color=$ink }
            if ($tile -ge 6 -and $y -gt 73 -and $y -lt 78 -and $x -gt 20 -and $x -lt 108) { $color=2 }
            $indices.Add([byte]$color)
        }
    }
    $buffer=[IO.MemoryStream]::new(); $writer=[IO.BinaryWriter]::new($buffer)
    $writer.Write([Text.Encoding]::ASCII.GetBytes('16'))
    Add-U16BE $writer $width; Add-U16BE $writer $height; Add-U16BE $writer $palette.Count
    foreach ($value in $palette) { Add-U16BE $writer $value }
    Add-U32BE $writer ($width*$height)
    for ($pixel=0; $pixel -lt $indices.Count;) {
        $count=1
        while ($count -lt 63 -and $pixel+$count -lt $indices.Count -and $indices[$pixel+$count] -eq $indices[$pixel]) { $count++ }
        $writer.Write([byte]$count); $writer.Write([byte]$indices[$pixel]); $pixel+=$count
    }
    $writer.Flush(); $blobs.Add($buffer.ToArray()); $writer.Dispose(); $buffer.Dispose()
}
$header=[Text.Encoding]::ASCII.GetBytes("IDB_VERSION=1.1`nIDB_NUM_IMG=$($blobs.Count)`nIDB_HDR_ENDMARK`n")
$offset=$header.Length+16*$blobs.Count
$database=[IO.MemoryStream]::new(); $writer=[IO.BinaryWriter]::new($database); $writer.Write($header)
foreach ($blob in $blobs) { $writer.Write([uint32]0); $writer.Write([uint32]0); $writer.Write([uint32]$blob.Length); $writer.Write([uint32]$offset); $offset+=$blob.Length }
foreach ($blob in $blobs) { $writer.Write($blob) }
$writer.Flush(); [IO.File]::WriteAllBytes((Join-Path $demoRoot 'DEMO_ORIGINALE.lr'),$database.ToArray()); $writer.Dispose(); $database.Dispose()

$names=@('Demo_DrawPanel','Demo_ReadInput','Demo_ExportReport','/demo/ui/panel.c')
$pool=[IO.MemoryStream]::new(); $poolWriter=[IO.BinaryWriter]::new($pool); $poolWriter.Write([uint32]0)
$nameOffsets=@()
foreach ($name in $names) { $nameOffsets+=[uint32]$pool.Position; $poolWriter.Write([Text.Encoding]::ASCII.GetBytes($name)); $poolWriter.Write([byte]0) }
$poolWriter.Flush(); $nameBytes=$pool.ToArray(); $size=12*$names.Count+4+$nameBytes.Length
$symbols=[IO.MemoryStream]::new(); $writer=[IO.BinaryWriter]::new($symbols)
$writer.Write([Convert]::ToUInt32('B12791EE',16)); $writer.Write([uint32]0); $writer.Write([uint32]$size); $writer.Write([uint32]$names.Count); $writer.Write([uint32]($size-12*$names.Count))
for ($i=0; $i -lt $names.Count; $i++) { $writer.Write([uint32](4096+$i*256)); $writer.Write([uint32](4096+$i*256+128)); $writer.Write([uint32]$nameOffsets[$i]) }
$writer.Write([uint32]0); $writer.Write($nameBytes); $writer.Flush()
[IO.File]::WriteAllBytes((Join-Path $demoRoot 'DEMO.sym'),$symbols.ToArray())
$writer.Dispose(); $symbols.Dispose(); $poolWriter.Dispose(); $pool.Dispose()
[IO.File]::WriteAllText((Join-Path $demoRoot 'DEMONSTRATION.txt'),"DONNEES SYNTHETIQUES. Formes originales et adresses inventees pour LG Firmware Explorer. Aucun firmware, code, logo ou image LG. Ne pas utiliser pour une TV.")
Write-Output $demoRoot
