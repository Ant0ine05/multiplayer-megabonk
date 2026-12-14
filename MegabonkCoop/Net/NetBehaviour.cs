using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using MultiplayerMegabonk.Contracts;
using UnityEngine;

namespace MultiplayerMegabonk.Net
{
    /// <summary>
    /// Pompe le reseau a chaque frame et gere les touches de debug.
    /// Variable d'environnement MEGABONK_NET=host | join : demarrage et ping automatiques (test a 2 instances).
    /// </summary>
    public class NetBehaviour : MonoBehaviour
    {
        /// <summary>Canal reserve au ping de debug, hors de Contracts.Channels.</summary>
        const byte DebugChannel = 255;

        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        const int F6 = 0x75, F7 = 0x76, F8 = 0x77, F9 = 0x78, F10 = 0x79, F11 = 0x7A;

        readonly Dictionary<int, bool> _down = new Dictionary<int, bool>();
        readonly Stopwatch _clock = Stopwatch.StartNew();
        bool _started;
        string _auto;
        long _autoPingAt;

        public NetBehaviour(IntPtr ptr) : base(ptr) { }

        void Update()
        {
            if (!_started) Begin();

            if (Application.isFocused)
            {
                if (Pressed(F6)) Coop.Net.Host(NetMode.Udp);
                if (Pressed(F7)) JoinConfigured();
                if (Pressed(F8)) Ping();
                if (Pressed(F9)) Coop.Net.Leave();
                if (Pressed(F10)) Coop.Net.Host(NetMode.Steam);
                if (Pressed(F11)) Coop.Net.InviteFriends();
            }

            NetModule.Control.Tick();

            // sans cela, l'instance en arriere-plan se fige et ne repond plus
            if (Coop.Net.State == NetState.Connected && !Application.runInBackground) Application.runInBackground = true;
            if (_autoPingAt != 0 && _clock.ElapsedMilliseconds >= _autoPingAt) { _autoPingAt = 0; Ping(); }
        }

        void Begin()
        {
            _started = true;
            var net = NetModule.Control.Core;
            net.OnMessage += OnMessage;
            net.OnPlayerJoined += id =>
            {
                Plugin.Log.LogInfo($"[NET] join : joueur {id} ({net.PlayerIds.Count} joueurs)");
                if (_auto != null) _autoPingAt = _clock.ElapsedMilliseconds + 1000;
            };
            net.OnPlayerLeft += id => Plugin.Log.LogInfo($"[NET] leave : joueur {id}");

            _auto = Environment.GetEnvironmentVariable("MEGABONK_NET");
            if (_auto != null) Application.runInBackground = true;
            if (_auto == "host") Coop.Net.Host(NetMode.Udp);
            else if (_auto == "join") JoinConfigured();
        }

        static void JoinConfigured() =>
            Coop.Net.Join(NetMode.Udp, $"{NetModule.Address.Value}:{NetModule.Port.Value}");

        bool Pressed(int key)
        {
            bool now = (GetAsyncKeyState(key) & 0x8000) != 0;
            _down.TryGetValue(key, out bool before);
            _down[key] = now;
            return now && !before;
        }

        // Messages : "PING <t> <R|U>" puis "PONG <t> <R|U>", renvoye avec la meme fiabilite que l'aller.
        void Ping()
        {
            var net = NetModule.Control.Core;
            if (!net.IsConnected) { Plugin.Log.LogInfo("[NET] ping impossible : pas connecte"); return; }
            long t = _clock.ElapsedMilliseconds;
            net.Broadcast(DebugChannel, Encoding.ASCII.GetBytes($"PING {t} R"), true);
            net.Broadcast(DebugChannel, Encoding.ASCII.GetBytes($"PING {t} U"), false);
            Plugin.Log.LogInfo("[NET] ping envoye (fiable + non fiable)");
        }

        void OnMessage(int from, byte channel, ArraySegment<byte> data)
        {
            if (channel != DebugChannel) return;
            var parts = Encoding.ASCII.GetString(data.Array, data.Offset, data.Count).Split(' ');
            if (parts.Length != 3 || !long.TryParse(parts[1], out var sent)) return;
            bool reliable = parts[2] == "R";
            string kind = reliable ? "fiable" : "non fiable";

            if (parts[0] == "PING")
            {
                Plugin.Log.LogInfo($"[NET] ping {kind} recu du joueur {from}");
                NetModule.Control.Core.Send(from, DebugChannel, Encoding.ASCII.GetBytes($"PONG {sent} {parts[2]}"), reliable);
            }
            else if (parts[0] == "PONG")
                Plugin.Log.LogInfo($"[NET] pong {kind} du joueur {from} : {_clock.ElapsedMilliseconds - sent} ms");
        }
    }
}
