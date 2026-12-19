using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;

namespace TriLibCore.LegacyHumanoidPlayer
{
    /// <summary>Applies packed humanoid curves to an animation stream.</summary>
    internal struct HumanoidClipJob : IAnimationJob
    {
        [ReadOnly]
        /// <summary>The packed curve keyframes.</summary>
        public NativeArray<HumanoidKeyframe> Keys;
        [ReadOnly]
        /// <summary>The start offset of each curve.</summary>
        public NativeArray<int> CurveStarts;
        [ReadOnly]
        /// <summary>The handles for the humanoid muscles.</summary>
        public NativeArray<MuscleHandle> MuscleHandles;
        /// <summary>The curve interpolation mode.</summary>
        public HumanoidCurveInterpolation Interpolation;
        /// <summary>The scale applied to body-position curves.</summary>
        public Vector3 PositionScale;
        /// <summary>The sample time, in seconds.</summary>
        public float Time;

        /// <summary>Applies the humanoid pose to an animation stream.</summary>
        /// <param name="stream">The animation stream to modify.</param>
        public void ProcessAnimation(AnimationStream stream)
        {
            if (!stream.isHumanStream || !Keys.IsCreated)
            {
                return;
            }
            var human = stream.AsHuman();
            // Apply muscle curves before the body transform curves.
            for (var m = 0; m < HumanRetargeterInfo.MuscleCurvesCount; m++)
            {
                if (HasCurve(m))
                {
                    human.SetMuscle(MuscleHandles[m], Evaluate(m));
                }
            }
            var localPosition = human.bodyLocalPosition;
            if (HasCurve(HumanRetargeterInfo.LocalPositionXCurveMuscleIndex))
            {
                localPosition.x = Evaluate(HumanRetargeterInfo.LocalPositionXCurveMuscleIndex) * PositionScale.x;
            }
            if (HasCurve(HumanRetargeterInfo.LocalPositionYCurveMuscleIndex))
            {
                localPosition.y = Evaluate(HumanRetargeterInfo.LocalPositionYCurveMuscleIndex) * PositionScale.y;
            }
            if (HasCurve(HumanRetargeterInfo.LocalPositionZCurveMuscleIndex))
            {
                localPosition.z = Evaluate(HumanRetargeterInfo.LocalPositionZCurveMuscleIndex) * PositionScale.z;
            }
            human.bodyLocalPosition = localPosition;
            if (!HasCurve(HumanRetargeterInfo.LocalRotationWCurveMuscleIndex))
            {
                return;
            }
            var x = Evaluate(HumanRetargeterInfo.LocalRotationXCurveMuscleIndex);
            var y = Evaluate(HumanRetargeterInfo.LocalRotationYCurveMuscleIndex);
            var z = Evaluate(HumanRetargeterInfo.LocalRotationZCurveMuscleIndex);
            var w = Evaluate(HumanRetargeterInfo.LocalRotationWCurveMuscleIndex);
            var lengthSquared = x * x + y * y + z * z + w * w;
            // Normalize sampled rotations because curve interpolation can change quaternion length.
            if (lengthSquared > 1e-8f)
            {
                var inverseLength = 1f / Mathf.Sqrt(lengthSquared);
                human.bodyLocalRotation = new Quaternion(x * inverseLength, y * inverseLength, z * inverseLength, w * inverseLength);
            }
            else
            {
                human.bodyLocalRotation = Quaternion.identity;
            }
        }

        /// <summary>Leaves root motion unchanged; root motion is handled by <see cref="RootAnimationJob"/>.</summary>
        /// <param name="stream">The animation stream.</param>
        public void ProcessRootMotion(AnimationStream stream)
        {

        }

        private float Evaluate(int curveIndex)
        {
            return HumanoidCurveEvaluator.Evaluate(Keys, CurveStarts, curveIndex, Time, Interpolation);
        }

        private bool HasCurve(int curveIndex)
        {
            return curveIndex >= 0 && curveIndex + 1 < CurveStarts.Length && CurveStarts[curveIndex + 1] > CurveStarts[curveIndex];
        }
    }
}
