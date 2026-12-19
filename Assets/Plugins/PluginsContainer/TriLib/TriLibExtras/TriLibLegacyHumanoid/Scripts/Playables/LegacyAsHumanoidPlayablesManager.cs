using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TriLibCore.LegacyHumanoidPlayer
{
    [RequireComponent(typeof(Animator))]
    /// <summary>Builds and manages a playable graph for retargeted legacy animation clips.</summary>
    public class LegacyAsHumanoidPlayablesManager : MonoBehaviour
    {
        /// <summary>The available animation layers.</summary>
        public LegacyAnimationLayer[] Layers = { new LegacyAnimationLayer { Name = "Legacy" } };
        /// <summary>The scale applied to body-position curves.</summary>
        public Vector3 PositionScale = Vector3.one;
        /// <summary>The scale applied to extracted root motion.</summary>
        public float RootScale = 1f;

        private AnimationPlayableOutput _animationPlayableOutput;
        private Animator _animator;
        private AnimatorControllerPlayable _animatorControllerPlayable;
        private bool _initialized;
        private bool _warnedAboutLayerZeroSettings;
        private List<HumanoidClipData> _ownedClips;
        private Dictionary<(int Layer, string Name), LegacyAsHumanoidBehaviour> _behaviours;
        private LegacyAsHumanoidBehaviour[] _byLayer;

        /// <summary>Gets the registered clip behaviours.</summary>
        internal IReadOnlyCollection<LegacyAsHumanoidBehaviour> Behaviours => _behaviours.Values;
        /// <summary>Gets the playable graph.</summary>
        internal PlayableGraph Graph { get; private set; }
        /// <summary>Gets the mixer that blends layer zero with the Animator controller.</summary>
        internal AnimationMixerPlayable BaseMixerPlayable { get; private set; }
        /// <summary>Gets the animation layer mixer.</summary>
        internal AnimationLayerMixerPlayable LayerMixerPlayable { get; private set; }
        /// <summary>Gets the configured layer count.</summary>
        public int LayerCount => Layers?.Length ?? 0;

        private void Awake()
        {
            Initialize();
        }

        private void OnDestroy()
        {
            if (Graph.IsValid())
            {
                Graph.Destroy();
            }
            if (_ownedClips != null)
            {
                foreach (var clip in _ownedClips)
                {
                    clip.Dispose();
                }
                _ownedClips.Clear();
            }
        }

        /// <summary>Tries to find a registered behaviour by layer and clip name.</summary>
        /// <param name="layerIndex">The layer index.</param>
        /// <param name="name">The clip name.</param>
        /// <param name="behaviour">Receives the matching behaviour.</param>
        /// <returns>True when a matching behaviour is found.</returns>
        public bool TryGetBehaviour(int layerIndex, string name, out LegacyAsHumanoidBehaviour behaviour)
        {
            if (_behaviours == null)
            {
                behaviour = null;
                return false;
            }
            return _behaviours.TryGetValue((layerIndex, name), out behaviour);
        }

        /// <summary>Gets the behaviour occupying a layer.</summary>
        /// <param name="layerIndex">The layer index.</param>
        /// <returns>The behaviour, or null when the layer is empty or invalid.</returns>
        public LegacyAsHumanoidBehaviour GetBehaviourOnLayer(int layerIndex)
        {
            return _byLayer != null && layerIndex >= 0 && layerIndex < _byLayer.Length ? _byLayer[layerIndex] : null;
        }

        /// <summary>Creates and starts the animation playable graph.</summary>
        internal void Initialize()
        {
            if (_initialized)
            {
                return;
            }
            _initialized = true;
            _behaviours = new Dictionary<(int Layer, string Name), LegacyAsHumanoidBehaviour>();
            _byLayer = new LegacyAsHumanoidBehaviour[LayerCount];
            _ownedClips = new List<HumanoidClipData>();
            _animator = GetComponent<Animator>();
            Graph = PlayableGraph.Create();
            Graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _animatorControllerPlayable = AnimatorControllerPlayable.Create(Graph, _animator.runtimeAnimatorController);
            // Layer zero cross-fades against the Animator controller through a dedicated mixer.
            BaseMixerPlayable = AnimationMixerPlayable.Create(Graph, 2);
            BaseMixerPlayable.ConnectInput(0, _animatorControllerPlayable, 0);
            BaseMixerPlayable.SetInputWeight(0, 1f);
            BaseMixerPlayable.SetInputWeight(1, 0f);
            LayerMixerPlayable = AnimationLayerMixerPlayable.Create(Graph, Mathf.Max(1, LayerCount));
            LayerMixerPlayable.ConnectInput(0, BaseMixerPlayable, 0);
            LayerMixerPlayable.SetInputWeight(0, 1f);
            for (var i = 0; i < LayerCount; i++)
            {
                ApplyLayerSettings(i);
            }
            _animationPlayableOutput = AnimationPlayableOutput.Create(Graph, "Output", _animator);
            _animationPlayableOutput.SetSourcePlayable(LayerMixerPlayable);
            Graph.Play();
        }

        /// <summary>Adds a humanoid clip to an unoccupied layer.</summary>
        /// <param name="animator">The destination animator.</param>
        /// <param name="humanoidAnimationClip">The clip to add.</param>
        /// <param name="layerIndex">The destination layer index.</param>
        /// <param name="takeOwnership">Whether the manager should dispose the clip.</param>
        /// <returns>The registered clip name.</returns>
        public string AddAnimationClip(Animator animator, HumanoidClipData humanoidAnimationClip, int layerIndex, bool takeOwnership = false)
        {
            Initialize();
            if (layerIndex < 0 || layerIndex >= LayerCount)
            {
                throw new Exception("Layer index out of range");
            }
            var name = humanoidAnimationClip.Name;
            var occupant = _byLayer[layerIndex];
            if (occupant != null)
            {
                throw new Exception("Layer " + layerIndex + " already plays '" + occupant.HumanoidAnimationClip.Name + "', so '" + name + "' cannot go there too. Give it a layer of its own.");
            }
            if (_behaviours.ContainsKey((layerIndex, name)))
            {
                throw new Exception("A clip named '" + name + "' is already on layer " + layerIndex + ".");
            }
            if (humanoidAnimationClip.IsAdditive != Layers[layerIndex].Additive)
            {
                var clipDescription = humanoidAnimationClip.IsAdditive ? " was baked against a reference pose and belongs on an additive layer, but layer " : " holds an absolute pose, but layer ";
                var layerDescription = Layers[layerIndex].Additive ? " is additive." : " is not additive.";
                Debug.LogWarning($"AnimationClip [{humanoidAnimationClip.Name}]{clipDescription}[{layerIndex}]{layerDescription}", this);
            }
            var settings = new HumanoidClipPlayableSettings
            {
                PositionScale = PositionScale,
                RootScale = RootScale,
                TimeSource = HumanoidClipTimeSource.Manual,
                // The manager disposes owned clips itself, after disconnecting them.
                OwnsClip = false
            };
            var behaviour = HumanoidClipPlayable.Create(Graph, humanoidAnimationClip, animator, settings).GetBehaviour();
            behaviour.AttachToManager(this, layerIndex);
            _behaviours.Add((layerIndex, name), behaviour);
            _byLayer[layerIndex] = behaviour;
            ApplyLayerSettings(layerIndex);
            if (takeOwnership)
            {
                _ownedClips.Add(humanoidAnimationClip);
            }
            return name;
        }

        /// <summary>Removes the clip occupying a layer.</summary>
        /// <param name="layerIndex">The layer index.</param>
        /// <returns>True when a clip was removed.</returns>
        public bool RemoveAnimationClip(int layerIndex)
        {
            if (!_initialized || layerIndex < 0 || layerIndex >= LayerCount)
            {
                return false;
            }
            var occupant = _byLayer[layerIndex];
            if (occupant == null)
            {
                return false;
            }
            SetLayerWeight(layerIndex, 0f);
            var parent = layerIndex == 0 ? (Playable)BaseMixerPlayable : LayerMixerPlayable;
            var input = layerIndex == 0 ? 1 : layerIndex;
            var playable = parent.GetInput(input);
            if (playable.IsValid())
            {
                parent.DisconnectInput(input);
                Graph.DestroySubgraph(playable);
            }
            _byLayer[layerIndex] = null;
            _behaviours.Remove((layerIndex, occupant.HumanoidAnimationClip.Name));
            if (_ownedClips.Remove(occupant.HumanoidAnimationClip))
            {
                occupant.HumanoidAnimationClip.Dispose();
            }
            return true;
        }

        /// <summary>Connects a playable to a layer.</summary>
        /// <param name="layerIndex">The layer index.</param>
        /// <param name="playable">The playable to connect.</param>
        internal void ConnectLayerPlayable(int layerIndex, Playable playable)
        {
            if (layerIndex < 0 || layerIndex >= LayerCount)
            {
                throw new Exception("Layer index out of range");
            }
            if (layerIndex == 0)
            {
                BaseMixerPlayable.ConnectInput(1, playable, 0);
                BaseMixerPlayable.SetInputWeight(1, 0f);
                return;
            }
            LayerMixerPlayable.ConnectInput(layerIndex, playable, 0);
            LayerMixerPlayable.SetInputWeight(layerIndex, 0f);
        }

        /// <summary>Sets a layer's blend weight.</summary>
        /// <param name="layerIndex">The layer index.</param>
        /// <param name="weight">The blend weight, clamped from zero to one.</param>
        public void SetLayerWeight(int layerIndex, float weight)
        {
            if (!Graph.IsValid() || layerIndex < 0 || layerIndex >= LayerCount)
            {
                return;
            }
            weight = Mathf.Clamp01(weight);
            if (layerIndex == 0)
            {
                BaseMixerPlayable.SetInputWeight(0, 1f - weight);
                BaseMixerPlayable.SetInputWeight(1, weight);
                return;
            }
            LayerMixerPlayable.SetInputWeight(layerIndex, weight);
        }

        /// <summary>Applies a layer's mask and blend mode to the graph.</summary>
        /// <param name="layerIndex">The layer index.</param>
        private void ApplyLayerSettings(int layerIndex)
        {
            if (!Graph.IsValid() || layerIndex < 0 || layerIndex >= LayerCount)
            {
                return;
            }
            var layer = Layers[layerIndex];
            if (layerIndex == 0)
            {
                if ((layer.Mask != null || layer.Additive) && !_warnedAboutLayerZeroSettings)
                {
                    _warnedAboutLayerZeroSettings = true;
                    Debug.LogWarning("Layer 0 is the full-body layer blended with the Animator controller, so its Mask and Additive settings are ignored. Put masked or additive clips on layer 1 or above.", this);
                }
                return;
            }
            var input = (uint)layerIndex;
            if (layer.Mask != null)
            {
                LayerMixerPlayable.SetLayerMaskFromAvatarMask(input, layer.Mask);
            }
            LayerMixerPlayable.SetLayerAdditive(input, layer.Additive);
        }

        /// <summary>Sets and applies a layer's avatar mask.</summary>
        /// <param name="layerIndex">The layer index.</param>
        /// <param name="mask">The avatar mask.</param>
        public void SetLayerMask(int layerIndex, AvatarMask mask)
        {
            if (layerIndex < 0 || layerIndex >= LayerCount)
            {
                throw new Exception("Layer index out of range");
            }
            Layers[layerIndex].Mask = mask;
            ApplyLayerSettings(layerIndex);
        }

        /// <summary>Sets whether a layer uses additive blending.</summary>
        /// <param name="layerIndex">The layer index.</param>
        /// <param name="additive">Whether to use additive blending.</param>
        public void SetLayerAdditive(int layerIndex, bool additive)
        {
            if (layerIndex < 0 || layerIndex >= LayerCount)
            {
                throw new Exception("Layer index out of range");
            }
            Layers[layerIndex].Additive = additive;
            ApplyLayerSettings(layerIndex);
        }
    }
}
