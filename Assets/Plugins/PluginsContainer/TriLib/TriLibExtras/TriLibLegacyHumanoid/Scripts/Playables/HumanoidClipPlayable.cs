using System;
using UnityEngine;
using UnityEngine.Playables;

namespace TriLibCore.LegacyHumanoidPlayer
{
    /// <summary>Creates playables that play retargeted humanoid clips in any playable graph.</summary>
    public static class HumanoidClipPlayable
    {
        /// <summary>Creates a playable for a humanoid clip using the default settings.</summary>
        /// <param name="graph">The graph that owns the playable.</param>
        /// <param name="humanoidAnimationClip">The clip to play. It must stay allocated while the playable exists.</param>
        /// <param name="animator">The destination Humanoid animator.</param>
        /// <returns>A playable with one animation output.</returns>
        public static ScriptPlayable<LegacyAsHumanoidBehaviour> Create(PlayableGraph graph, HumanoidClipData humanoidAnimationClip, Animator animator)
        {
            return Create(graph, humanoidAnimationClip, animator, HumanoidClipPlayableSettings.Default);
        }

        /// <summary>Creates a playable for a humanoid clip.</summary>
        /// <param name="graph">The graph that owns the playable.</param>
        /// <param name="humanoidAnimationClip">The clip to play. It must stay allocated while the playable exists.</param>
        /// <param name="animator">The destination Humanoid animator.</param>
        /// <param name="settings">The playback settings.</param>
        /// <returns>A playable with one animation output.</returns>
        public static ScriptPlayable<LegacyAsHumanoidBehaviour> Create(PlayableGraph graph, HumanoidClipData humanoidAnimationClip, Animator animator, HumanoidClipPlayableSettings settings)
        {
            if (!graph.IsValid())
            {
                throw new ArgumentException("The playable graph is not valid.", nameof(graph));
            }
            if (humanoidAnimationClip == null || !humanoidAnimationClip.IsCreated)
            {
                throw new ArgumentException("The humanoid clip is missing or has been disposed.", nameof(humanoidAnimationClip));
            }
            if (animator == null)
            {
                throw new ArgumentNullException(nameof(animator));
            }
            if (!animator.isHuman)
            {
                Debug.LogWarning($"Animator [{animator.name}] has no Humanoid Avatar, so clip [{humanoidAnimationClip.Name}] will not affect it.", animator);
            }
            var scriptPlayable = ScriptPlayable<LegacyAsHumanoidBehaviour>.Create(graph, 1);
            scriptPlayable.GetBehaviour().Initialize(animator, humanoidAnimationClip, settings);
            return scriptPlayable;
        }
    }
}
