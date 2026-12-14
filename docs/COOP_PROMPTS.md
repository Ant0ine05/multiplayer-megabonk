# Prompts prêts à coller — Vague 1

## Avant de lancer (une seule fois, par toi)
```bash
cd "D:/SteamLibrary/steamapps/common/Megabonk/ModDev"
git push -u origin main                          # si pas déjà fait
git worktree add ../ModDev_S1 -b s1
git worktree add ../ModDev_S2 -b s2
git worktree add ../ModDev_S4 -b s4
git worktree add ../ModDev_S7 -b s7
```
Puis ouvre un terminal Claude Code dans chaque dossier (`ModDev_S1`, `ModDev_S2`, `ModDev_S4`, `ModDev_S7`) et colle le prompt correspondant.

**Un seul teste dans le jeu à la fois** (une seule instance du jeu, un seul dll dans `BepInEx/plugins`).

---

## Bloc commun (déjà inclus dans chaque prompt ci-dessous)
```
Projet : mod coop « Multiplayer Mégabonk » pour Megabonk (Unity IL2CPP, BepInEx 6, Harmony).
Dossier du jeu : D:\SteamLibrary\steamapps\common\Megabonk
Lis d'abord : D:\SteamLibrary\steamapps\common\Megabonk\COOP_OBJECTIVES.md (règles §0, contrats §1, ton objectif §2) et MULTIPLAYER_MOD.md.
Ton code est dans ton worktree (dossier courant) : MegabonkCoop/<Dossier>/ uniquement. Ne modifie ni Contracts/ ni Plugin.cs ni les autres dossiers.
Signatures du jeu : D:\SteamLibrary\steamapps\common\Megabonk\ModDev\dump\core.txt (outil InteropDump pour en dumper d'autres).
Build + déploiement : powershell -File deploy.ps1 -Name <objectif> (à la racine de ton worktree).
Si Coop.Active est faux, tes patchs doivent être des no-op.
Git : ne fais JAMAIS git add / commit / push. À la fin, liste les fichiers modifiés et propose un message de commit.
Si un contrat doit changer, arrête-toi et dis-le moi.
Fin de tâche : critères d'acceptation vérifiés, puis 3 à 5 lignes dans le journal de MULTIPLAYER_MOD.md.
```

---

## S1 — Transport réseau  (dossier `ModDev_S1`, code dans `MegabonkCoop/Net/`)
```
[Bloc commun]
Objectif : S1 — Transport réseau. Dossier : MegabonkCoop/Net/.
1) Implémente INetTransport en UDP (loopback/LAN) pour tester sans Steam : hôte + clients, canaux, fiable/non fiable, join/leave.
2) Vérifie où est Steamworks.NET (probablement compilé dans Assembly-CSharp) et s'il est utilisable via l'interop IL2CPP. Implémente ensuite INetTransport via Steam (lobby, invitations d'amis, Steam Networking Messages).
3) Aucune dépendance au gameplay. Ajoute une commande/touche de debug locale pour envoyer un ping entre deux instances.
Acceptation : deux instances échangent un message fiable et un non fiable ; les événements join/leave sont corrects.
```

## S2 — Joueur distant (fantôme)  (dossier `ModDev_S2`, code dans `MegabonkCoop/Players/`)
```
[Bloc commun]
Objectif : S2 — Joueur distant. Dossier : MegabonkCoop/Players/.
Affiche un 2e joueur sans toucher au singleton MyPlayer : instancie le modèle du personnage (ECharacter, PlayerRenderer), interpole position/rotation/animation reçues, nom au-dessus de la tête. Envoie l'état du joueur local à ~20 Hz sur Channels.Players. Implémente IPlayerRegistry et renseigne Coop.Players.
Le fantôme ne doit être ni un MyPlayer ni déclencher ses événements (A_Collided, pickups).
Tant que S1 n'est pas prêt, utilise un faux transport interne à ton dossier pour tester (ex. fantôme qui rejoue ta propre trajectoire).
Acceptation : un fantôme se déplace de façon fluide avec 100 ms de latence simulée.
```

## S4 — Session, lobby, flux de run  (dossier `ModDev_S4`, code dans `MegabonkCoop/Session/`)
```
[Bloc commun]
Objectif : S4 — Session. Dossier : MegabonkCoop/Session/.
Implémente ICoopSession et renseigne Coop.Session. Commandes pour créer/rejoindre une partie ; l'hôte choisit RunConfig et seed et les envoie ; démarrage synchronisé de la run (MapGenerationController.StartNewMap / GenerateMap(seed)) ; passage d'étape ; fin de run (A_GameOver) ; déconnexions.
Teste avec un faux transport interne tant que S1 n'est pas prêt.
Acceptation : deux clients arrivent sur la même map à partir de la même seed (mêmes obstacles, mêmes coffres).
```

## S7 — Sécurité et debug  (dossier `ModDev_S7`, code dans `MegabonkCoop/Safety/` et `MegabonkCoop/Debug/`)
```
[Bloc commun]
Objectif : S7 — Sécurité, saves et outils de debug. Dossiers : MegabonkCoop/Safety/ et MegabonkCoop/Debug/.
a) En mode coop (Coop.Active), bloque l'envoi des scores au leaderboard, les sauvegardes de progression et les succès Steam, pour ne pas corrompre la sauvegarde solo.
b) Overlay de debug (ping, nb d'ennemis, joueurs, octets/s) et commandes de test (/spawn, /seed, /tp).
c) Trouve comment lancer DEUX instances du jeu sur la même machine (Steam n'en autorise qu'une par compte : essaie steam_appid.txt + lancement direct de Megabonk.exe) et documente la procédure.
d) Valide en jeu les hooks de Debug/DebugPatches.cs : [MAP], [RUN], [ENEMY], [PLAYER] dans BepInEx/LogOutput.log.
Acceptation : la sauvegarde solo n'est jamais modifiée en coop ; la procédure à 2 instances est écrite.
```
