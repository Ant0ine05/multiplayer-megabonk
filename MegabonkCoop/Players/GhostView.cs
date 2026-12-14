using System;
using UnityEngine;

namespace MultiplayerMegabonk.Players
{
    /// <summary>
    /// La partie visible d'un joueur distant : une copie du seul modele 3D (CharacterData.prefab) et un nom.
    /// Ni MyPlayer, ni PlayerRenderer, ni collider : il ne declenche aucun evenement de jeu.
    /// </summary>
    internal sealed class GhostView
    {
        private const float NameHeight = 3.2f;

        private readonly GameObject _root;
        private readonly Transform _model;
        private readonly Animator _animator;
        private readonly TextMesh _label;
        private int _lastAnimState;

        public int Character { get; }
        public int Skin { get; }
        public bool Alive => _root != null && _model != null;   // false si la scene a ete dechargee

        private GhostView(int character, int skin, GameObject root, Transform model, Animator animator, TextMesh label)
        {
            Character = character;
            Skin = skin;
            _root = root;
            _model = model;
            _animator = animator;
            _label = label;
        }

        /// <param name="localAnimator">Animator du joueur local, pour recopier le controller si le prefab n'en a pas.</param>
        public static GhostView Create(int playerId, int character, int skin, Animator localAnimator, bool sameCharacterAsLocal)
        {
            var data = DataManager.Instance;
            var characterData = data != null ? data.GetCharacterData((ECharacter)character) : null;
            if (characterData == null || characterData.prefab == null) return null;

            // Parent inactif : les Awake du prefab ne tournent pas avant qu'on l'ait desarme.
            var root = new GameObject($"CoopGhost_{playerId}");
            root.SetActive(false);
            var model = UnityEngine.Object.Instantiate(characterData.prefab, root.transform);
            Disarm(model);

            var animator = model.GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.fireEvents = false;       // pas de bruits de pas ni d'effets lies a MyPlayer
                animator.applyRootMotion = false;  // la position vient du reseau
                if (animator.runtimeAnimatorController == null && sameCharacterAsLocal && localAnimator != null)
                    animator.runtimeAnimatorController = localAnimator.runtimeAnimatorController;
            }

            try { ApplySkin(model, data, character, skin); }
            catch (Exception e) { Plugin.Log.LogWarning($"[GHOST] skin non applique : {e.Message}"); }

            var label = CreateLabel(root.transform);
            root.SetActive(true);
            model.SetActive(true);

            Plugin.Log.LogInfo($"[GHOST] joueur {playerId} cree : {(ECharacter)character} skin={skin} " +
                               $"animator={(animator != null && animator.runtimeAnimatorController != null)} nom={(label != null)}");
            return new GhostView(character, skin, root, model.transform, animator, label);
        }

        private static void Disarm(GameObject model)
        {
            var components = model.GetComponentsInChildren<Component>(true);
            foreach (var c in components)
            {
                if (c == null) continue;
                string type = c.GetIl2CppType().Name;
                if (type.EndsWith("Collider") || type == "Rigidbody" || type == "AudioSource")
                    UnityEngine.Object.DestroyImmediate(c);
            }
            foreach (var script in model.GetComponentsInChildren<MonoBehaviour>(true))
                if (script != null) script.enabled = false;
        }

        private static void ApplySkin(GameObject model, DataManager data, int character, int skin)
        {
            if (skin < 0) return;
            var skins = data.GetSkins((ECharacter)character);
            if (skins == null || skin >= skins.Count) return;
            var materials = skins[skin].materials;
            var renderer = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (renderer != null && materials != null && materials.Length > 0) renderer.sharedMaterials = materials;
        }

        private static TextMesh CreateLabel(Transform parent)
        {
            var font = FindFont();
            if (font == null)
            {
                Plugin.Log.LogWarning("[GHOST] aucune police disponible : pas de nom au-dessus de la tete");
                return null;
            }
            var go = new GameObject("Name");
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<TextMesh>();
            text.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            text.anchor = TextAnchor.LowerCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 64;
            text.characterSize = 0.07f;
            text.color = Color.white;
            return text;
        }

        private static Font FindFont()
        {
            // Selon ce que le build IL2CPP a conserve, l'une ou l'autre methode peut manquer.
            try { var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (f != null) return f; }
            catch (Exception e) { Plugin.Log.LogWarning($"[GHOST] police integree indisponible : {e.Message}"); }
            try { var f = Font.CreateDynamicFontFromOSFont("Arial", 64); if (f != null) return f; }
            catch (Exception e) { Plugin.Log.LogWarning($"[GHOST] police systeme indisponible : {e.Message}"); }
            try { var all = Resources.FindObjectsOfTypeAll<Font>(); if (all != null && all.Length > 0) return all[0]; }
            catch (Exception e) { Plugin.Log.LogWarning($"[GHOST] recherche de police impossible : {e.Message}"); }
            return null;
        }

        public void Apply(Vector3 position, Quaternion rotation, PlayerState state)
        {
            _model.SetPositionAndRotation(position, rotation);
            _model.localScale = state.ModelScale.ToUnity();   // le parent est a l'echelle 1

            if (_label != null)
            {
                _label.text = state.Dead ? $"{state.Name} (mort)" : state.Name;
                var t = _label.transform;
                t.position = position + Vector3.up * NameHeight;
                var cam = Camera.main;
                if (cam != null) t.rotation = cam.transform.rotation;
            }
            ApplyAnimation(state);
        }

        private void ApplyAnimation(PlayerState state)
        {
            if (_animator == null || _animator.runtimeAnimatorController == null) return;

            int count = Math.Min(_animator.parameterCount, state.AnimParams.Length);
            for (int i = 0; i < count; i++)
            {
                var p = _animator.GetParameter(i);
                float v = state.AnimParams[i];
                switch (p.type)
                {
                    case AnimatorControllerParameterType.Float: _animator.SetFloat(p.nameHash, v); break;
                    case AnimatorControllerParameterType.Int: _animator.SetInteger(p.nameHash, (int)v); break;
                    case AnimatorControllerParameterType.Bool: _animator.SetBool(p.nameHash, v > 0.5f); break;
                }
            }

            // Les triggers ne sont pas lisibles : on recale sur l'etat distant quand il change.
            if (state.AnimState != 0 && state.AnimState != _lastAnimState)
            {
                _lastAnimState = state.AnimState;
                if (_animator.GetCurrentAnimatorStateInfo(0).fullPathHash != state.AnimState && _animator.HasState(0, state.AnimState))
                    _animator.CrossFade(state.AnimState, 0.1f, 0, state.AnimTime % 1f);
            }
        }

        public void SetVisible(bool visible)
        {
            if (_root != null && _root.activeSelf != visible)
            {
                _root.SetActive(visible);
                _lastAnimState = 0;   // l'Animator repart de son etat initial
            }
        }

        public void Destroy()
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
        }
    }
}
