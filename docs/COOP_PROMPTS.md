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

---

## Vague 2 (suite) — à lancer APRÈS la fusion de S3 dans main

```bash
cd "D:/SteamLibrary/steamapps/common/Megabonk/ModDev"
git worktree add ../ModDev_S5 -b s5
git worktree add ../ModDev_S6 -b s6
```
Décisions de conception (2026-12-14) : **XP et or individuels** ; **pas d'arrêt du temps en coop** ; butin d'un coffre = à celui qui l'ouvre. Chaque session écrit « à déployer (Sx) » ; le coordinateur déploie (un seul dll à la fois).

## S5 — Monde : coffres, sanctuaires, interactables  (dossier `ModDev_S5`, code dans `MegabonkCoop/World/`)
```
[Bloc commun]
Objectif : S5 — Monde (§2 S5 de COOP_OBJECTIVES.md). Dossier : MegabonkCoop/World/ uniquement (WorldModule existe, vide).
Acquis : même seed => mêmes 155 interactables des deux côtés (empreinte vérifiée par S4). S3 synchronise les ennemis (Enemies/, ne le modifie pas).
Ce qui doit être synchronisé : les CHANGEMENTS D'ÉTAT, pas les objets.
- Identifiant stable d'un interactable : indice dans l'ordre déterministe de génération (ou hash de position) identique des deux côtés ; vérifie-le avec les logs de S4 (MapSync) et note ta méthode.
- Quand un joueur utilise un coffre / sanctuaire / autel / portail / « shady guy » : il envoie (fiable, Channels.World) « interactable id utilisé par joueur p » ; l'hôte arbitre (le premier arrivé gagne) et diffuse ; les autres machines retirent ou désactivent l'objet. Les objets à usages multiples (sanctuaire qui se recharge) : suis leur état.
- Butin : décidé que CELUI QUI OUVRE reçoit le contenu, tiré LOCALEMENT chez lui (aucune synchro du contenu, donc pas de désynchronisation du hasard). Le coût payé est local. Les autres voient juste le coffre disparaître/s'ouvrir.
- Pickups au sol (hors drops d'ennemis, qui sont traités par S6) : même principe, premier arrivé.
- Fin d'étape / portail / boss d'étape : liste ce que le jeu fait, traite le passage d'étape SI S4 ne l'a pas fait ; sinon note-le dans le journal.
Contraintes : Coop.Active faux => patchs no-op ; installe les patchs seulement quand le rôle est connu (comme S3 : pas de patch sur méthodes par image en solo) ; pas de génériques stripés ; try/catch ; faux transport pour tester sans le jeu ; touche/commande de debug pour lister les interactables et leur état.
Ne modifie ni Contracts/ ni Plugin.cs ni les autres dossiers ; si un contrat manque (ex. exposer l'ordre des interactables), arrête-toi et propose-le.
Critères : à 2 instances, un coffre ouvert par l'un disparaît chez l'autre ; deux joueurs sur le même coffre : un seul l'ouvre ; solo inchangé ; aucune erreur [Il2CppInterop].
Fin : fichiers modifiés, message de commit, 3 à 5 lignes dans MULTIPLAYER_MOD.md, puis « à déployer (S5) ». Pas de git add/commit/push, pas de déploiement.
```

## S6 — Progression, temps réel, mort  (dossier `ModDev_S6`, code dans `MegabonkCoop/Progression/`)
```
[Bloc commun]
Objectif : S6 — Progression joueur (§2 S6). Dossier : MegabonkCoop/Progression/ uniquement (ProgressionModule existe, vide).
Décisions prises avec l'utilisateur : XP et or INDIVIDUELS ; AUCUN arrêt du temps en coop ; chaque joueur garde son inventaire.
Acquis : S3 envoie aux clients les apparitions et morts d'ennemis (événements fiables, voir Enemies/) et prévient le client « tu es touché » ; S2 donne les fantômes ; S4 la session (Coop.Session.Players...).
À faire, dans cet ordre de priorité :
1) TEMPS RÉEL (le plus important). Quand Coop.Active : le jeu ne doit jamais mettre Time.timeScale à 0 ni geler la simulation à cause du level-up, du menu pause, des fenêtres de coffre/boutique/choix. Trouve les endroits (UiManager, Window, pause, level-up, chest window...) avec les signatures (InteropDump) et neutralise l'arrêt en coop uniquement. Pourquoi : un hôte qui fige son jeu fige la simulation de tous. Le joueur reste libre de bouger pendant le choix (si la saisie du menu gêne, documente). Ajoute une option de config ProtectionPendantChoix (défaut vrai) : courte invulnérabilité (durée plafonnée, configurable) tant qu'une fenêtre de choix est ouverte. Le menu pause ne fige pas non plus la run. Vérifie que les effets dépendants du temps (NameTags masqués si timeScale==0 chez S2) restent cohérents.
2) DROPS INDIVIDUELS. Le client bloque Enemy.Kill (S3), donc il ne crée aucun drop : à chaque mort d'ennemi reçue, chaque machine (hôte compris) fait apparaître SES propres drops (orbes d'XP, or) en local à la position de l'ennemi, avec les valeurs du jeu pour ce type d'ennemi. Aucune synchro de l'XP : chacun ramasse les siens. Branche-toi sur l'événement de mort de S3 sans modifier Enemies/ (si un hook manque, propose-le).
3) DÉGÂTS ET MORT DES JOUEURS. Un joueur touché applique ses propres dégâts (message « tu es touché » de S3) ; sa mort est annoncée aux autres (fantôme mort, animation) ; mort = spectateur qui suit un autre joueur vivant ; la run se termine quand tous sont morts, avec l'écran de fin du jeu chez chacun. Option réanimation : seulement si c'est simple, sinon note-la au backlog.
4) VISIBLE PAR LES AUTRES (priorité basse) : armes et objets du joueur visibles sur le fantôme (cosmétique), barre de vie des ennemis côté client si facile.
Sécurité : en coop, aucune sauvegarde/succès/score (MEGABONK_COOP_NOSAVE et SaveGuard de S7 restent actifs) ; vérifie qu'aucun de tes patchs n'y touche.
Contraintes : Coop.Active faux => no-op ; patchs installés seulement selon le rôle ; pas de méthode stripée ; try/catch ; faux transport ; commande de debug (état du temps, XP, drops).
Ne modifie ni Contracts/ ni Plugin.cs ni Session/Net/Players/Enemies/World. Si un contrat manque, arrête-toi.
Critères : à 2 instances, ouvrir le level-up chez l'un ne fige ni l'autre ni l'hôte ; chacun gagne SON XP et SON or ; un joueur qui meurt devient spectateur ; solo inchangé (le temps s'arrête normalement en solo).
Fin : fichiers modifiés, message de commit, 3 à 5 lignes dans MULTIPLAYER_MOD.md, puis « à déployer (S6) ». Pas de git add/commit/push, pas de déploiement.
```

## S3 (suite) — animation des ennemis côté client  (petit ajout, session `ModDev_S3`)
```
S3 validé à 2 instances. Petit ajout : les ennemis du client n'ont pas d'animation. Sans réseau : côté client, pilote l'Animator (ou l'équivalent) de chaque ennemi miroir à partir de sa vitesse interpolée (idle/marche, vitesse proportionnelle), en reprenant les paramètres que le jeu met normalement dans EnemyMovementRb/Enemy. try/catch (Animator.GetParameter est stripé). Pas de nouveau message réseau. Fichiers de Enemies/ seulement. Fin : « à déployer (S3) ».
```

---

# Vague 3 — Flux « salon » intégré au menu du jeu (2026-12-14)

Demande utilisateur : valider le salon ouvre le menu Jouer du jeu. **Hôte** : personnage puis map/difficulté/défis (tout le menu Jouer). **Client** : sélection de personnage seulement. Le bouton « Confirmer » devient **« Prêt »** ; un clic marque le joueur prêt et le ramène au salon, qui affiche qui est prêt. La run démarre quand tout le monde est prêt. Un joueur peut annuler son « prêt » depuis le salon.

Contrat ajouté (défauts, ne casse rien) : `ICoopSession.LocalReady` et `ICoopSession.CancelReady()`. Existaient déjà : `Players` (Ready), `WaitingForReady`, `ReadyTimeLeft`, `IsHost`.
Avant de commencer : `git merge main` dans ton worktree (S4 : `ModDev_S4`, S8b : `ModDev_S8b`).

## S4 (suite) — logique du « prêt » indépendante de l'hôte  (`ModDev_S4`, Session/)
```
[Bloc commun]
Objectif : adapter l'étape « prêt » au nouveau flux. Dossier : Session/ uniquement. Implémente LocalReady et CancelReady sur CoopSession.
Aujourd'hui un client ne peut être « prêt » qu'après le lancement de l'hôte (HoldStart/BeginWait). Nouveau comportement :
1) Un client peut être prêt AVANT que l'hôte ait choisi la partie : son clic sur « Confirmer » (retenu, comme maintenant) enregistre son personnage et son état prêt, sans attendre de Prepare. Le prêt est mémorisé côté hôte (readySet) et reste valable jusqu'à CancelReady ou déconnexion.
2) L'hôte a son propre état prêt : son clic sur « Confirmer » (map/tier/défi choisis) enregistre la config et le marque prêt, puis la run démarre automatiquement dès que TOUS les joueurs sont prêts (l'hôte compris). Le délai DelaiPretSecondes s'applique seulement après le prêt de l'hôte (départ avec les clients prêts, comme aujourd'hui). DemarrageImmediat garde son effet.
3) CancelReady() : le joueur local n'est plus prêt (annulation propagée aux autres) ; si l'hôte annule, l'attente s'arrête. Players[].Ready reflète l'état de chacun ; LocalReady aussi.
4) Le client applique au départ la map/tier/défi de l'hôte et garde son propre personnage (déjà le cas).
5) Un joueur qui rejoint pendant que d'autres sont déjà prêts reçoit l'état courant.
Contraintes : solo inchangé, pas de modification de Contracts/ (propose si besoin), try/catch, faux transport pour tester sans le jeu.
Critères : client prêt avant l'hôte puis hôte prêt => départ commun ; annuler puis re-choisir un personnage => nouvel état ; client qui se déconnecte => retiré.
Fin : fichiers modifiés, message de commit, journal, « à déployer (S4) ».
```

## S8b (suite) — flux du menu  (`ModDev_S8b`, Lobby/)
```
[Bloc commun]
Objectif : intégrer le salon au flux du menu du jeu. Dossier : Lobby/ (Native/). Tu peux modifier le texte et la visibilité de composants du jeu par clonage/référence ; ne casse pas le solo (rien ne change tant que Coop.Active est faux).
1) Dans l'onglet salon, quand la connexion est établie (hôte avec ≥ 1 joueur, ou client connecté), un bouton « Choisir ma partie » (hôte) / « Choisir mon personnage » (client) ouvre le menu du jeu : hôte = le parcours Jouer normal (MainMenu.GoToCharacterSelection puis map/difficulté/défis) ; client = MainMenu.GoToCharacterSelection seulement, SANS l'écran de map. Si le jeu enchaîne personnage -> map par un bouton, masque/saute l'étape map chez le client (dump ui_dump.txt, classes MainMenu, MapSelectionUi, SelectionGroupToggleSingle, MyButton).
2) En coop, le bouton « Confirmer » (MapSelectionUi.btnConfirm) et son équivalent à l'écran de personnage s'appellent « Prêt » (change le texte, tolère la localisation). Le clic est déjà intercepté par S4 (HoldStart) : après le clic, retourne automatiquement à l'onglet salon (MainMenu.GoToMenu + ouverture de ton onglet).
3) Le salon affiche pour chaque joueur : nom, personnage, ping et un état clair « Prêt » / « Choisit... » lu dans Coop.Session.Players (Ready). Bouton « Annuler mon prêt » (Coop.Session.CancelReady()) visible quand LocalReady est vrai. Hôte : afficher « en attente de N joueur(s) » et le décompte (WaitingForReady, ReadyTimeLeft).
4) Hors coop (Coop.Active faux) : rien ne change, ni texte ni flux. Au retour de l'hôte/client au menu après une run, l'onglet reste cohérent.
Contraintes : IL2CPP (pas de générique stripé), try/catch, repli IMGUI conservé, ne modifie pas Session/ ni Net/ ni Contracts/. Si tu as besoin d'un événement (« état du salon changé »), propose-le.
Fin : fichiers modifiés, message de commit, journal, « à déployer (S8b) ».
```
