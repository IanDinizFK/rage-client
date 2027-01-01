# Compila com o C# que ja vem no Windows. -Preview gera uma versao sem pedido de administrador, so para ver a janela.
param([string]$Out = "$PSScriptRoot\RageClient.exe", [switch]$Preview)
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$tmp = Join-Path $env:TEMP "rage-build-$PID"; New-Item -ItemType Directory $tmp | Out-Null
try {
  # Fontes e imagens entram no .exe
  $name = [IO.Path]::GetFileNameWithoutExtension($Out); $res = "$tmp\$name.g.resources"
  $w = New-Object Resources.ResourceWriter $res
  Get-ChildItem "$PSScriptRoot\assets\fonts\*.ttf" | ForEach-Object { $w.AddResource("fonts/" + $_.Name.ToLower(), (New-Object IO.MemoryStream (,[IO.File]::ReadAllBytes($_.FullName))), $true) }
  Get-ChildItem "$PSScriptRoot\assets\*" -Include *.png, *.jpg | ForEach-Object { $w.AddResource($_.Name.ToLower(), (New-Object IO.MemoryStream (,[IO.File]::ReadAllBytes($_.FullName))), $true) }
  $w.Close()
  $png = [IO.File]::ReadAllBytes("$PSScriptRoot\assets\favicon-64.png")
  [IO.File]::WriteAllBytes("$tmp\app.ico", [byte[]](0,0,1,0,1,0,64,64,0,0,1,0,32,0) + [BitConverter]::GetBytes([int]$png.Length) + [BitConverter]::GetBytes(22) + $png)
  $a = '/nologo','/target:winexe','/platform:x64','/optimize','/codepage:65001',"/out:$Out","/lib:$fw\WPF","/win32icon:$tmp\app.ico",
       '/r:PresentationFramework.dll','/r:PresentationCore.dll','/r:WindowsBase.dll','/r:System.Xaml.dll','/r:System.Web.Extensions.dll','/r:System.ServiceProcess.dll','/r:System.Management.dll',
       "/resource:$PSScriptRoot\src\Main.xaml,Main.xaml","/resource:$PSScriptRoot\src\training.json,training.json","/resource:$PSScriptRoot\src\nades.json,nades.json","/resource:$res,$name.g.resources"
  if (-not $Preview) { $a += "/win32manifest:$PSScriptRoot\src\app.manifest" }
  & "$fw\csc.exe" $a (Get-ChildItem "$PSScriptRoot\src\*.cs" | ForEach-Object FullName)
  if ($LASTEXITCODE -ne 0) { exit 1 }
  Write-Output "OK: $Out"
} finally { Remove-Item $tmp -Recurse -Force }
