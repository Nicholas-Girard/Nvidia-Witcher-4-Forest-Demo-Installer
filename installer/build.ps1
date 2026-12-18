param([string]$Package = 'dist')
$ErrorActionPreference = 'Stop'
if (!(Test-Path "$Package\dx12\dx12_forest_ray_tracing.exe") -or !(Test-Path "$Package\vk\vk_forest_ray_tracing.exe")) { throw 'Missing packaged demo' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = Join-Path $PWD ("demo-" + [guid]::NewGuid() + ".zip")
try {
    [IO.Compression.ZipFile]::CreateFromDirectory((Resolve-Path $Package).Path,$zip)
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/resource:$zip,demo.zip" /out:Forest.exe "$PSScriptRoot\Forest.cs"
    if ($LASTEXITCODE) { throw 'Compilation failed' }
    $test = Start-Process -FilePath "$PWD\Forest.exe" -ArgumentList '--self-test' -WindowStyle Hidden -Wait -PassThru
    if ($test.ExitCode) { throw "Self-test failed $($test.ExitCode)" }
    Write-Output 'Package self-test passed'
} finally { if (Test-Path $zip) { Remove-Item -LiteralPath $zip } }

