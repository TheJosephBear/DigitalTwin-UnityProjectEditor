using System;
using UnityEngine;

namespace TriLibCore.LegacyHumanoidPlayer
{
    [Serializable]
    /// <summary>Defines a layer used to play retargeted legacy animations.</summary>
    public struct LegacyAnimationLayer
    {
        /// <summary>The layer name.</summary>
        public string Name;
        /// <summary>The avatar mask applied to the layer.</summary>
        public AvatarMask Mask;
        /// <summary>Whether the layer uses additive blending.</summary>
        public bool Additive;
    }
}
