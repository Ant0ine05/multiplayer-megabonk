using System;
using System.Collections.Generic;
using Assets.Scripts.Actors.Player;
using MultiplayerMegabonk.Contracts;
using UnityEngine;

namespace MultiplayerMegabonk.Players
{
    /// <summary>Envoie l'etat local a 20 Hz, recoit ceux des autres, pilote les fantomes et tient le registre.</summary>
    internal sealed class GhostManager : IPlayerRegistry
    {
        private const double SendInterval = 0.05;
        private const double HideAfter = 5.0;
        private const float FakeOffset = 3f;

        private sealed class Remote
        {
            public readonly SnapshotBuffer Buffer = new SnapshotBuffer();
            public GhostView View;
            public double LastReceived;
            public double RetryViewAt;
            public UnityEngine.Vector3 Position;
            public bool Dead;
            public string Label = "";
        }

        private readonly Dictionary<int, Remote> _remotes = new Dictionary<int, Remote>();
        private INetTransport _net;
        private FakeTransport _fake;
        private uint _seq;
        private double _nextSend;

        /// <summary>Non null = mode test local (config). Utilise seulement hors partie coop.</summary>
        public Func<FakeTransport> FakeFactory;
        public string LocalName = "";

        private static double Now => Time.unscaledTimeAsDouble;

        /// <summary>Appele apres chaque MyPlayer.LateUpdate. No-op hors coop et hors mode test.</summary>
        public void Tick(MyPlayer player)
        {
            Bind(SelectTransport());
            if (_net == null) return;

            _fake?.Poll();
            double now = Now;

            if (now >= _nextSend && _net.IsConnected)
            {
                _nextSend = Math.Max(_nextSend + SendInterval, now);
                var name = string.IsNullOrEmpty(LocalName) ? $"Joueur {_net.LocalPlayerId + 1}" : LocalName;
                var state = LocalPlayerCapture.Capture(player, ++_seq, now, name);
                _net.Broadcast(Channels.Players, state.Serialize(), false);
            }

            foreach (var pair in _remotes) UpdateRemote(pair.Key, pair.Value, player, now);
        }

        private INetTransport SelectTransport()
        {
            if (Coop.Active) { _fake = null; return Coop.Session.Net; }
            if (FakeFactory == null) return null;
            return _fake ??= FakeFactory();
        }

        private void Bind(INetTransport net)
        {
            if (ReferenceEquals(net, _net)) return;
            if (_net != null)
            {
                _net.OnMessage -= HandleMessage;
                _net.OnPlayerLeft -= HandleLeft;
            }
            Clear();
            _net = net;
            if (_net != null)
            {
                _net.OnMessage += HandleMessage;
                _net.OnPlayerLeft += HandleLeft;
            }
        }

        private void HandleMessage(int from, byte channel, ArraySegment<byte> data)
        {
            if (channel != Channels.Players || from == _net.LocalPlayerId) return;
            if (!PlayerState.TryParse(data, out var state)) return;
            if (_fake != null)
            {
                var offset = new System.Numerics.Vector3(FakeOffset, 0f, 0f);
                state.Position += offset;
                state.ModelPosition += offset;
                state.Name += " (test)";
            }
            if (!_remotes.TryGetValue(from, out var remote))
            {
                remote = new Remote { Position = state.Position.ToUnity() };
                _remotes.Add(from, remote);
            }
            double now = Now;
            remote.LastReceived = now;
            remote.Dead = state.Dead;
            remote.Label = state.Dead ? $"{state.Name} (mort)" : state.Name;
            remote.Buffer.Add(state, now);
        }

        private void HandleLeft(int playerId)
        {
            if (!_remotes.TryGetValue(playerId, out var remote)) return;
            remote.View?.Destroy();
            _remotes.Remove(playerId);
            Plugin.Log.LogInfo($"[GHOST] joueur {playerId} parti");
        }

        private void UpdateRemote(int id, Remote remote, MyPlayer local, double now)
        {
            if (now - remote.LastReceived > HideAfter) { remote.View?.SetVisible(false); return; }
            if (!remote.Buffer.TrySample(now, out var position, out var modelPosition, out var r, out var animTime, out var state)) return;
            remote.Position = position.ToUnity();

            var view = remote.View;
            if (view != null && (!view.Alive || view.Character != state.Character || view.Skin != state.Skin))
            {
                view.Destroy();
                view = remote.View = null;
            }
            if (view == null)
            {
                if (now < remote.RetryViewAt) return;
                remote.RetryViewAt = now + 2.0;
                var animator = local.playerRenderer != null ? local.playerRenderer.animator : null;
                try { view = remote.View = GhostView.Create(id, state.Character, state.Skin, animator, state.Character == (int)local.character); }
                catch (Exception e) { Plugin.Log.LogError($"[GHOST] creation impossible : {e}"); return; }
                if (view == null) return;
            }
            view.SetVisible(true);
            view.Apply(modelPosition.ToUnity(), new Quaternion(r.X, r.Y, r.Z, r.W), animTime, state);
        }

        /// <summary>Appele depuis NameTags.OnGUI.</summary>
        public void DrawNames()
        {
            if (_remotes.Count == 0) return;
            var camera = Camera.main;
            if (camera == null && PlayerCamera.Instance != null) camera = PlayerCamera.Instance.camera;
            if (camera == null) return;
            foreach (var remote in _remotes.Values)
                if (remote.View != null && remote.View.TryGetNamePosition(out var position))
                    NameTags.Draw(camera, position, remote.Label);
        }

        private void Clear()
        {
            foreach (var remote in _remotes.Values) remote.View?.Destroy();
            _remotes.Clear();
            _nextSend = 0;
        }

        // ---- IPlayerRegistry ----

        public IReadOnlyList<PlayerInfo> All
        {
            get
            {
                var list = new List<PlayerInfo>(_remotes.Count + 1);
                var local = MyPlayer.Instance;
                if (local != null)
                    list.Add(new PlayerInfo
                    {
                        PlayerId = Coop.Active ? Coop.Session.LocalPlayerId : 0,
                        IsLocal = true,
                        IsDead = local.IsDead(),
                        Position = local.transform.position
                    });
                foreach (var pair in _remotes)
                    list.Add(new PlayerInfo { PlayerId = pair.Key, IsLocal = false, IsDead = pair.Value.Dead, Position = pair.Value.Position });
                return list;
            }
        }

        /// <summary>Joueur vivant le plus proche ; false s'il n'y en a aucun.</summary>
        public bool TryGetNearest(Vector3 from, out PlayerInfo nearest)
        {
            nearest = default;
            float best = float.MaxValue;
            foreach (var p in All)
            {
                if (p.IsDead) continue;
                float d = (p.Position - from).sqrMagnitude;
                if (d < best) { best = d; nearest = p; }
            }
            return best < float.MaxValue;
        }
    }
}
