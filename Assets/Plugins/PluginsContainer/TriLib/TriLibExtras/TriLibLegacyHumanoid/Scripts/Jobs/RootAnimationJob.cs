using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;

namespace TriLibCore.LegacyHumanoidPlayer
{
    /// <summary>Applies extracted root motion to an animation stream.</summary>
    internal struct RootAnimationJob : IAnimationJob
    {
        [ReadOnly]
        /// <summary>The packed curve keyframes.</summary>
        public NativeArray<HumanoidKeyframe> Keys;
        [ReadOnly]
        /// <summary>The start offset of each curve.</summary>
        public NativeArray<int> CurveStarts;
        /// <summary>The curve interpolation mode.</summary>
        public HumanoidCurveInterpolation Interpolation;
        /// <summary>Whether the clip contains root motion.</summary>
        public bool HasRootMotion;
        /// <summary>The avatar's human scale.</summary>
        public float HumanScale;
        /// <summary>The user-defined root-motion scale.</summary>
        public float Scale;
        /// <summary>The root displacement over one loop.</summary>
        public Vector3 LoopDisplacement;
        /// <summary>The root rotation, in degrees, over one loop.</summary>
        public float LoopAngle;
        /// <summary>The previous sample time, in seconds.</summary>
        public float PreviousTime;
        /// <summary>The current sample time, in seconds.</summary>
        public float Time;
        /// <summary>Whether playback crossed the loop boundary.</summary>
        public bool Looped;

        /// <summary>Leaves the humanoid pose unchanged.</summary>
        /// <param name="stream">The animation stream.</param>
        public void ProcessAnimation(AnimationStream stream)
        {

        }

        /// <summary>Applies root velocity and angular velocity to an animation stream.</summary>
        /// <param name="stream">The animation stream to modify.</param>
        public void ProcessRootMotion(AnimationStream stream)
        {
            if (!HasRootMotion || !Keys.IsCreated)
            {
                return;
            }
            var deltaTime = stream.deltaTime;
            if (deltaTime <= 0f)
            {
                stream.velocity = Vector3.zero;
                stream.angularVelocity = Vector3.zero;
                return;
            }
            var previousAngle = Evaluate(HumanRetargeterInfo.RootMotionAngleYCurveMuscleIndex, PreviousTime);
            var deltaPosition = EvaluatePosition(Time) - EvaluatePosition(PreviousTime);
            var deltaAngle = Evaluate(HumanRetargeterInfo.RootMotionAngleYCurveMuscleIndex, Time) - previousAngle;
            if (Looped)
            {
                // Restore the displacement omitted when sample time wrapped to the clip start.
                deltaPosition += LoopDisplacement;
                deltaAngle += LoopAngle;
            }
            deltaPosition = Quaternion.Euler(0f, -previousAngle, 0f) * deltaPosition;
            stream.velocity = deltaPosition * (HumanScale * Scale / deltaTime);
            stream.angularVelocity = new Vector3(0f, deltaAngle * Mathf.Deg2Rad / deltaTime, 0f);
        }

        private Vector3 EvaluatePosition(float time)
        {
            return new Vector3(
                Evaluate(HumanRetargeterInfo.RootMotionPosXCurveMuscleIndex, time),
                Evaluate(HumanRetargeterInfo.RootMotionPosYCurveMuscleIndex, time),
                Evaluate(HumanRetargeterInfo.RootMotionPosZCurveMuscleIndex, time));
        }

        private float Evaluate(int curveIndex, float time)
        {
            return HumanoidCurveEvaluator.Evaluate(Keys, CurveStarts, curveIndex, time, Interpolation);
        }
    }
}
