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

---

# Vague 2 (ajoutée le 2026-12-14)

## Avant de lancer (par toi)
```bash
cd "D:/SteamLibrary/steamapps/common/Megabonk/ModDev"
git worktree add ../ModDev_S3  -b s3
git worktree add ../ModDev_S8b -b s8b
```
Ouvre un terminal Claude Code dans chaque dossier. Rappel : **tu** fais commit/push ; aucune session ne déploie (je déploie `main` après ton « fusionné »). Un seul test en jeu à la fois.

Ce qui existe déjà et que ces sessions doivent utiliser : `Coop.Net` (INetControl : Host/Join/Leave, LastError, LobbyId, InviteFriends, ArmSteam, PingMs), `Coop.Session` (ICoopSession : Active, IsHost, Players, WaitingForReady, ReadyTimeLeft), `Coop.Players` (IPlayerRegistry : TryGetNearest), `Channels.Enemies = 2`.

## S3 — Ennemis, hôte autoritaire  (dossier `ModDev_S3`, code dans `MegabonkCoop/Enemies/`)
```
[Bloc commun]
Objectif : S3 — Ennemis (§2 S3 de COOP_OBJECTIVES.md). Dossier : MegabonkCoop/Enemies/ uniquement (EnemiesModule existe déjà, vide).
État actuel mesuré en test à 2 instances : chaque jeu simule SES ennemis (hôte 1 spawn, client 51). Le but : l'hôte simule tout, les clients affichent.

Modèle :
- Hôte : le jeu tourne normalement (spawns, IA, dégâts). Ciblage : un ennemi vise le joueur le plus proche parmi l'hôte (MyPlayer.Instance) et les fantômes (Coop.Players.TryGetNearest). Diffuse à 10-15 Hz sur Channels.Enemies (non fiable) des snapshots compressés : id, type, position quantifiée, rotation/yaw, hp, flags. Envoie en fiable les événements rares : apparition (id, type, EEnemyFlag), mort.
- Client : désactive le spawn et l'IA locale (patch EnemyManager.SpawnEnemy / Update, comportement des ennemis) quand Coop.IsClient ; crée les ennemis d'après les messages de l'hôte (via le vrai SpawnEnemy du jeu pour garder modèle, animation et effets), les déplace par interpolation entre deux snapshots, les supprime à la mort reçue.
- Dégâts : un client qui touche un ennemi envoie un message fiable « dégât (id, montant) » à l'hôte ; l'hôte applique. L'ennemi visé par un client n'applique JAMAIS de dégâts à un client côté client : les dégâts subis par un joueur viennent de l'hôte (message « tu es touché »). Si cela déborde sur S6, fais le minimum (ennemis visibles et qui meurent) et note le reste dans le journal.
- Les stades de boss et les spawns scriptés (shady guy, boss d'étape) : liste-les, traite d'abord les ennemis normaux.

Contraintes :
- Coop.Active faux => tous les patchs sont des no-op (solo intact, vérifie-le).
- Cible : 300+ ennemis, <= 30 Ko/s par client (quantification, delta, tri par distance au joueur, plafond par paquet).
- Pas d'AddComponent<T>() générique, pas de méthode stripée (try/catch autour de tout ce qui vient du jeu). Dumpe les signatures utiles avec l'outil InteropDump (dotnet InteropDump.dll <interopDir> <out> EnemyManager Enemy ...).
- Testable sans le jeu : un faux transport avec perte et latence (comme dans Session/FakeTransport) ; ajoute une commande de debug (Inser) pour afficher compteurs envoyés/reçus, octets/s, ennemis vivants hôte/client.
- Ne modifie ni Contracts/ ni Plugin.cs. Si un contrat manque (ex. IEnemyRegistry pour S6), arrête-toi et propose-le.
Critères : à 2 instances, mêmes ennemis aux mêmes endroits des deux côtés (à l'interpolation près), mort synchronisée, pas d'ennemi en double, solo inchangé, débit mesuré.
Fin : liste des fichiers modifiés, message de commit proposé, 3 à 5 lignes dans MULTIPLAYER_MOD.md (racine du jeu). Pas de git add/commit/push, pas de déploiement.
```

## S8b — Interface native dans le menu du jeu  (dossier `ModDev_S8b`, code dans `MegabonkCoop/Lobby/`)
```
[Bloc commun]
Objectif : S8b — remplacer le salon IMGUI (Lobby/, touche PageUp, jugé moche) par une interface NATIVE intégrée au menu du jeu : bouton « Multijoueur » dans le menu principal et un onglet salon au même style que le jeu. L'IMGUI actuel RESTE comme repli (si l'UI native échoue, log + on garde l'IMGUI).
Dossier : MegabonkCoop/Lobby/ (tu peux ajouter un sous-dossier Lobby/Native/). Ne touche pas à Session/, Net/, Contracts/. Lis les contrats (INetControl, ICoopSession) : l'interface ne passe QUE par eux, comme l'IMGUI existant (LobbyView).

Ce que le jeu offre (dump déjà fait dans ModDev/dump/ui.txt) :
- MainMenu : champs btnPlay (MyButton), btnShop, btnQuests, btnUnlocks, tabMenu, tabCharacters, tabMaps, tabShop, settings, credits..., currentTab ; méthodes GoToMenu(), SetWindow(GameObject), RefreshButtons(), AnimateNewButtons.
- MyButton / MyButtonNormal (hover, couleur, son), MapSelectionUi, UiManager. Bibliothèques présentes : UnityEngine.UI, Unity.TextMeshPro, UnityEngine.UIModule.

Méthode, dans cet ordre, en t'arrêtant à chaque étape pour que je teste :
1) EXPLORATION. Ajoute (dans Lobby/, activé par une touche configurable et seulement si DebugState/MEGABONK_COOP_DEBUG) un dump de la hiérarchie du menu principal vers un fichier (BepInEx/ui_dump.txt) : GameObject, chemin, composants, RectTransform (ancres, taille), texte/police/couleur des TextMeshProUGUI, sprites. Je lance le jeu et te donne le fichier ; tu en déduis quoi cloner (bouton modèle, fond de fenêtre modèle, police).
2) BOUTON. Au chargement du menu principal (patch de MainMenu.Start ou équivalent, protégé), clone un bouton existant (Object.Instantiate), renomme-le « Multijoueur », place-le dans la même liste/colonne, branche son clic. Il doit avoir le style, le survol et le son des autres. Gère la navigation manette/clavier si le jeu la gère déjà (hérite du clone).
3) ONGLET. Clone une fenêtre existante (comme tabShop ou settings) en onglet « Multijoueur » ouvert via SetWindow ; le bouton Retour du jeu doit revenir au menu. Contenu en composants natifs : statut, boutons Héberger / Rejoindre / Inviter / Quitter, liste des joueurs (nom, personnage, prêt), décompte d'attente, ping, dernière erreur lisible (LastError), numéro de lobby Steam (LobbyId) copiable, rappel « choisis map et tier dans le menu du jeu ». Pour la saisie ip:port : cherche un champ de saisie existant à cloner (TMP_InputField) ; sinon boutons +/- ou collage (Ctrl+V) comme le LobbyInput actuel.
4) Si l'étape 2 ou 3 est impossible proprement, reste sur l'IMGUI et explique pourquoi (limite IL2CPP, composant stripé...).

Contraintes IL2CPP : pas de AddComponent<T>() générique (AddComponent(Il2CppType.Of<T>())), pas de GUI.TextField, try/catch autour de tout appel au jeu, rien ne doit planter le menu : en cas d'échec log [LOBBY] clair et désactive seulement l'UI native. Solo intact : le bouton Multijoueur ne doit rien changer tant qu'on ne l'utilise pas (aucun patch actif hors menu). Ne casse ni les écrans de sélection de personnage/map ni le flux « prêt » de S4.
Noms des objets : utilise des chemins/noms stables et tolère leur absence (une mise à jour du jeu peut les changer).
Fin : liste des fichiers modifiés, message de commit proposé, 3 à 5 lignes dans MULTIPLAYER_MOD.md. Pas de git add/commit/push, pas de déploiement.
```
