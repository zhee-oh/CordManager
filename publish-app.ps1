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
$exe=Join-Path $Folder 'CordManager.exe'
$version=[Reflection.AssemblyName]::GetAssemblyName($exe).Version.Major
if($version -lt 5){throw 'Increment the assembly major version before publishing'}
$payload=[byte[]]([Text.Encoding]::ASCII.GetBytes('CORDAPP1')+[BitConverter]::GetBytes([int]$version)+[IO.File]::ReadAllBytes($exe))
$sig=$key.SignData($payload,'SHA256')
[IO.File]::WriteAllBytes((Join-Path $Folder 'app.cord'),[byte[]]($sig+$payload))
$key.Dispose()
