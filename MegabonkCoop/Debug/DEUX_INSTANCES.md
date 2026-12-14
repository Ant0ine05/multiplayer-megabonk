# Lancer deux instances de Megabonk sur la même machine

Vérifié le 14/12/2026, jeu v1.0.69 : les deux instances démarrent, initialisent Steam et chargent le mod.

## Préparation (une seule fois)

Créer `steam_appid.txt` dans le dossier du jeu, contenant `3405340` (sans retour à la ligne).
Le fichier permet de lancer `Megabonk.exe` directement, sans relance par Steam.

```powershell
Set-Content "D:\SteamLibrary\steamapps\common\Megabonk\steam_appid.txt" "3405340" -Encoding ascii -NoNewline
```

## À chaque test

Steam doit être ouvert. **Fermer toute instance lancée par Steam.**

```powershell
$game = "D:\SteamLibrary\steamapps\common\Megabonk"
$env:MEGABONK_COOP_NOSAVE = "1"   # aucune save, aucun score, aucun succès
$env:MEGABONK_COOP_DEBUG  = "1"   # overlay et logs dès le lancement (sinon F5)
Start-Process "$game\Megabonk.exe" -WorkingDirectory $game
Start-Sleep -Seconds 30
Start-Process "$game\Megabonk.exe" -WorkingDirectory $game
```

Les variables restent posées dans ce terminal : le fermer, ou les vider, avant de relancer le jeu en solo depuis lui.

## Pièges

- **Toujours mettre `MEGABONK_COOP_NOSAVE=1`.** Les deux instances partagent
  `%USERPROFILE%\AppData\LocalLow\Ved\Megabonk\Saves`. Sans la variable, la dernière fermée écrase la
  progression de l'autre (observé lors du test du 14/12).
- Les réglages (`config.json`) restent partagés et enregistrés par les deux.
- Logs : première instance dans `BepInEx\LogOutput.log`, seconde dans `BepInEx\LogOutput.1.log`.
- Mode fenêtré : le choisir dans les options du jeu. Les arguments `-screen-width` / `-screen-height`
  peuvent modifier la résolution enregistrée.
- Même compte Steam des deux côtés : même SteamID, donc **pas de test du réseau Steam** (lobby,
  Networking Messages). Utiliser le transport UDP en loopback.

## Touches de debug

| Touche | Effet |
|---|---|
| F5 | mode debug (overlay + logs `[MAP]` `[RUN]` `[ENEMY]` `[PLAYER]`) |
| Inser | console : `/spawn <ennemi> [n]`, `/seed [n\|off]`, `/tp <x y z>`, `/tp up [h]`, `/help` |
| Origine | simule la coop : saves bloquées jusqu'au redémarrage |

Inser et Origine ne répondent qu'en mode debug ou en coop. F1-F4 (session) et F6-F11 (réseau) sont pris par les autres objectifs.
