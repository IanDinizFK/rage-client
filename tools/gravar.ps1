# Compila e roda o gravador de granadas. Os videos ficam fora do projeto, em Documentos\rage-client-videos.
param([string]$Escolha)
$out = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'rage-client-videos'; New-Item -ItemType Directory -Force $out | Out-Null
$exe = Join-Path $out 'Gravador.exe'; $nades = Join-Path $PSScriptRoot '..\src\nades.json'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize /nowarn:0649 /platform:x64 /codepage:65001 /r:System.Web.Extensions.dll "/out:$exe" "$PSScriptRoot\Gravador.cs"
if ($LASTEXITCODE -ne 0) { Write-Host 'Nao compilou.'; return }
if (-not $Escolha) {
  Write-Host "`nGRAVADOR DE GRANADAS`n"
  Write-Host '1  Teste: acha o tempo certo do jumpthrow em 2 smokes da janela da Mirage (uns 4 minutos)'
  Write-Host '2  Um mapa inteiro'
  Write-Host '3  Todas as granadas (algumas horas; continua de onde parou)'
  Write-Host "`nFeche o CS2 antes. Durante a gravacao, nao mexa no mouse nem no teclado. F10 para.`n"
  $Escolha = Read-Host 'Escolha 1, 2 ou 3'
}
switch ($Escolha) {
  '1' { & $exe $nades $out 8bca 907b }
  '2' { $m = Read-Host 'Mapa (mirage, inferno, dust2, nuke, ancient, anubis, overpass, train, vertigo)'; & $exe $nades $out ('de_' + $m.Trim().ToLower().Replace('de_','')) }
  '3' { & $exe $nades $out }
  default { Write-Host 'Nada escolhido.' }
}
