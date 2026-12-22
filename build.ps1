$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 $compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
 & $compiler /nologo /target:winexe /out:CordManager.exe /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll Manager.cs
 if($LASTEXITCODE){throw 'Compilation failed'}
} finally {Pop-Location}
