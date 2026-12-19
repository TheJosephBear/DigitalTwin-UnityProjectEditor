namespace TriLibCore.LegacyHumanoidPlayer
{
    /// <summary>Defines how values between humanoid keyframes are interpolated.</summary>
    public enum HumanoidCurveInterpolation
    {
        /// <summary>Interpolates values linearly.</summary>
        Linear = 0,
        /// <summary>Interpolates values with keyframe tangents.</summary>
        Hermite = 1
    }
}
