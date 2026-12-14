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
        private bool _animFailed;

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
            try { return Build(root, playerId, character, skin, data, characterData, localAnimator, sameCharacterAsLocal); }
            catch
            {
                UnityEngine.Object.Destroy(root);   // pas de reste a chaque nouvelle tentative
                throw;
            }
        }

        private static GhostView Build(GameObject root, int playerId, int character, int skin, DataManager data,
            CharacterData characterData, Animator localAnimator, bool sameCharacterAsLocal)
        {
            root.SetActive(false);
            var model = UnityEngine.Object.Instantiate(characterData.prefab, root.transform);
            Disarm(model);

            var animator = model.GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                try
                {
                    animator.fireEvents = false;       // pas de bruits de pas ni d'effets lies a MyPlayer
                    animator.applyRootMotion = false;  // la position vient du reseau
                    animator.speed = 0f;               // le temps d'animation vient aussi du reseau
                    if (animator.runtimeAnimatorController == null && sameCharacterAsLocal && localAnimator != null)
                        animator.runtimeAnimatorController = localAnimator.runtimeAnimatorController;
                }
                catch (Exception e) { Plugin.Log.LogWarning($"[GHOST] animator non configure : {e.Message}"); }
            }

            try { ApplySkin(model, data, character, skin); }
            catch (Exception e) { Plugin.Log.LogWarning($"[GHOST] skin non applique : {e.Message}"); }

            TextMesh label = null;
            try { label = CreateLabel(root.transform); }
            catch (Exception e) { Plugin.Log.LogWarning($"[GHOST] nom non affiche : {e.Message}"); }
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
            try { var all = Resources.FindObjectsOfTypeAll<Font>(); if (all != null && all.Length > 0) return all[0]; }
            catch (Exception e) { Plugin.Log.LogWarning($"[GHOST] recherche de police impossible : {e.Message}"); }
            return null;
        }

        public void Apply(Vector3 position, Quaternion rotation, float animTime, PlayerState state)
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
            ApplyAnimation(state.AnimState, animTime);
        }

        /// <summary>
        /// Rejoue l'etat et l'instant de l'animation du joueur distant. Les parametres de l'Animator ne sont
        /// pas lisibles dans ce build (GetParameter est strippee), on ne laisse donc pas ses transitions decider.
        /// </summary>
        private void ApplyAnimation(int stateHash, float time)
        {
            if (_animFailed || stateHash == 0 || _animator == null || _animator.runtimeAnimatorController == null) return;
            try
            {
                if (_animator.HasState(0, stateHash)) _animator.Play(stateHash, 0, time);
            }
            catch (Exception e)
            {
                _animFailed = true;
                Plugin.Log.LogWarning($"[GHOST] animation non appliquee : {e.Message}");
            }
        }

        public void SetVisible(bool visible)
        {
            if (_root != null && _root.activeSelf != visible)
            {
                _root.SetActive(visible);
            }
        }

        public void Destroy()
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
        }
    }
}
