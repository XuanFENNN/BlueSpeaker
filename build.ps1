param([switch]$Test,[switch]$Stage,[switch]$Pack)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    . .\refs.ps1
    foreach ($dir in @('build','dist')) {
        if (-not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir | Out-Null }
    }
    & "$fx\csc.exe" /nologo /out:build\Icon.exe tools\Icon.cs
    if ($LASTEXITCODE) { throw "Icon compiler failed" }
    & .\build\Icon.exe
    if ($LASTEXITCODE) { throw "Icon generation failed" }
    $flags=@("/nologo","/utf8output","/codepage:65001","/platform:x64","/optimize+","/win32manifest:src\app.manifest","/win32icon:build\BlueSpeaker.ico","/resource:src\Main.xaml,Main.xaml","/resource:LICENSE,LICENSE")
    $output = if ($Stage) { "build\BlueSpeaker.exe" } else { "dist\BlueSpeaker.exe" }
    # The same HTML subset renders on GitHub and offline. Embed the images so
    # the single guide file works after extraction without a network connection.
    $page = Get-Content -LiteralPath 'tools\guide-template.html' -Encoding UTF8 -Raw
    $content = Get-Content -LiteralPath 'docs\guide.md' -Encoding UTF8 -Raw
    $content = [regex]::Replace($content, 'src="([a-z0-9-]+\.(png|svg))"', {
        param($match)
        $image = Join-Path $PSScriptRoot ('docs\' + $match.Groups[1].Value)
        $mime = if ($match.Groups[2].Value -eq 'png') { 'image/png' } else { 'image/svg+xml' }
        'src="data:' + $mime + ';base64,' + [Convert]::ToBase64String([IO.File]::ReadAllBytes($image)) + '"'
    })
    if ($content -match '<img[^>]+src="(?!data:)') { throw 'Unresolved guide illustration' }
    $guideName = '连接指南.html'
    $guidePath = Join-Path (Split-Path -Parent $output) $guideName
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot $guidePath),$page.Replace('<!-- GUIDE -->',$content),[Text.UTF8Encoding]::new($false))
    & "$fx\csc.exe" @flags @refs /target:winexe "/out:$output" src\*.cs
    if ($LASTEXITCODE) { throw "Compilation failed" }
    if ($Test) {
        & "$fx\csc.exe" @flags @refs /target:exe /main:Tests /out:build\Tests.exe src\*.cs tools\Tests.cs
        if ($LASTEXITCODE) { throw "Tests compilation failed" }
        & .\build\Tests.exe
        if ($LASTEXITCODE) { throw "Tests failed" }
    }
    if ($Pack) {
        $guide = Get-ChildItem -LiteralPath dist -Filter '*.txt' -File
        if (@($guide).Count -ne 1) { throw "Expected one user guide in dist" }
        Compress-Archive -LiteralPath $output, $guide.FullName, $guidePath, 'LICENSE' -DestinationPath 'BlueSpeaker.zip' -Force
        Get-FileHash -LiteralPath 'BlueSpeaker.zip' -Algorithm SHA256
    }
} finally {
    Pop-Location
}
