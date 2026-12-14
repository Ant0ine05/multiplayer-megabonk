using System;
using Assets.Scripts.Actors.Player;
using UnityEngine;

namespace MultiplayerMegabonk.Players
{
    /// <summary>Lit (sans rien modifier) l'etat du joueur local.</summary>
    internal static class LocalPlayerCapture
    {
        public static PlayerState Capture(MyPlayer player, uint seq, double time, string name)
        {
            var s = new PlayerState
            {
                Seq = seq,
                Time = time,
                Name = name,
                Character = (int)player.character,
                Dead = player.IsDead(),
                Position = player.transform.position.ToNet()
            };

            var renderer = player.playerRenderer;
            var model = renderer != null && renderer.rendererObject != null ? renderer.rendererObject.transform : player.transform;
            s.ModelPosition = model.position.ToNet();
            var q = model.rotation;
            s.ModelRotation = new System.Numerics.Quaternion(q.x, q.y, q.z, q.w);
            s.ModelScale = model.lossyScale.ToNet();
            if (renderer == null) return s;

            // Des methodes Unity peuvent manquer dans le build IL2CPP : le decor ne doit jamais bloquer l'envoi.
            try { s.Skin = SkinIndex(renderer, player.character); }
            catch (Exception e) { WarnOnce(ref _skinWarned, "skin non lu", e); }
            try { CaptureAnimator(renderer.animator, s); }
            catch (Exception e) { WarnOnce(ref _animWarned, "animation non lue", e); }
            return s;
        }

        private static bool _skinWarned, _animWarned;

        private static void WarnOnce(ref bool done, string what, Exception e)
        {
            if (done) return;
            done = true;
            Plugin.Log.LogWarning($"[GHOST] {what} : {e.Message}");
        }

        private static int SkinIndex(PlayerRenderer renderer, ECharacter character)
        {
            var skin = renderer.skinData;
            var data = DataManager.Instance;
            if (skin == null || data == null) return -1;
            var skins = data.GetSkins(character);
            if (skins == null) return -1;
            for (int i = 0; i < skins.Count; i++)
                if (skins[i] != null && skins[i].Pointer == skin.Pointer) return i;
            return -1;
        }

        private static void CaptureAnimator(Animator animator, PlayerState s)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            var info = animator.GetCurrentAnimatorStateInfo(0);
            s.AnimState = info.fullPathHash;
            s.AnimTime = info.normalizedTime;
        }

        public static System.Numerics.Vector3 ToNet(this Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);
        public static Vector3 ToUnity(this System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
    }
}
