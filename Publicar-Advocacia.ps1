# PowerShell 5.1+ on the Windows host running the existing Cloudflared service.
[CmdletBinding()]
param([switch]$Check)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$domain='advocacia.ademartognasca.com.br'
$origin='http://127.0.0.1:5280'
$envFile=Join-Path $PSScriptRoot '.env.aurora'
$utf8=[Text.UTF8Encoding]::new($false,$true)

function Add-OfficeIngress([string]$Yaml) {
  $headers=[regex]::Matches($Yaml,'(?m)^ingress:[ \t]*(?:#.*)?\r?$')
  if($headers.Count -ne 1){throw 'Esperado um bloco ingress no YAML.'}
  $pattern='(?im)^[ \t]*-[ \t]+hostname:[ \t]*["'']?'+[regex]::Escape($domain)+'["'']?[ \t]*(?:#.*)?\r?$'
  $found=[regex]::Matches($Yaml,$pattern)
  if($found.Count -gt 1){throw 'Hostname duplicado. Nada alterado.'}
  if($found.Count -eq 1){
    $entry=$Yaml.Substring($found[0].Index) -split '\r?\n[ \t]*-[ \t]+',2
    if($entry[0] -notmatch '(?im)^[ \t]+service:[ \t]*["'']?http://(?:127\.0\.0\.1|localhost):5280/?["'']?[ \t]*(?:#.*)?\r?$'){throw 'Esse dominio ja possui outra origem. Nada alterado.'}
    return $Yaml
  }
  if($Yaml.IndexOf($domain,[StringComparison]::OrdinalIgnoreCase) -ge 0){throw 'Referencia existente ao dominio. Confira a configuracao.'}
  $tail=$Yaml.Substring($headers[0].Index+$headers[0].Length)
  $first=[regex]::Match($tail,'(?m)^( *)- +(hostname|service|path):')
  if(!$first.Success){throw 'Formato de ingress desconhecido.'}
  $indent=$first.Groups[1].Value
  $nl=if($Yaml.Contains([Environment]::NewLine)){[Environment]::NewLine}else{[char]10}
  $rule=$indent+'- hostname: '+$domain+$nl+$indent+'  service: '+$origin+$nl
  return $Yaml.Insert($headers[0].Index+$headers[0].Length+$first.Index,$rule)
}

function New-OfficeSecret {
  $rng=[Security.Cryptography.RandomNumberGenerator]::Create()
  try{$bytes=New-Object byte[] 32;$rng.GetBytes($bytes);return [BitConverter]::ToString($bytes).Replace('-','')}finally{$rng.Dispose()}
}

function Confirm-Office([string]$Url){
  try{
    $health=Invoke-WebRequest -UseBasicParsing -Uri "$Url/health" -TimeoutSec 8 -MaximumRedirection 0
    $state=Invoke-RestMethod -Uri "$Url/state" -TimeoutSec 8 -MaximumRedirection 0
    return ($health.StatusCode -eq 200 -and $state.demo -eq $false -and $null -eq $state.user -and $state.staff -eq $false -and $null -ne $state.rows)
  }catch{return $false}
}

if($Check){
  $sample="tunnel: sample"+[Environment]::NewLine+"ingress:"+[Environment]::NewLine+"  - hostname: example.org"+[Environment]::NewLine+"    service: http://localhost:9000"+[Environment]::NewLine+"  - service: http_status:404"
  $updated=Add-OfficeIngress $sample
  if($updated -notmatch [regex]::Escape($domain) -or (Add-OfficeIngress $updated) -cne $updated -or !$updated.EndsWith($sample.Substring($sample.IndexOf('  - hostname:')))){throw 'Falha no teste de preservacao'}
  $conflict=$false
  try{Add-OfficeIngress ($updated.Replace(':5280',':8888'))|Out-Null}catch{$conflict=$true}
  if(!$conflict){throw 'Falha no teste de conflito'}
  Write-Host 'OK: preservacao, repeticao e conflito da rota'
  exit 0
}

if(!([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Abra o PowerShell como administrador.'}
docker info --format '{{.ServerVersion}}'
if($LASTEXITCODE){throw 'Abra Docker Desktop e aguarde o engine Linux.'}
$svc=Get-CimInstance Win32_Service -Filter "Name='Cloudflared'"
if(!$svc -or $svc.State -ne 'Running' -or $svc.PathName -match '--token'){throw 'Esperado Cloudflared ativo com configuracao local.'}
$exeMatch=[regex]::Match($svc.PathName,'(?i)^"?(.+?cloudflared\.exe)"?(?:\s|$)')
if(!$exeMatch.Success){throw 'Executavel cloudflared nao identificado.'}
$cf=$exeMatch.Groups[1].Value
$folder=Join-Path $env:SystemRoot 'System32\config\systemprofile\.cloudflared'
$config=Join-Path $folder 'config.yml'
if($svc.PathName -match '--config(?:=|\s+)(?:"([^"]+)"|(\S+))'){
  $config=($Matches[1]+$Matches[2])
  $folder=Split-Path -Parent $config
}
$source=[IO.File]::ReadAllText($config,$utf8)
$next=Add-OfficeIngress $source
if($source -notmatch '(?m)^tunnel:\s*["'']?([a-zA-Z0-9_-]+)["'']?[ \t]*(?:#.*)?\r?$'){throw 'Tunel nao identificado.'}
$tunnel=$Matches[1]
$cert=Join-Path $HOME '.cloudflared\cert.pem'
if(!(Test-Path -LiteralPath $cert)){$cert=Join-Path $folder 'cert.pem'}
if(!(Test-Path -LiteralPath $cert)){throw 'Certificado de acesso ao DNS ausente. Use cloudflared tunnel login na conta do dominio.'}
$tag=[guid]::NewGuid().ToString('N')
$candidate=Join-Path $folder "advocacia-$tag.yml"
$backup=Join-Path $folder "config-before-advocacia-$tag.bak"
try{
  [IO.File]::WriteAllText($candidate,$next,$utf8)
  & $cf tunnel --config $candidate ingress validate
  if($LASTEXITCODE){throw 'Ingress invalido. Configuracao original preservada.'}
  if(!(Test-Path -LiteralPath $envFile)){
    $lines=@('OFFICE=aurora','WEB_PORT=5280',('PG_PASSWORD='+(New-OfficeSecret)),('ADMIN_PASSWORD='+(New-OfficeSecret)),('MP_BACK_URL=https://'+$domain))
    $stream=[IO.File]::Open($envFile,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
    try{$raw=$utf8.GetBytes(($lines -join [Environment]::NewLine));$stream.Write($raw,0,$raw.Length)}finally{$stream.Dispose()}
  }
  if(!(Select-String -LiteralPath $envFile -Pattern '^WEB_PORT=5280$' -Quiet)){throw 'Porta configurada diferente da 5280.'}
  foreach($name in 'WEB_PORT','OFFICE','ADMIN_PASSWORD','PG_PASSWORD'){
    if(Test-Path "Env:$name"){throw "Remova a variavel de sessao $name para evitar sobrescrever o arquivo local."}
  }
  & (Join-Path $PSScriptRoot 'deploy.ps1') -Office aurora
  if(!(Confirm-Office $origin)){throw 'Aplicacao local indisponivel ou fora do modo de producao. Cloudflare preservado.'}
  if([IO.File]::ReadAllText($config,$utf8) -cne $source){throw 'O YAML mudou durante o deploy. Execute novamente.'}
  & $cf tunnel --origincert $cert route dns $tunnel $domain
  if($LASTEXITCODE){throw 'DNS nao confirmado. Nenhum registro existente foi sobrescrito.'}
  if([IO.File]::ReadAllText($config,$utf8) -cne $source){throw 'YAML alterado. Confira o DNS e execute novamente.'}
  if($next -cne $source){
    [IO.File]::Replace($candidate,$config,$backup)
    Write-Host "Backup: $backup"
    try{
      Restart-Service -Name Cloudflared -ErrorAction Stop
      (Get-Service Cloudflared).WaitForStatus('Running',[TimeSpan]::FromSeconds(45))
      Start-Sleep -Seconds 4
      if((Get-Service Cloudflared).Status -ne 'Running'){throw 'Servico parou apos a reinicializacao.'}
    }catch{
      [IO.File]::Copy($backup,$config,$true)
      Restart-Service Cloudflared
      throw 'Configuracao antiga restaurada. Verifique o DNS criado.'
    }
  }
  foreach($attempt in 1..15){
    if(Confirm-Office "https://$domain"){
      Write-Host "Publicado e verificado: https://$domain" -ForegroundColor Green
      Write-Host "Usuario admin. Senha armazenada somente em $envFile"
      return
    }
    Start-Sleep -Seconds 4
  }
  throw 'Docker local respondeu. HTTPS ainda nao confirmado. Verifique o DNS, o tunel e as politicas Cloudflare.'
}finally{if(Test-Path -LiteralPath $candidate){Remove-Item -LiteralPath $candidate}}
