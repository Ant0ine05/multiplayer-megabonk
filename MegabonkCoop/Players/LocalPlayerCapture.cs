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

            s.Skin = SkinIndex(renderer, player.character);
            CaptureAnimator(renderer.animator, s);
            return s;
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

            int count = animator.parameterCount;
            var values = new float[count];
            for (int i = 0; i < count; i++)
            {
                var p = animator.GetParameter(i);
                switch (p.type)
                {
                    case AnimatorControllerParameterType.Float: values[i] = animator.GetFloat(p.nameHash); break;
                    case AnimatorControllerParameterType.Int: values[i] = animator.GetInteger(p.nameHash); break;
                    case AnimatorControllerParameterType.Bool: values[i] = animator.GetBool(p.nameHash) ? 1f : 0f; break;
                }
            }
            s.AnimParams = values;
        }

        public static System.Numerics.Vector3 ToNet(this Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);
        public static Vector3 ToUnity(this System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
    }
}
