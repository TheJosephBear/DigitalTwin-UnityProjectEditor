namespace TriLibCore.LegacyHumanoidPlayer
{
    /// <summary>Defines the curve layout used by retargeted humanoid clips.</summary>
    internal static class HumanRetargeterInfo
    {
        /// <summary>The number of humanoid muscle curves.</summary>
        public const int MuscleCurvesCount = 95;
        /// <summary>The number of body transform curves.</summary>
        public const int AdditiveCurvesCount = 7;
        /// <summary>The number of body transform and root-motion curves.</summary>
        public const int AdditiveCurvesWithRootMotionCount = 11;
        /// <summary>The total curve count without root motion.</summary>
        public const int TotalCurvesCount = MuscleCurvesCount + AdditiveCurvesCount;
        /// <summary>The total curve count with root motion.</summary>
        public const int TotalCurvesWithRootMotionCount = MuscleCurvesCount + AdditiveCurvesWithRootMotionCount;

        /// <summary>The body-position X offset after the muscle curves.</summary>
        public const int LocalPositionXAdditiveIndex = 0;
        /// <summary>The body-position Y offset after the muscle curves.</summary>
        public const int LocalPositionYAdditiveIndex = 1;
        /// <summary>The body-position Z offset after the muscle curves.</summary>
        public const int LocalPositionZAdditiveIndex = 2;
        /// <summary>The body-rotation X offset after the muscle curves.</summary>
        public const int LocalRotationXAdditiveIndex = 3;
        /// <summary>The body-rotation Y offset after the muscle curves.</summary>
        public const int LocalRotationYAdditiveIndex = 4;
        /// <summary>The body-rotation Z offset after the muscle curves.</summary>
        public const int LocalRotationZAdditiveIndex = 5;
        /// <summary>The body-rotation W offset after the muscle curves.</summary>
        public const int LocalRotationWAdditiveIndex = 6;
        /// <summary>The root-position X offset after the muscle curves.</summary>
        public const int RootMotionPosXAdditiveIndex = 7;
        /// <summary>The root-position Y offset after the muscle curves.</summary>
        public const int RootMotionPosYAdditiveIndex = 8;
        /// <summary>The root-position Z offset after the muscle curves.</summary>
        public const int RootMotionPosZAdditiveIndex = 9;
        /// <summary>The root-rotation Y offset after the muscle curves.</summary>
        public const int RootMotionAngleYAdditiveIndex = 10;

        /// <summary>The body-position X curve index.</summary>
        public const int LocalPositionXCurveMuscleIndex = MuscleCurvesCount + LocalPositionXAdditiveIndex;
        /// <summary>The body-position Y curve index.</summary>
        public const int LocalPositionYCurveMuscleIndex = MuscleCurvesCount + LocalPositionYAdditiveIndex;
        /// <summary>The body-position Z curve index.</summary>
        public const int LocalPositionZCurveMuscleIndex = MuscleCurvesCount + LocalPositionZAdditiveIndex;
        /// <summary>The body-rotation X curve index.</summary>
        public const int LocalRotationXCurveMuscleIndex = MuscleCurvesCount + LocalRotationXAdditiveIndex;
        /// <summary>The body-rotation Y curve index.</summary>
        public const int LocalRotationYCurveMuscleIndex = MuscleCurvesCount + LocalRotationYAdditiveIndex;
        /// <summary>The body-rotation Z curve index.</summary>
        public const int LocalRotationZCurveMuscleIndex = MuscleCurvesCount + LocalRotationZAdditiveIndex;
        /// <summary>The body-rotation W curve index.</summary>
        public const int LocalRotationWCurveMuscleIndex = MuscleCurvesCount + LocalRotationWAdditiveIndex;
        /// <summary>The root-position X curve index.</summary>
        public const int RootMotionPosXCurveMuscleIndex = MuscleCurvesCount + RootMotionPosXAdditiveIndex;
        /// <summary>The root-position Y curve index.</summary>
        public const int RootMotionPosYCurveMuscleIndex = MuscleCurvesCount + RootMotionPosYAdditiveIndex;
        /// <summary>The root-position Z curve index.</summary>
        public const int RootMotionPosZCurveMuscleIndex = MuscleCurvesCount + RootMotionPosZAdditiveIndex;
        /// <summary>The root-rotation Y curve index.</summary>
        public const int RootMotionAngleYCurveMuscleIndex = MuscleCurvesCount + RootMotionAngleYAdditiveIndex;
    }
}
