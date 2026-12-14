using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Assets.Scripts.Managers;
using MultiplayerMegabonk.Contracts;
using UnityEngine;

namespace MultiplayerMegabonk.Session
{
    /// <summary>
    /// Active reste vrai tant que la session existe (lobby + run + ecran de fin), pour que les protections
    /// de sauvegarde (S7) couvrent aussi le game over. Quitter pendant une run est differe au retour au menu.
    /// </summary>
    internal sealed partial class CoopSession : ICoopSession
    {
        private const float BarrierTimeout = 30f;

        private static readonly IReadOnlyList<int> Nobody = Array.Empty<int>();

        private readonly Queue<(int from, byte[] data)> inbox = new();
        private readonly Dictionary<int, MapPrint> prints = new();
        private readonly HashSet<int> expected = new();

        private int epoch;
        private int goEpoch;
        private bool inRun;
        private bool leftMenu;
        private bool leavePending;  // depart demande (F4 ou hote parti), applique au menu
        private bool linkLost;      // S1 repasse en Idle, applique au menu
        private bool watchingControl;
        private int printDelay;     // images restantes avant de calculer l'empreinte
        private bool localReady;    // map locale generee pour l'epoch courante
        private bool holding;       // jeu en pause en attendant les autres
        private float deadline;

        public bool Active => Net != null;
        public bool IsHost => Net != null && Net.IsHost;
        public int LocalPlayerId => Net?.LocalPlayerId ?? 0;
        public IReadOnlyList<int> PlayerIds => Net?.PlayerIds ?? Nobody;
        public int RunSeed { get; private set; }
        public INetTransport Net { get; private set; }

        public event Action OnRunStart;
        public event Action OnRunEnd;

        /// <summary>Vrai pendant qu'on execute un ordre de l'hote : les patchs client laissent passer.</summary>
        internal bool Applying { get; private set; }
        /// <summary>Vrai entre l'ordre de chargement et la fin de la generation locale.</summary>
        internal bool Loading { get; private set; }

        // ---- commandes ----

        public void Host() => Open(true);
        public void Join() => Open(false);

        private void Open(bool host)
        {
            if (Net != null) { Log("deja en session (F4 pour quitter)"); return; }
            if (!MapController.IsMainMenu()) { Log("creer/rejoindre seulement depuis le menu principal"); return; }

            if (SessionModule.UseFakeTransport.Value) { Attach(new FakeTransport(host)); return; }

            var control = Coop.Net;
            if (control == null) { Log("reseau (S1) absent : mettre FauxTransport = true pour tester sans lui"); return; }
            if (control.State != NetState.Idle) { Log($"reseau deja occupe ({control.State}), F4 pour quitter"); return; }

            var mode = SessionModule.Mode.Value;
            bool ok = host ? control.Host(mode) : control.Join(mode, SessionModule.Target.Value);
            Log(ok ? $"{(host ? "hebergement" : "connexion")} {mode} demande" : $"impossible ({mode}) : voir les lignes [NET]");
        }

        /// <summary>Branche la session sur Coop.Net des qu'il est connecte (F1/F2 ici, ou les touches de S1).</summary>
        private void SyncControl()
        {
            var control = Coop.Net;
            if (control == null || Net is FakeTransport) return;
            if (!watchingControl)
            {
                watchingControl = true;
                control.OnStateChanged += _ => SyncControl(); // s'abonner avant le premier message recu
            }

            if (control.State == NetState.Connected)
            {
                linkLost = false;
                // pas en pleine run solo : elle deviendrait une run coop (sauvegardes bloquees)
                if (Net == null && MapController.IsMainMenu()) Attach(control.Transport);
            }
            else if (control.State == NetState.Idle && Net != null) linkLost = true;
        }

        private void Attach(INetTransport transport)
        {
            Net = transport;
            Net.OnMessage += Receive;
            Net.OnPlayerJoined += Joined;
            Net.OnPlayerLeft += Left;
            epoch = goEpoch = 0;
            StartProfiles();
            Log(Net.IsHost ? "session ouverte (hote) : valide map et tier dans le menu quand tu es pret" : "session ouverte (client) : valide ton personnage quand tu es pret");
        }

        public void Leave()
        {
            if (Net == null) { Coop.Net?.Leave(); return; } // annule un hebergement ou une connexion en cours
            if (!MapController.IsMainMenu())
            {
                leavePending = true;
                Log("depart differe jusqu'au retour au menu");
                return;
            }
            Detach();
        }

        private void Detach()
        {
            var transport = Net;
            EndRun();
            Release();
            ResetLobby();
            participants.Clear();
            profiles.Clear();
            transport.OnMessage -= Receive;
            transport.OnPlayerJoined -= Joined;
            transport.OnPlayerLeft -= Left;
            Net = null;
            leavePending = linkLost = false;
            inbox.Clear();
            if (transport is not FakeTransport && Coop.Net != null && Coop.Net.State != NetState.Idle) Coop.Net.Leave();
            Log("session fermee, retour en solo");
        }


        // ---- boucle ----

        public void Tick()
        {
            SyncControl();
            if (Net == null) return;
            (Net as FakeTransport)?.Pump();
            while (Net != null && inbox.Count > 0)
            {
                var (from, data) = inbox.Dequeue();
                Handle(from, data);
            }
            if (Net == null) return;

            bool menu = MapController.IsMainMenu();
            if (!menu) leftMenu = true;
            bool backToMenu = menu && leftMenu;

            var game = GameManager.Instance;
            // pendant un redemarrage, isGameOver reste vrai tant que la nouvelle scene n'est pas chargee
            bool over = !Loading && !menu && game != null && game.isGameOver;
            if (inRun && (backToMenu || over))
            {
                if (IsHost) Send(Msg.EndRun);
                EndRun();
            }
            if (backToMenu) { leftMenu = false; Release(); }
            if ((leavePending || linkLost) && menu) { Detach(); return; }

            TickProfiles();
            TickLobby();
            if (Net == null) return;
            if (printDelay > 0 && --printDelay == 0) ReportMapReady();
            if (holding) Hold();
        }

        // ---- hote ----

        /// <summary>Hote : annonce une nouvelle run.</summary>
        internal void AnnounceRun(RunSetup setup)
        {
            setup.Seed = launchingRun && pendingSeed != 0 ? pendingSeed : NewSeed();
            // depart apres attente : joueurs prets ; depart immediat : tout le monde ; redemarrage en jeu : inchange
            if (!launchingRun && MapController.IsMainMenu())
            {
                participants.Clear();
                foreach (var id in Net.PlayerIds) participants.Add(id);
            }
            launchingRun = false;
            pendingSeed = 0;
            BeginLoad(epoch + 1, setup.Seed);
            Send(Msg.StartRun, w => { Protocol.WriteSetup(w, setup); Protocol.WriteIds(w, participants.ToList()); });
            Log($"run lancee : seed={setup.Seed} map={setup.Map} stage={setup.Stage} tier={setup.Tier} defi='{setup.Challenge}'");
            ConsumeReady(); // apres StartRun : les clients voient le depart avant le nouvel etat
            StartRunEvent();
        }

        /// <summary>Hote : annonce le passage a l'etape suivante ou a l'etape finale.</summary>
        internal void AnnounceStage(bool final)
        {
            BeginLoad(epoch + 1, RunSeed);
            Send(Msg.NextStage, w => w.Write(final));
            Log(final ? "etape finale" : "etape suivante");
        }

        // ---- barriere de chargement ----

        /// <summary>La generation de la map locale est terminee.</summary>
        internal void MapGenerated()
        {
            Loading = false;
            if (inRun) printDelay = 3; // laisse les Start()/Destroy() de Unity se terminer
            else MapSync.Randomize();
        }

        private void BeginLoad(int newEpoch, int seed)
        {
            Release();
            Loading = true;
            GenTrace.Reset();
            epoch = newEpoch;
            RunSeed = seed;
            prints.Clear();
            expected.Clear();
            foreach (var id in Net.PlayerIds)
                if (!IsHost || participants.Contains(id)) expected.Add(id);
        }

        private void ReportMapReady()
        {
            GenTrace.After("demarrage-objets");
            GenTrace.Summary();
            var print = MapSync.Fingerprint();
            MapSync.Randomize();
            Log($"map prete (seed={RunSeed}) {print}");
            localReady = true;
            holding = goEpoch != epoch;
            deadline = Time.unscaledTime + BarrierTimeout;
            if (IsHost) { prints[LocalPlayerId] = print; TryGo(); }
            else Send(Msg.MapReady, w => Protocol.WritePrint(w, print));
        }

        private void TryGo()
        {
            if (!IsHost || !localReady || goEpoch == epoch) return;
            foreach (var id in expected)
                if (!prints.ContainsKey(id)) return;

            var mine = prints[LocalPlayerId];
            foreach (var pair in prints)
            {
                if (pair.Key == LocalPlayerId) continue;
                if (pair.Value.Simulated) Log($"joueur {pair.Key} : simule, pas de comparaison");
                else Verdict(pair.Key, mine, pair.Value);
            }
            goEpoch = epoch;
            Send(Msg.Go);
            Resume();
        }

        private const float SameObject = 1f; // metres
        private const int MaxListed = 15;

        /// <summary>Le hash des meshes n'entre pas dans le verdict : il depend du personnage.</summary>
        private static void Verdict(int player, MapPrint mine, MapPrint theirs)
        {
            var onlyMine = new List<string>();
            var onlyTheirs = new List<string>();
            var shifted = new List<string>();
            MapPrint.Compare(mine.List, theirs.List, SameObject, onlyMine, onlyTheirs, shifted);

            bool same = mine.Tiles == theirs.Tiles && mine.Interactables == theirs.Interactables
                        && onlyMine.Count == 0 && onlyTheirs.Count == 0;
            if (same && mine.Objects == theirs.Objects) { Log($"joueur {player} : MAP IDENTIQUE"); return; }
            if (same)
            {
                Log($"joueur {player} : MAP IDENTIQUE a {SameObject:F0} m pres, objets decales : {Listed(shifted)}");
                return;
            }
            Plugin.Log.LogWarning($"[SESSION] joueur {player} : MAP DIFFERENTE hote[{mine}] joueur[{theirs}]");
            Plugin.Log.LogWarning($"[SESSION]   chez l'hote seulement : {Listed(onlyMine)}");
            Plugin.Log.LogWarning($"[SESSION]   chez le joueur seulement : {Listed(onlyTheirs)}");
        }

        private static string Listed(List<string> items)
            => items.Count == 0 ? "aucun"
             : string.Join(", ", items.Take(MaxListed)) + (items.Count > MaxListed ? $" (+{items.Count - MaxListed})" : "");

        private void Hold()
        {
            if (Time.unscaledTime <= deadline) { Time.timeScale = 0f; return; }

            Plugin.Log.LogWarning("[SESSION] un joueur ne repond pas, depart sans lui");
            if (IsHost) { expected.IntersectWith(prints.Keys); TryGo(); }
            else Resume();
        }

        private void Resume()
        {
            if (holding) Time.timeScale = 1f;
            holding = false;
        }

        private void Release()
        {
            Resume();
            localReady = false;
            if (printDelay > 0) MapSync.Randomize(); // chargement interrompu avant l'empreinte
            printDelay = 0;
            Loading = false;
        }

        // ---- reseau ----

        private void Send(Msg type, Action<BinaryWriter> body = null)
            => Net.Broadcast(Channels.Session, Protocol.Write(type, epoch, body), true);

        private void Receive(int from, byte channel, ArraySegment<byte> data)
        {
            if (channel == Channels.Session) inbox.Enqueue((from, data.ToArray()));
        }

        private void Handle(int from, byte[] data)
        {
            using var r = Protocol.Read(data, out var type, out var messageEpoch);

            if (type == Msg.Profile)
            {
                string name = r.ReadString();
                ReceiveProfile(from, name, r.ReadInt32());
                return;
            }

            if (type == Msg.Ready)
            {
                // sans epoch : un client peut etre pret avant toute run
                if (IsHost) ReceiveReady(from, r.ReadBoolean());
                return;
            }

            if (type == Msg.MapReady)
            {
                if (!IsHost || messageEpoch != epoch) return;
                prints[from] = Protocol.ReadPrint(r);
                TryGo();
                return;
            }

            if (IsHost || from != 0) return; // le reste ne vient que de l'hote

            switch (type)
            {
                case Msg.ReadyState:
                    bool hostReady = r.ReadBoolean();
                    var ids = Protocol.ReadIds(r);
                    float left = r.ReadSingle();
                    ReceiveReadyState(hostReady, ids, left, hostReady ? Protocol.ReadSetup(r) : default);
                    break;
                case Msg.StartRun:
                    var setup = Protocol.ReadSetup(r);
                    bool included = Protocol.ReadIds(r).Contains(LocalPlayerId);
                    EndWait();
                    // exclu : je reste pret pour la run suivante
                    if (included) localPlayerReady = false;
                    NotifyLobby();
                    if (!included)
                    {
                        Log("la run est partie sans toi : attends la suivante");
                        EndRun();
                        return;
                    }
                    var config = RunSetups.ToConfig(setup);
                    if (config == null) return;
                    BeginLoad(messageEpoch, setup.Seed);
                    Log($"run recue : seed={setup.Seed} map={setup.Map} stage={setup.Stage} tier={setup.Tier}");
                    StartRunEvent();
                    Launch(config, null); // jamais ouvert chez le client : lancement direct
                    break;
                case Msg.NextStage:
                    if (!inRun) return;
                    bool final = r.ReadBoolean();
                    BeginLoad(messageEpoch, RunSeed);
                    Apply(() => { if (final) MapController.LoadFinalStage(); else MapController.LoadNextStage(); });
                    break;
                case Msg.Go:
                    if (messageEpoch != epoch) return;
                    goEpoch = epoch;
                    Resume();
                    break;
                case Msg.EndRun:
                    Release();
                    EndRun();
                    break;
            }
        }

        private void Apply(Action order)
        {
            Applying = true;
            try { order(); }
            finally { Applying = false; }
        }

        private void Joined(int id)
        {
            Log($"joueur {id} connecte");
            LobbyPlayerJoined(id);
        }

        private void Left(int id)
        {
            Log($"joueur {id} deconnecte");
            expected.Remove(id);
            prints.Remove(id);
            LobbyPlayerLeft(id);
            if (IsHost) TryGo();
            // applique au Tick : on est peut-etre au milieu de la fermeture cote transport
            else if (id == 0) { ResetLobby(); Release(); EndRun(); leavePending = true; }
        }

        private void StartRunEvent()
        {
            EndRun(); // redemarrage : la run precedente se termine d'abord
            inRun = true;
            leftMenu = false;
            Raise(OnRunStart);
        }

        private void EndRun()
        {
            if (!inRun) return;
            inRun = false;
            Log("fin de run");
            Raise(OnRunEnd);
        }

        private static void Raise(Action handlers)
        {
            try { handlers?.Invoke(); }
            catch (Exception e) { Plugin.Log.LogError($"[SESSION] abonne en erreur : {e}"); }
        }

        private static int NewSeed()
        {
            int fixedSeed = SessionModule.FixedSeed.Value;
            return fixedSeed != 0 ? fixedSeed : Environment.TickCount & int.MaxValue;
        }

        private static void Log(string text) => Plugin.Log.LogInfo($"[SESSION] {text}");
    }
}
