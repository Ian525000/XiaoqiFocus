# Build and test from this checkout. Do not publish to a remote service.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
& (Join-Path $PSScriptRoot 'build.ps1') -Test
$files = @('小憩专注.exe','01-新手指引.png','先读我.txt','使用说明.md','LICENSE.txt','NOTICE.md')
$version = (Get-Item -LiteralPath (Join-Path $PSScriptRoot $files[0])).VersionInfo.ProductVersion
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Missing release version.' }
$dest = Join-Path $PSScriptRoot 'dist'
$null = New-Item -ItemType Directory -Path $dest -Force
$filename = 'XiaoqiFocus-Windows.zip'
$zipPath = Join-Path $dest $filename
$temp = Join-Path $dest ([guid]::NewGuid().ToString('N') + '.tmp')
$utf8 = [Text.UTF8Encoding]::new($false)
$inputs = @{}
try {
    # .NET Framework checks the shared Encoding.UTF8 instance to set ZIP flag 11.
    # A fresh no-BOM encoder can leave Chinese entry names marked as legacy ANSI.
    $zip = [IO.Compression.ZipFile]::Open($temp,'Create',[Text.Encoding]::UTF8)
    try {
        foreach ($file in $files) {
            # Package the handout rendered by this build, without any user data.
            $relative = if ($file -eq '01-新手指引.png') { 'tests\WindowsGuide.png' } else { $file }
            $source = Get-Item -LiteralPath (Join-Path $PSScriptRoot $relative) -Force
            if (!$source.Length -or $source.PSIsContainer -or ($source.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
                throw "Expected a nonempty local file for $file"
            }
            $inputs[$file] = (Get-FileHash -Algorithm SHA256 -LiteralPath $source.FullName).Hash
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $zip, $source.FullName, "XiaoqiFocus/$file", [IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $zip.Dispose() }
    $zip = [IO.Compression.ZipFile]::OpenRead($temp)
    try {
        if ($zip.Entries.Count -ne $files.Count) { throw 'Wrong file count.' }
        foreach ($file in $files) {
            $entry = $zip.GetEntry("XiaoqiFocus/$file")
            if (!$entry) { throw "Missing $file" }
            $stream = $entry.Open()
            try { $hash = (Get-FileHash -Algorithm SHA256 -InputStream $stream).Hash }
            finally { $stream.Dispose() }
            if ($hash -ne $inputs[$file]) { throw "Hash mismatch for $file" }
        }
    } finally { $zip.Dispose() }
    $digest = (Get-FileHash -Algorithm SHA256 -LiteralPath $temp).Hash.ToLowerInvariant()
    Move-Item -LiteralPath $temp -Destination $zipPath -Force
    [IO.File]::WriteAllText((Join-Path $dest 'SHA256SUMS.txt'), "$digest  $filename" + [Environment]::NewLine, $utf8)
    Write-Output "v$version  $zipPath  $digest"
} finally {
    if (Test-Path -LiteralPath $temp -PathType Leaf) { Remove-Item -LiteralPath $temp }
}
