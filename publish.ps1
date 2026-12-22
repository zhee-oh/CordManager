param([string]$Folder=$PSScriptRoot)
$ErrorActionPreference="Stop"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$p=New-Object System.Security.Cryptography.CspParameters(24)
$p.KeyContainerName="CordStudioReleaseV1"
$p.Flags=[Security.Cryptography.CspProviderFlags]::UseNonExportableKey
$key=[Security.Cryptography.RSACryptoServiceProvider]::new(3072,$p)
$public=$key.ToXmlString($false)
$pubPath=Join-Path $PSScriptRoot "public.xml"
if(Test-Path $pubPath){if((Get-Content $pubPath -Raw).Trim() -ne $public){throw "Wrong signing key"}}else{Set-Content $pubPath $public -Encoding ascii}
$buf=[IO.MemoryStream]::new()
$z=[IO.Compression.ZipArchive]::new($buf,[IO.Compression.ZipArchiveMode]::Create,$true)
foreach($name in 'catalog.txt','mods.zip'){
 [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z,(Join-Path $Folder $name),$name,[IO.Compression.CompressionLevel]::NoCompression)
}
$z.Dispose()
$raw=$buf.ToArray()
$sig=$key.SignData($raw,'SHA256')
[IO.File]::WriteAllBytes((Join-Path $Folder 'release.cord'),[byte[]]($sig+$raw))
$key.Dispose()
