using System;

namespace MultiplayerMegabonk.Net
{
    /// <summary>Liaison brute sous NetCore : envoie/recoit des paquets entre pairs identifies par un ulong.</summary>
    public interface ILink
    {
        void Send(ulong peer, byte[] packet, bool reliable);
        /// <summary>A appeler depuis le thread principal. Le paquet n'est valide que pendant l'appel.</summary>
        void Poll(Action<ulong, byte[], int> onPacket);
        /// <summary>Oublie un pair.</summary>
        void Drop(ulong peer);
        void Close();
    }
}
