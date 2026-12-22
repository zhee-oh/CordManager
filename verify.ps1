$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 $dir=New-Item -ItemType Directory -Path ("tests-"+[Guid]::NewGuid().ToString("N"))
 Copy-Item Packages $dir -Recurse

 Copy-Item Test.cs $dir
 (Get-Content Manager.cs -Raw -Encoding UTF8).Replace('static Pack current;','internal static Pack current;').Replace('if(Process.GetProcessesByName("r5apex").Length>0)','if(!root.StartsWith(Path.Combine(Environment.CurrentDirectory,"fixture-")))') | Set-Content "$dir\Fixture.cs" -Encoding UTF8
 Set-Location $dir
 & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /main:Test /out:Test.exe /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll Fixture.cs Test.cs
 if($LASTEXITCODE){throw 'Compilation failed'}
 & .\Test.exe
 if($LASTEXITCODE){throw 'Tests failed'}
} finally {Pop-Location}


