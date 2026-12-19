using System;

namespace TriLibCore.LegacyHumanoidPlayer
{
    [Serializable]
    /// <summary>Controls how root motion is extracted from a legacy animation.</summary>
    public struct RootMotionSettings
    {
        /// <summary>Whether root rotation remains in the pose.</summary>
        public bool RotationBakeIntoPose;
        /// <summary>The reference used to extract root rotation.</summary>
        public RootRotationReference RotationBasedUpon;
        /// <summary>The root rotation offset, in degrees.</summary>
        public float RotationOffset;
        /// <summary>Whether vertical root motion remains in the pose.</summary>
        public bool PositionYBakeIntoPose;
        /// <summary>The reference used to extract vertical root position.</summary>
        public RootPositionReference PositionYBasedUpon;
        /// <summary>The vertical root-position offset.</summary>
        public float PositionYOffset;
        /// <summary>Whether horizontal root motion remains in the pose.</summary>
        public bool PositionXZBakeIntoPose;
        /// <summary>The reference used to extract horizontal root position.</summary>
        public RootPositionReference PositionXZBasedUpon;

        /// <summary>Gets the default root-motion extraction settings.</summary>
        public static RootMotionSettings Default => new RootMotionSettings
        {
            RotationBakeIntoPose = false,
            RotationBasedUpon = RootRotationReference.BodyOrientation,
            RotationOffset = 0f,
            PositionYBakeIntoPose = true,
            PositionYBasedUpon = RootPositionReference.CenterOfMass,
            PositionYOffset = 0f,
            PositionXZBakeIntoPose = false,
            PositionXZBasedUpon = RootPositionReference.CenterOfMass
        };
    }
}
