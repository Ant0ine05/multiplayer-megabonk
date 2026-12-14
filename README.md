# Multiplayer Mégabonk

Mod **coop** pour **Megabonk** (version **1.0.69**) : joue à plusieurs au lieu de jouer seul.

> ⚠️ Version de développement. Le mod est utilisable à deux, mais certaines parties du jeu ne sont pas encore partagées (voir « Où en est le mod »).

## Où en est le mod
**Ça fonctionne**
- Un bouton **Multijoueur** dans le menu principal : héberger une partie ou en rejoindre une.
- Un salon qui montre les joueurs, leur personnage, leur ping et qui est **prêt**.
- Chaque joueur choisit **son** personnage ; l'hôte choisit la map, la difficulté et les défis.
- Les deux joueurs jouent sur la **même map**, se voient, et affrontent les **mêmes ennemis** (qui apparaissent autour de chacun).
- **Ta sauvegarde est protégée** : en partie coop, ta progression, tes scores et tes succès ne sont pas modifiés.

**Pas encore là**
- Coffres, sanctuaires et objets au sol ne sont pas partagés.
- XP et or : pas encore gérés à plusieurs.
- Le jeu **se fige** chez l'hôte (et les ennemis de l'autre avec) quand il choisit une amélioration.
- Pas de mort ni de mode spectateur à plusieurs.
- Le mode **Steam** (lobby et invitations d'amis) n'a pas encore été testé avec deux comptes : le mode **Local** (adresse IP) est celui qui est validé.

## Installation
Pré-requis : Windows, Megabonk installé via Steam, Steam ouvert.

1. **Installe BepInEx** (le chargeur de mods) :
   télécharge [BepInEx 6.0.0-be.793 IL2CPP win-x64](https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip) et dézippe son contenu **à côté de `Megabonk.exe`** (dans `…\steamapps\common\Megabonk`).
2. **Lance le jeu une fois, puis ferme-le.** Compte 1 à 3 minutes : l'écran peut rester noir, c'est normal.
3. **Ajoute le mod** : dézippe `MultiplayerMegabonk-<version>.zip` dans le même dossier (il ajoute `BepInEx\plugins\MultiplayerMegabonk.dll`).
4. **Lance le jeu.** C'est installé.

**Tous les joueurs doivent avoir exactement la même version du mod** (et du jeu, 1.0.69).

## Jouer à plusieurs
1. Dans le menu principal, clique sur **Multijoueur**.
2. **L'hôte** choisit le mode puis clique sur **Héberger** :
   - **Local** : les autres tapent l'adresse de l'hôte (`adresse:27777`). Pour jouer à distance, l'hôte doit rendre le **port 27777 (UDP)** joignable (redirection de port sur la box), ou vous utilisez un réseau privé virtuel (Tailscale, ZeroTier…) et l'hôte donne son adresse virtuelle.
   - **Steam** (non validé) : l'hôte clique sur **Inviter** ou donne le **numéro de lobby**.
3. **Les autres** choisissent le même mode, saisissent l'adresse (ou le numéro de lobby, bouton **Coller**) et cliquent sur **Rejoindre**.
4. **L'hôte** clique sur **Choisir ma partie** : personnage, map, difficulté, puis **Prêt**.
5. **Les autres** cliquent sur **Choisir mon personnage**, choisissent le leur, puis **Prêt**. Tu reviens au salon, qui indique qui est prêt.
6. La partie démarre quand **tout le monde est prêt** (l'hôte part sans les retardataires après 60 secondes). Tu peux cliquer sur **Annuler mon prêt** pour changer de personnage.

Si le bouton Multijoueur ne s'affiche pas, la touche **Page préc.** ouvre un salon de secours.

## Désinstallation
Supprime `BepInEx\plugins\MultiplayerMegabonk.dll` pour désactiver le mod.
Pour tout retirer : supprime aussi `BepInEx`, `dotnet`, `winhttp.dll`, `doorstop_config.ini` et `changelog.txt` du dossier du jeu.
Aucun fichier d'origine du jeu n'est modifié.

## À savoir
- Le mod est fait pour la version **1.0.69** : après une mise à jour du jeu, il peut ne plus fonctionner.
- Un problème ? Regarde `BepInEx\LogOutput.log` : il doit contenir `[PATCH] N classes patchees, 0 en echec`.
- Si tu ne peux pas te connecter à ton ami : vérifie que vous avez la même version, que le port 27777 est joignable côté hôte, et regarde le message d'erreur affiché dans le salon.

## Documentation
- [Installation détaillée (joueur et développeur)](docs/INSTALLATION.md)
- [Développement : structure, scripts, tests](docs/DEVELOPPEMENT.md)
- [Coordination : rôles, règles, état du projet](docs/COORDINATION.md)
- [Suivi du projet](docs/MULTIPLAYER_MOD.md)
