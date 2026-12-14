# Développement

## Contenu du dépôt
| Chemin | Rôle |
|---|---|
| `MegabonkCoop/` | le mod (C#) : `Contracts/` (interfaces figées), `Net/`, `Players/`, `Session/`, `Debug/`, `Safety/`, `Enemies/`, `World/`, `Progression/`, `Plugin.cs` |
| `InteropDump/` | outil qui dumpe les signatures du jeu → `dump/` |
| `dump/` | signatures des classes du jeu (`core.txt`, `_types.txt`) |
| `docs/` | documentation et suivi du projet |
| `install.ps1` | installe BepInEx et les fichiers utiles (+ SDK .NET en option) |
| `deploy.ps1` | compile et copie le dll dans `BepInEx/plugins` du jeu (garde-fou : refuse d'écraser le dll d'un autre objectif déployé il y a moins de 15 min, `-Force` pour passer outre) |
| `test2.ps1` | lance deux instances (hôte + client UDP) et résume les logs |
| `package.ps1` | crée `dist/MultiplayerMegabonk-<version>.zip` |
| `common.ps1` | fonctions communes (dossier du jeu, SDK .NET) |

## Tester à deux sur une seule machine
```powershell
.\test2.ps1          # hôte + client en UDP, sauvegarde/scores/succès bloqués
.\test2.ps1 -Logs    # résumé des logs
.\test2.ps1 -Stop    # ferme les deux instances
```
Détails et pièges : `MegabonkCoop/Debug/DEUX_INSTANCES.md`. Toujours `MEGABONK_COOP_NOSAVE=1` (le script le fait) : sinon les instances écrasent la sauvegarde.

## Touches et variables
- **F1–F4** session (S4) · **F5** overlay de debug · **Inser** console (`/spawn`, `/seed`, `/tp`, `/help`) · **F6–F11** réseau (S1).
- Variables : `MEGABONK_COOP_NOSAVE=1` (bloque saves/scores/succès), `MEGABONK_COOP_DEBUG=1` (overlay et logs), `MEGABONK_NET=host|join` (démarrage réseau automatique).

## Architecture
- Un objectif = un dossier = une session Claude Code (voir `COOP_OBJECTIVES.md`). Les modules ne communiquent que par `Contracts/` (`INetTransport`, `INetControl`, `ICoopSession`, `IPlayerRegistry`, `Coop`).
- Si `Coop.Active` est faux, tous les patchs doivent être des no-op : le jeu reste 100 % solo.
- Git : un worktree par objectif (`git worktree add ../ModDev_S2 -b s2`). Commits et pushs faits par l'utilisateur uniquement.
- Les logs des modules sont préfixés : `[NET]`, `[GHOST]`, `[SESSION]`, `[SAFETY]`, `[DEBUG]`, `[PATCH]`.
