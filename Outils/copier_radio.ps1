# Copie les musiques de départ dans le projet. Rien n'est déplacé, renommé ni supprimé dans le dossier d'origine.
# Relancer le script n'ajoute que les nouveaux morceaux. Ensuite, dans Unity : Tunis Noir > Radio > Actualiser les stations.
param(
    [string]$Source = "$env:USERPROFILE\Pictures\background music",
    [string]$Cible = (Join-Path (Split-Path $PSScriptRoot -Parent) 'Assets\Audio\Radio')
)
$ErrorActionPreference = 'Stop'

# Station = ses dossiers d'origine. Chaque dossier garde son nom dans « Musiques » : une station à un seul artiste les alterne.
$stations = [ordered]@{
    'Radio Nuit'     = 'broken hearts 3 (Instrumentals)', 'Luv Is Rage 2 (Instrumentals)'
    'Radio Goulette' = 'Flex Musix (Instrumentals)', 'Jump Out (Instrumentals)', 'Slimedude2003 (Instrumentals)'
    "Radio M$([char]0xE9)dina"   = 'EMOTIONS (Instrumentals)', 'Studio Addict (Instrumentals)'
}
$ajoutes = 0; $deja = 0; $absents = 0
foreach ($station in $stations.Keys) {
    $total = 0
    foreach ($dossier in $stations[$station]) {
        $de = Join-Path $Source $dossier
        $vers = Join-Path $Cible (Join-Path $station (Join-Path 'Musiques' $dossier))
        if (-not (Test-Path -LiteralPath $de)) { Write-Warning "Dossier introuvable : $de"; $absents++; continue }
        [void][IO.Directory]::CreateDirectory($vers)
        foreach ($f in Get-ChildItem -LiteralPath $de -File | Where-Object { $_.Extension -in '.mp3', '.wav', '.ogg' }) {
            $total++
            $la = Join-Path $vers $f.Name
            if ([IO.File]::Exists($la) -and ([IO.FileInfo]$la).Length -eq $f.Length) { $deja++; continue }
            [IO.File]::Copy($f.FullName, $la, $true)
            $ajoutes++
        }
    }
    Write-Output ("{0} : {1} morceaux" -f $station, $total)
}
Write-Output "$ajoutes copies, $deja deja la, $absents dossier(s) introuvable(s)"
