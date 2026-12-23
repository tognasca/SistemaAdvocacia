param(
 [Parameter(Mandatory)][ValidatePattern('^[a-z][a-z0-9-]{1,40}$')][string]$Office,
 [switch]$Tunnel
)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$file=".env.$Office"
if(!(Test-Path -LiteralPath $file)){throw "Copie .env.example para $file e configure as variáveis."}
$vars=Get-Content -LiteralPath $file
if(!($vars -contains "OFFICE=$Office")){throw "OFFICE precisa corresponder ao escritório."}
if($Tunnel -and !($vars -match '^TUNNEL_TOKEN=.+')){throw "TUNNEL_TOKEN ausente."}
$options=@('compose','--project-name',"adv-$Office",'--env-file',$file,'--profile','backup')
if($Tunnel){$options+=@('--profile','tunnel')}
docker @options config -q
if($LASTEXITCODE){throw 'Configuração inválida.'}
docker @options up -d --build --wait --wait-timeout 180
if($LASTEXITCODE){throw 'Falha na implantação. Confira os logs do projeto.'}
docker @options ps
