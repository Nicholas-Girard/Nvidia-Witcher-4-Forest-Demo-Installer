param([Parameter(Mandatory=$true)][string]$Baseline)
$ErrorActionPreference='Stop'
$expected='b149bd48bd82054a524f4477dc434fdd8e9198f25414fb637d9b8ecab2c18917'
if ((Get-FileHash -LiteralPath $Baseline -Algorithm SHA256).Hash -ne $expected) { throw 'Unexpected installer-v1.2.3 SHA-256' }
$assembly=[Reflection.Assembly]::LoadFile((Resolve-Path -LiteralPath $Baseline).Path)
$zip=$assembly.GetManifestResourceStream('demo.zip')
if (!$zip) { throw 'Missing renderer payload' }
$dir=Join-Path $PWD ('payload-'+[guid]::NewGuid())
try {
    $archive=[IO.Compression.ZipArchive]::new($zip,[IO.Compression.ZipArchiveMode]::Read)
    [IO.Compression.ZipFileExtensions]::ExtractToDirectory($archive,$dir)
    if ((Get-Content "$dir\vk\UPSTREAM.txt" -Raw).Trim() -ne '2c1831f8f028f0319bb611658e59bcf6bd31ee90') { throw 'Vulkan revision mismatch' }
    foreach ($file in 'D3D12Core.dll','d3d12SDKLayers.dll') {
        $dll=Get-Item "$dir\dx12\D3D12\$file"
        if ($dll.VersionInfo.FileMinorPart -ne 722) { throw 'Unexpected Agility SDK' }
    }
    & "$PSScriptRoot\build.ps1" -Package $dir
} finally {
    if ($archive) { $archive.Dispose() }
    $zip.Dispose()
    if ((Test-Path -LiteralPath $dir) -and ((Resolve-Path -LiteralPath $dir).Path -eq $dir) -and ((Split-Path $dir) -eq $PWD.Path)) { Remove-Item -LiteralPath $dir -Recurse -Force }
}
