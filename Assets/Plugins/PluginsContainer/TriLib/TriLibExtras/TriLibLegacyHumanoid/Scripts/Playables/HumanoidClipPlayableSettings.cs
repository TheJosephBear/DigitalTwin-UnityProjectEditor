using System;
using UnityEngine;

namespace TriLibCore.LegacyHumanoidPlayer
{
    [Serializable]
    /// <summary>Controls how a humanoid clip playable samples and applies a clip.</summary>
    public struct HumanoidClipPlayableSettings
    {
        /// <summary>The scale applied to body-position curves.</summary>
        public Vector3 PositionScale;
        /// <summary>The scale applied to extracted root motion.</summary>
        public float RootScale;
        /// <summary>The source of playback time.</summary>
        public HumanoidClipTimeSource TimeSource;
        /// <summary>Whether the playable disposes the clip when it is destroyed.</summary>
        public bool OwnsClip;

        /// <summary>Gets the default playable settings.</summary>
        public static HumanoidClipPlayableSettings Default => new HumanoidClipPlayableSettings
        {
            PositionScale = Vector3.one,
            RootScale = 1f,
            TimeSource = HumanoidClipTimeSource.Playable,
            OwnsClip = false
        };
    }
}
