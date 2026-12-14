<#
 Usage : .\deploy.ps1 [-Name S2] [-Force] [-GameDir D:\chemin\Megabonk]
 - compile le projet de CE dossier vers out\<Name> (sorties separees par session)
 - copie le dll dans BepInEx\plugins du jeu (remplace l'ancienne version)
 Garde-fou : si un AUTRE objectif a deploye il y a moins de 15 min, le deploiement est refuse
 (sinon on ecrase le dll qu'une autre session est en train de tester). -Force pour passer outre.
 Dossier du jeu : -GameDir, sinon variable MEGABONK_DIR, sinon valeur par defaut. Une seule instance du jeu teste a la fois.
#>
param([string]$Name = "main", [switch]$Force, [string]$GameDir = "")
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
. "$root\common.ps1"
$game = Resolve-GameDir $GameDir
if (-not (Test-Path "$game\BepInEx")) { throw "BepInEx absent de $game : lance .\install.ps1 d'abord." }
$marker = "$game\BepInEx\plugins\.deployed-by.txt"
if ((Test-Path $marker) -and -not $Force) {
    $parts = (Get-Content $marker -Raw).Trim() -split '\|'
    $prev = $parts[0]; $when = [datetime]::Parse($parts[1])
    $age = ((Get-Date) - $when).TotalMinutes
    if ($prev -ne $Name -and $age -lt 15) {
        throw ("Le dll de '$prev' a ete deploye il y a {0:N0} min : il est peut-etre en cours de test. Relance avec -Force si tu veux l'ecraser." -f $age)
    }
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$dotnet = Resolve-Dotnet
$out = Join-Path $root "out\$Name"
& $dotnet build "$root\MegabonkCoop\MegabonkCoop.csproj" -c Release -o $out -v q -p:GameDir=$game
if ($LASTEXITCODE -ne 0) { throw "build en echec" }
New-Item -ItemType Directory -Force "$game\BepInEx\plugins" | Out-Null
Remove-Item "$game\BepInEx\plugins\MegabonkCoop.dll" -ErrorAction SilentlyContinue
Copy-Item "$out\MultiplayerMegabonk.dll" "$game\BepInEx\plugins\" -Force
"$Name|$((Get-Date).ToString('o'))" | Set-Content $marker
Write-Host "OK ($Name) -> $game\BepInEx\plugins\MultiplayerMegabonk.dll"
