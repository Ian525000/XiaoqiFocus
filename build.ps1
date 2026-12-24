param([switch]$Test)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $base = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $compiler = Join-Path $base 'csc.exe'
    $refs = @('WindowsBase','PresentationCore','PresentationFramework') | ForEach-Object { "/r:$base\WPF\$_.dll" }
    $flags = @('/nologo','/codepage:65001','/optimize+','/warnaserror+','/r:System.Xaml.dll') + $refs
    $files = @('/resource:art\Meadow.png,Meadow.png','src\*.cs')
    foreach ($sound in @('focus','meow','bell','back','pair','star','simple')) {
        $files += "/resource:sounds\$sound.wav,$sound.wav"
    }
    $outFile = '小憩专注.exe'
    & $compiler @flags /out:tests\MakeIcon.exe src\Kitty.cs tests\MakeIcon.cs
    if ($LASTEXITCODE -ne 0) { throw 'Icon build error' }
    & .\tests\MakeIcon.exe
    if ($LASTEXITCODE -ne 0) { throw 'Icon creation error' }
    if ($Test) {
        foreach ($suite in @('Engine','Guard','Planner','SnipOutput')) {
            & $compiler @flags "/out:tests\$($suite)Tests.exe" "src\$suite.cs" "tests\$($suite)Tests.cs"
            if ($LASTEXITCODE -ne 0) { throw "Compile error - $suite" }
            & ".\tests\$($suite)Tests.exe"
            if ($LASTEXITCODE -ne 0) { throw "Test failed - $suite" }
        }
        foreach ($suite in @('Schedule','Ui','Hotkey','SnipEditor','DesktopFrame','Startup','Journey','Grid','Sound','Shop')) {
            & $compiler @flags "/main:Xiaoqi.$($suite)Tests" "/out:tests\$($suite)Tests.exe" @files "tests\$($suite)Tests.cs"
            if ($LASTEXITCODE -ne 0) { throw "UI test build error - $suite" }
            & ".\tests\$($suite)Tests.exe"
            if ($LASTEXITCODE -ne 0) { throw "UI tests failed - $suite" }
        }
        & $compiler @flags /main:Xiaoqi.ShellTests /win32icon:art\Kitty.ico /out:tests\ShellTests.exe @files tests\ShellTests.cs
        if ($LASTEXITCODE -ne 0) { throw 'Native window test build error' }
        & $compiler @flags /main:Xiaoqi.DisplayTests /out:tests\DisplayTests.exe @files tests\DisplayTests.cs
        if ($LASTEXITCODE -ne 0) { throw 'Physical desktop test build error' }
    }
    & $compiler @flags /target:winexe /win32icon:art\Kitty.ico "/out:$outFile" @files
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    Get-Item -LiteralPath $outFile | Select-Object FullName,Length,LastWriteTime
}
finally { Pop-Location }
