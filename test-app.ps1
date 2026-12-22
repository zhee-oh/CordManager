$ErrorActionPreference='Stop'
$r=$PSScriptRoot
$src=Get-Content "$r/Manager.cs" -Raw -Encoding utf8
$test=@"
   if(args.Length==1&&args[0]=="--simulate"){
    var signed=File.ReadAllBytes(Local("app.cord"));
    var bad=(byte[])signed.Clone();bad[bad.Length-1]^=1;
    try{ReadApp(bad);throw new Exception("tamper accepted");}catch(InvalidDataException){}
    StartUpgrade(signed);return;
   }
   if(args.Length==2&&args[0]=="--restored"){File.WriteAllText(Local("rollback.ok"),"ok");return;}
"@
$build=[Reflection.AssemblyName]::GetAssemblyName("$r/CordManager.exe").Version.Major
foreach($fail in $true,$false){
 $dir=New-Item -ItemType Directory "$r/fixture-app-$([guid]::NewGuid().ToString('N'))"
 New-Item -ItemType Directory "$dir\Packages" | Out-Null
 Copy-Item "$r/release.cord" "$dir\Packages"
 Copy-Item "$r/app.cord" $dir
 $code=$src.Replace("$build.0.0.0","$($build-1).0.0.0").Replace('   var form=new Manager();',"$test  var form=new Manager();")
 if($fail){$code=$code.Replace('using(var child=Launch(exe,','if(File.Exists(Local("app.cord")))throw new IOException("test");using(var child=Launch(exe,')}
 Set-Content "$dir\Fixture.cs" $code -Encoding utf8BOM
 $exe="$dir\CordManager.exe"
 & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$exe" /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "$dir\Fixture.cs"
 if($LASTEXITCODE){throw 'Compilation failed'}
 $original=(Get-FileHash $exe).Hash
 $parent=Start-Process -FilePath $exe -ArgumentList '--simulate' -WindowStyle Hidden -PassThru
 if(!$parent.WaitForExit(17000)){throw 'Parent timeout'}
 for($i=0;$i -lt 80;$i++){
  Start-Sleep -Milliseconds 250
  if($fail -and (Test-Path "$dir\rollback.ok")){break}
  if(!$fail -and (Test-Path "$dir\CordManager.previous.exe") -and !(Get-ChildItem "$dir\CordUpgrade-*.cord")){break}
 }
 if($fail){
  if(!(Test-Path "$dir\rollback.ok") -or (Get-FileHash $exe).Hash -ne $original){throw 'Rollback failed'}
  'Failed startup restored previous build'
 }else{
  $child=Get-Process CordManager -ErrorAction SilentlyContinue | Where-Object {$_.Path -eq $exe}
  if(!$child -or (Get-FileHash $exe).Hash -ne (Get-FileHash "$r/CordManager.exe").Hash -or (Get-FileHash "$dir\CordManager.previous.exe").Hash -ne $original){throw 'Update failed'}
  Start-Sleep -Seconds 1
  if(!$child.CloseMainWindow()){throw 'Test window unavailable'}
  'Signature rejection, replacement, backup and startup OK'
 }
}

