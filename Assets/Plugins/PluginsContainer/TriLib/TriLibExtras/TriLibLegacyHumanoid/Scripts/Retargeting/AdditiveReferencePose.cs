using System;
using UnityEngine;

namespace TriLibCore.LegacyHumanoidPlayer
{
    [Serializable]
    /// <summary>Identifies a frame used as the reference pose for an additive clip.</summary>
    public struct AdditiveReferencePose
    {
        /// <summary>The clip containing the reference pose.</summary>
        public AnimationClip Clip;
        /// <summary>The reference frame number.</summary>
        public float Frame;

        /// <summary>Gets whether a reference clip is assigned.</summary>
        internal bool IsSet => Clip != null;

        /// <summary>Gets the reference time in seconds.</summary>
        /// <returns>The clamped reference time, or zero when no clip is assigned.</returns>
        internal float GetTime()
        {
            if (Clip == null)
            {
                return 0f;
            }
            var frameRate = Clip.frameRate > 0f ? Clip.frameRate : 1f;
            return Mathf.Clamp(Frame / frameRate, 0f, Clip.length);
        }
    }
}
