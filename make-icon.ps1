Add-Type -AssemblyName System.Drawing

function RectF([double]$x, [double]$y, [double]$w, [double]$h) {
    return [System.Drawing.RectangleF]::new([single]$x, [single]$y, [single]$w, [single]$h)
}
function Col([int]$a, [int]$r, [int]$g, [int]$b) {
    return [System.Drawing.Color]::FromArgb($a, $r, $g, $b)
}

function RoundRect($path, [double]$x, [double]$y, [double]$w, [double]$h, [double]$rt, [double]$rb) {
    $d = [single]2
    $path.AddArc([single]$x, [single]$y, [single]($rt * $d), [single]($rt * $d), [single]180, [single]90)
    $path.AddArc([single]($x + $w - $rt * $d), [single]$y, [single]($rt * $d), [single]($rt * $d), [single]270, [single]90)
    $path.AddArc([single]($x + $w - $rb * $d), [single]($y + $h - $rb * $d), [single]($rb * $d), [single]($rb * $d), [single]0, [single]90)
    $path.AddArc([single]$x, [single]($y + $h - $rb * $d), [single]($rb * $d), [single]($rb * $d), [single]90, [single]90)
    $path.CloseFigure()
}

function New-CrewmateIcon([int]$s) {
    if ($s -lt 1 -or $s -gt 256) { throw 'Icon size must be between 1 and 256 pixels.' }
    $bmp = $null
    $g = $null
    $sh = $null
    $outline = $null
    $red = $null
    $darkred = $null
    $p = $null
    $vb = $null
    $vpen = $null
    $shine = $null
    $completed = $false
    try {
        $bmp = [System.Drawing.Bitmap]::new($s, $s, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.Clear([System.Drawing.Color]::Transparent)
        $k = $s / 256.0

        $sh = [System.Drawing.SolidBrush]::new((Col 70 0 0 0))
        $g.FillEllipse($sh, (RectF (30 * $k) (206 * $k) (196 * $k) (24 * $k)))
        $sh.Dispose(); $sh = $null

        $penW = [single][Math]::Max(1.0, 2.4 * $k)
        $outline = [System.Drawing.Pen]::new((Col 255 122 10 10), $penW)
        $red = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
            (RectF (40 * $k) (36 * $k) (176 * $k) (180 * $k)),
            (Col 255 236 63 63), (Col 255 161 12 12), [single]45)
        $darkred = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
            (RectF (10 * $k) (40 * $k) (80 * $k) (120 * $k)),
            (Col 255 217 32 32), (Col 255 150 11 11), [single]45)

        $p = [System.Drawing.Drawing2D.GraphicsPath]::new()
        RoundRect $p (66 * $k) (150 * $k) (42 * $k) (62 * $k) (17 * $k) (15 * $k)
        RoundRect $p (130 * $k) (150 * $k) (42 * $k) (62 * $k) (17 * $k) (15 * $k)
        $g.FillPath($darkred, $p)
        $g.DrawPath($outline, $p)
        $p.Dispose(); $p = $null

        $p = [System.Drawing.Drawing2D.GraphicsPath]::new()
        RoundRect $p (24 * $k) (74 * $k) (76 * $k) (96 * $k) (24 * $k) (24 * $k)
        $g.FillPath($darkred, $p)
        $g.DrawPath($outline, $p)
        $p.Dispose(); $p = $null

        $p = [System.Drawing.Drawing2D.GraphicsPath]::new()
        RoundRect $p (60 * $k) (36 * $k) (140 * $k) (178 * $k) (62 * $k) (32 * $k)
        $g.FillPath($red, $p)
        $g.DrawPath($outline, $p)
        $p.Dispose(); $p = $null

        $p = [System.Drawing.Drawing2D.GraphicsPath]::new()
        RoundRect $p (92 * $k) (58 * $k) (92 * $k) (62 * $k) (31 * $k) (31 * $k)
        $vb = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
            (RectF (92 * $k) (58 * $k) (92 * $k) (62 * $k)),
            (Col 255 221 246 254), (Col 255 108 182 220), [single]45)
        $vpen = [System.Drawing.Pen]::new((Col 255 78 147 177), $penW)
        $g.FillPath($vb, $p)
        $g.DrawPath($vpen, $p)
        $vpen.Dispose(); $vpen = $null
        $vb.Dispose(); $vb = $null
        $p.Dispose(); $p = $null

        $shine = [System.Drawing.SolidBrush]::new((Col 190 255 255 255))
        $g.FillEllipse($shine, (RectF (106 * $k) (68 * $k) (16 * $k) (38 * $k)))
        $shine.Dispose(); $shine = $null

        $red.Dispose(); $red = $null
        $darkred.Dispose(); $darkred = $null
        $outline.Dispose(); $outline = $null
        $g.Dispose(); $g = $null
        $completed = $true
        return $bmp
    }
    finally {
        if ($null -ne $shine) { $shine.Dispose() }
        if ($null -ne $vpen) { $vpen.Dispose() }
        if ($null -ne $vb) { $vb.Dispose() }
        if ($null -ne $p) { $p.Dispose() }
        if ($null -ne $red) { $red.Dispose() }
        if ($null -ne $darkred) { $darkred.Dispose() }
        if ($null -ne $outline) { $outline.Dispose() }
        if ($null -ne $sh) { $sh.Dispose() }
        if ($null -ne $g) { $g.Dispose() }
        if (-not $completed -and $null -ne $bmp) { $bmp.Dispose() }
    }
}

function New-Ico([string]$out) {
    if ([string]::IsNullOrWhiteSpace($out)) { throw 'Output path is empty.' }
    $sizes = 16, 32, 48, 64, 128, 256
    $blobs = @()
    foreach ($s in $sizes) {
        $bmp = $null
        $ms2 = $null
        try {
            $bmp = New-CrewmateIcon $s
            $ms2 = [System.IO.MemoryStream]::new()
            $bmp.Save($ms2, [System.Drawing.Imaging.ImageFormat]::Png)
            $bytes = $ms2.ToArray()
            $blobs += , @($bytes, $s)
        }
        finally {
            if ($null -ne $ms2) { $ms2.Dispose() }
            if ($null -ne $bmp) { $bmp.Dispose() }
        }
    }

    $ms = $null
    $bw = $null
    $iconBytes = $null
    try {
        $ms = [System.IO.MemoryStream]::new()
        $bw = [System.IO.BinaryWriter]::new($ms)
        $bw.Write([uint16]0)
        $bw.Write([uint16]1)
        $bw.Write([uint16]$blobs.Count)
        $offset = 6 + 16 * $blobs.Count
        foreach ($e in $blobs) {
            $sz = [int]$e[1]
            $bsize = $e[0].Length
            if ($sz -ge 256) { $bw.Write([byte]0); $bw.Write([byte]0) } else { $bw.Write([byte]$sz); $bw.Write([byte]$sz) }
            $bw.Write([byte]0); $bw.Write([byte]0)
            $bw.Write([uint16]1); $bw.Write([uint16]32)
            $bw.Write([uint32]$bsize); $bw.Write([uint32]$offset)
            $offset += $bsize
        }
        foreach ($e in $blobs) { $bw.Write($e[0]) }
        $bw.Flush()
        $iconBytes = $ms.ToArray()
    }
    finally {
        if ($null -ne $bw) { $bw.Dispose() }
        if ($null -ne $ms) { $ms.Dispose() }
    }

    $parent = [System.IO.Path]::GetDirectoryName([System.IO.Path]::GetFullPath($out))
    if (-not [string]::IsNullOrEmpty($parent)) { New-Item -ItemType Directory -Force -Path $parent | Out-Null }
    [System.IO.File]::WriteAllBytes($out, $iconBytes)
    Write-Output ("icon saved: " + (Get-Item -LiteralPath $out).Length + " bytes")
}

New-Ico (Join-Path $PSScriptRoot 'amongus.ico')
