using System;
using UnityEngine;

namespace TriLibCore.LegacyHumanoidPlayer
{
    /// <summary>Converts legacy animation clips into humanoid animation curves.</summary>
    public static class HumanRetargeter
    {
        /// <summary>The default bake sample rate, in frames per second.</summary>
        public const float DefaultSampleRate = 60f;

        private static int[] _mirrorMap;
        private static float[] _mirrorSign;

        /// <summary>Converts a legacy clip using the default root-motion settings.</summary>
        /// <param name="sourceGameObject">The animated source object.</param>
        /// <param name="root">The source skeleton root.</param>
        /// <param name="avatar">The humanoid avatar used to read poses.</param>
        /// <param name="legacyAnimationClip">The legacy clip to convert.</param>
        /// <param name="extractRootMotion">Whether to extract root motion.</param>
        /// <param name="sampleRate">The bake sample rate.</param>
        /// <returns>A populated clip builder, or null when the input is invalid.</returns>
        public static HumanoidClipBuilder ConvertLegacyIntoHumanoidAnimationClip(GameObject sourceGameObject, Transform root, Avatar avatar, AnimationClip legacyAnimationClip, bool extractRootMotion = false, float sampleRate = DefaultSampleRate)
        {
            return ConvertLegacyIntoHumanoidAnimationClip(sourceGameObject, root, avatar, legacyAnimationClip, RootMotionSettings.Default, extractRootMotion, sampleRate);
        }

        /// <summary>Converts a legacy clip into humanoid curves.</summary>
        /// <param name="sourceGameObject">The animated source object.</param>
        /// <param name="root">The source skeleton root.</param>
        /// <param name="avatar">The humanoid avatar used to read poses.</param>
        /// <param name="legacyAnimationClip">The legacy clip to convert.</param>
        /// <param name="rootMotionSettings">The root-motion extraction settings.</param>
        /// <param name="extractRootMotion">Whether to extract root motion.</param>
        /// <param name="sampleRate">The bake sample rate.</param>
        /// <param name="additiveReferencePose">The optional additive reference pose.</param>
        /// <param name="mirror">Whether to mirror the baked pose.</param>
        /// <returns>A populated clip builder, or null when the input is invalid.</returns>
        public static HumanoidClipBuilder ConvertLegacyIntoHumanoidAnimationClip(
            GameObject sourceGameObject,
            Transform root,
            Avatar avatar,
            AnimationClip legacyAnimationClip,
            RootMotionSettings rootMotionSettings,
            bool extractRootMotion = false,
            float sampleRate = DefaultSampleRate,
            AdditiveReferencePose additiveReferencePose = default,
            bool mirror = false)
        {
            if (sourceGameObject == null || legacyAnimationClip == null || avatar == null || !avatar.isHuman)
            {
                return null;
            }
            var wasActive = sourceGameObject.activeSelf;
            if (!wasActive)
            {
                sourceGameObject.SetActive(true);
            }
            try
            {
                if (!sourceGameObject.activeInHierarchy)
                {
                    Debug.LogWarning($"GameObject [{sourceGameObject.name}] is still inactive because a parent is deactivated, so AnimationClip [{legacyAnimationClip.name}] will bake to a static pose.");
                }
                var humanScale = HumanAvatarUtility.GetHumanScale(sourceGameObject, avatar);
                if (humanScale <= 0f)
                {
                    humanScale = 1f;
                }
                var referencePose = BakeReferencePose(sourceGameObject, root, avatar, humanScale, rootMotionSettings, extractRootMotion, sampleRate, additiveReferencePose, mirror);
                // Bake the source clip and subtract the reference pose when producing additive data.
                var builder = Bake(sourceGameObject, root, avatar, legacyAnimationClip, humanScale, rootMotionSettings, extractRootMotion, sampleRate, referencePose, mirror);
                if (builder != null && referencePose != null)
                {
                    builder.IsAdditive = true;
                }
                return builder;
            }
            finally
            {
                if (!wasActive)
                {
                    sourceGameObject.SetActive(false);
                }
            }
        }

        /// <summary>Gets copies of the muscle mirroring index and sign tables.</summary>
        /// <param name="indices">Receives each muscle's mirrored index.</param>
        /// <param name="signs">Receives each mirrored muscle's value multiplier.</param>
        internal static void GetMuscleMirrorTable(out int[] indices, out float[] signs)
        {
            EnsureMirrorMap();
            indices = (int[])_mirrorMap.Clone();
            signs = (float[])_mirrorSign.Clone();
        }

        /// <summary>Calculates linear tangents for a sampled curve.</summary>
        /// <param name="animationCurve">The keyframes to update.</param>
        private static void SetTangents(Keyframe[] animationCurve)
        {
            if (animationCurve.Length < 2)
            {
                return;
            }
            var beginKey = animationCurve[0];
            beginKey.inTangent = 0f;
            beginKey.outTangent = 0f;
            animationCurve[0] = beginKey;
            var endKey = animationCurve[animationCurve.Length - 1];
            endKey.inTangent = 0f;
            endKey.outTangent = 0f;
            animationCurve[animationCurve.Length - 1] = endKey;
            for (var i = 1; i < animationCurve.Length - 1; i++)
            {
                var thisKey = animationCurve[i];
                var prevKey = animationCurve[i - 1];
                var nextKey = animationCurve[i + 1];
                thisKey.inTangent = GetInTangentLinear(thisKey, prevKey);
                thisKey.outTangent = GetOutTangentLinear(nextKey, thisKey);
                animationCurve[i] = thisKey;
            }
        }

        /// <summary>Calculates the linear tangent entering a keyframe.</summary>
        /// <param name="thisKey">The current keyframe.</param>
        /// <param name="prevKey">The preceding keyframe.</param>
        /// <returns>The tangent, or zero when the time interval is invalid.</returns>
        private static float GetInTangentLinear(Keyframe thisKey, Keyframe prevKey)
        {
            var prevTimeDiff = thisKey.time - prevKey.time;
            var inTangent = thisKey.value - prevKey.value;
            inTangent /= prevTimeDiff;
            if (float.IsNaN(inTangent) || float.IsInfinity(inTangent))
            {
                inTangent = 0f;
            }
            return inTangent;
        }

        /// <summary>Calculates the linear tangent leaving a keyframe.</summary>
        /// <param name="nextKey">The following keyframe.</param>
        /// <param name="thisKey">The current keyframe.</param>
        /// <returns>The tangent, or zero when the time interval is invalid.</returns>
        private static float GetOutTangentLinear(Keyframe nextKey, Keyframe thisKey)
        {
            var nextTimeDiff = nextKey.time - thisKey.time;
            var outTangent = nextKey.value - thisKey.value;
            outTangent /= nextTimeDiff;
            if (float.IsNaN(outTangent) || float.IsInfinity(outTangent))
            {
                outTangent = 0f;
            }
            return outTangent;
        }

        private static void EnsureMirrorMap()
        {
            if (_mirrorMap != null)
            {
                return;
            }
            var names = HumanTrait.MuscleName;
            _mirrorMap = new int[names.Length];
            _mirrorSign = new float[names.Length];
            for (var i = 0; i < names.Length; i++)
            {
                _mirrorMap[i] = i;
                _mirrorSign[i] = 1f;
                var name = names[i];
                if (name.StartsWith("Left "))
                {
                    var opposite = Array.IndexOf(names, "Right " + name.Substring(5));
                    if (opposite >= 0)
                    {
                        _mirrorMap[i] = opposite;
                    }
                }
                else if (name.StartsWith("Right "))
                {
                    var opposite = Array.IndexOf(names, "Left " + name.Substring(6));
                    if (opposite >= 0)
                    {
                        _mirrorMap[i] = opposite;
                    }
                }
                else if (name.Contains("Left-Right"))
                {
                    _mirrorSign[i] = -1f;
                }
            }
        }

        private static float[] BakeReferencePose(
            GameObject sourceGameObject,
            Transform root,
            Avatar avatar,
            float humanScale,
            RootMotionSettings settings,
            bool extractRootMotion,
            float sampleRate,
            AdditiveReferencePose additiveReferencePose,
            bool mirror)
        {
            if (!additiveReferencePose.IsSet)
            {
                return null;
            }
            var referenceBuilder = Bake(sourceGameObject, root, avatar, additiveReferencePose.Clip, humanScale, settings, extractRootMotion, sampleRate, null, mirror);
            if (referenceBuilder == null)
            {
                return null;
            }
            var reference = referenceBuilder.Build();
            try
            {
                var time = additiveReferencePose.GetTime();
                var pose = new float[HumanRetargeterInfo.LocalRotationWCurveMuscleIndex + 1];
                for (var i = 0; i < pose.Length; i++)
                {
                    pose[i] = reference.Evaluate(i, time);
                }
                return pose;
            }
            finally
            {
                reference.Dispose();
            }
        }

        private static void SubtractReferencePose(Keyframe[][] curves, float[] referencePose, int frameCount)
        {
            for (var m = 0; m < HumanRetargeterInfo.LocalPositionZCurveMuscleIndex + 1; m++)
            {
                var curve = curves[m];
                var reference = referencePose[m];
                for (var frameIndex = 0; frameIndex < frameCount; frameIndex++)
                {
                    var key = curve[frameIndex];
                    key.value -= reference;
                    curve[frameIndex] = key;
                }
            }
            var referenceRotation = new Quaternion(
                referencePose[HumanRetargeterInfo.LocalRotationXCurveMuscleIndex],
                referencePose[HumanRetargeterInfo.LocalRotationYCurveMuscleIndex],
                referencePose[HumanRetargeterInfo.LocalRotationZCurveMuscleIndex],
                referencePose[HumanRetargeterInfo.LocalRotationWCurveMuscleIndex]);
            referenceRotation = Normalize(referenceRotation);
            var inverseReference = Quaternion.Inverse(referenceRotation);
            var xCurve = curves[HumanRetargeterInfo.LocalRotationXCurveMuscleIndex];
            var yCurve = curves[HumanRetargeterInfo.LocalRotationYCurveMuscleIndex];
            var zCurve = curves[HumanRetargeterInfo.LocalRotationZCurveMuscleIndex];
            var wCurve = curves[HumanRetargeterInfo.LocalRotationWCurveMuscleIndex];
            for (var frameIndex = 0; frameIndex < frameCount; frameIndex++)
            {
                var delta = inverseReference * new Quaternion(xCurve[frameIndex].value, yCurve[frameIndex].value, zCurve[frameIndex].value, wCurve[frameIndex].value);
                SetValue(xCurve, frameIndex, delta.x);
                SetValue(yCurve, frameIndex, delta.y);
                SetValue(zCurve, frameIndex, delta.z);
                SetValue(wCurve, frameIndex, delta.w);
            }
        }

        private static Quaternion Normalize(Quaternion q)
        {
            var lengthSquared = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
            if (lengthSquared <= 1e-8f)
            {
                return Quaternion.identity;
            }
            var inverseLength = 1f / Mathf.Sqrt(lengthSquared);
            return new Quaternion(q.x * inverseLength, q.y * inverseLength, q.z * inverseLength, q.w * inverseLength);
        }

        private static void SetValue(Keyframe[] curve, int frameIndex, float value)
        {
            var key = curve[frameIndex];
            key.value = value;
            curve[frameIndex] = key;
        }

        private static HumanoidClipBuilder Bake(
            GameObject sourceGameObject,
            Transform root,
            Avatar avatar,
            AnimationClip legacyAnimationClip,
            float humanScale,
            RootMotionSettings settings,
            bool extractRootMotion,
            float sampleRate,
            float[] referencePose,
            bool mirror)
        {
            if (mirror)
            {
                EnsureMirrorMap();
            }
            var mirrorMap = _mirrorMap;
            var mirrorSign = _mirrorSign;
            using (var humanPoseHandler = new HumanPoseHandler(avatar, root))
            {
                var humanPose = new HumanPose();
                var builder = new HumanoidClipBuilder(extractRootMotion)
                {
                    Name = legacyAnimationClip.name,
                    Length = legacyAnimationClip.length,
                    WrapMode = legacyAnimationClip.wrapMode
                };
                var frameCount = Mathf.Max(2, Mathf.RoundToInt(legacyAnimationClip.length * sampleRate) + 1);
                var lastFrameIndex = frameCount - 1;
                var curveCount = HumanRetargeterInfo.MuscleCurvesCount + (extractRootMotion ? HumanRetargeterInfo.AdditiveCurvesWithRootMotionCount : HumanRetargeterInfo.AdditiveCurvesCount);
                var curves = new Keyframe[curveCount][];
                for (var m = 0; m < curveCount; m++)
                {
                    curves[m] = new Keyframe[frameCount];
                }
                legacyAnimationClip.SampleAnimation(sourceGameObject, 0f);
                var initialRootPosition = root.localPosition;
                var initialRootRotation = root.localRotation;
                var rootAngle = 0f;
                var rootAngleOrigin = 0f;
                var firstBodyPosition = Vector3.zero;
                var firstRootPosition = Vector3.zero;
                var firstRootAngle = 0f;
                var lastRootPosition = Vector3.zero;
                var lastRootAngle = 0f;
                for (var frameIndex = 0; frameIndex < frameCount; frameIndex++)
                {
                    var t = legacyAnimationClip.length * frameIndex / lastFrameIndex;
                    legacyAnimationClip.SampleAnimation(sourceGameObject, t);
                    humanPoseHandler.GetHumanPose(ref humanPose);
                    for (var m = 0; m < HumanRetargeterInfo.MuscleCurvesCount; m++)
                    {
                        curves[m][frameIndex] = mirror ? new Keyframe(t, humanPose.muscles[mirrorMap[m]] * mirrorSign[m]) : new Keyframe(t, humanPose.muscles[m]);
                    }
                    var rootDeltaRotation = root.localRotation * Quaternion.Inverse(initialRootRotation);
                    var rootDeltaPosition = (root.localPosition - initialRootPosition) / humanScale;
                    var bodyPosition = rootDeltaRotation * humanPose.bodyPosition + rootDeltaPosition;
                    var bodyRotation = rootDeltaRotation * humanPose.bodyRotation;
                    if (mirror)
                    {
                        bodyPosition.x = -bodyPosition.x;
                        bodyRotation = new Quaternion(bodyRotation.x, -bodyRotation.y, -bodyRotation.z, bodyRotation.w);
                    }
                    var bodyLocalPosition = bodyPosition;
                    var bodyLocalRotation = bodyRotation;
                    if (extractRootMotion)
                    {
                        if (settings.RotationBakeIntoPose)
                        {
                            rootAngle = 0f;
                        }
                        else
                        {
                            var groundedRotation = Quaternion.FromToRotation(bodyRotation * Vector3.up, Vector3.up) * bodyRotation;
                            var sampledAngle = groundedRotation.eulerAngles.y;
                            rootAngle = frameIndex == 0 ? sampledAngle : rootAngle + Mathf.DeltaAngle(rootAngle, sampledAngle);
                        }
                        if (frameIndex == 0)
                        {
                            rootAngleOrigin = settings.RotationBasedUpon == RootRotationReference.Original ? rootAngle : 0f;
                            firstBodyPosition = bodyPosition;
                        }
                        var xzOrigin = settings.PositionXZBasedUpon == RootPositionReference.Original ? firstBodyPosition : Vector3.zero;
                        var yOrigin = settings.PositionYBasedUpon == RootPositionReference.Original ? firstBodyPosition.y : 0f;
                        var rootPosition = new Vector3(
                            settings.PositionXZBakeIntoPose ? 0f : bodyPosition.x - xzOrigin.x,
                            settings.PositionYBakeIntoPose ? 0f : bodyPosition.y - yOrigin,
                            settings.PositionXZBakeIntoPose ? 0f : bodyPosition.z - xzOrigin.z);
                        var appliedRootAngle = rootAngle - rootAngleOrigin + settings.RotationOffset;
                        rootPosition.y += settings.PositionYOffset / humanScale;
                        var inverseRootRotation = Quaternion.Euler(0f, -appliedRootAngle, 0f);
                        bodyLocalPosition = inverseRootRotation * (bodyPosition - rootPosition);
                        bodyLocalRotation = inverseRootRotation * bodyRotation;
                        if (frameIndex == 0)
                        {
                            firstRootPosition = rootPosition;
                            firstRootAngle = appliedRootAngle;
                        }
                        lastRootPosition = rootPosition;
                        lastRootAngle = appliedRootAngle;
                        curves[HumanRetargeterInfo.RootMotionPosXCurveMuscleIndex][frameIndex] = new Keyframe(t, rootPosition.x);
                        curves[HumanRetargeterInfo.RootMotionPosYCurveMuscleIndex][frameIndex] = new Keyframe(t, rootPosition.y);
                        curves[HumanRetargeterInfo.RootMotionPosZCurveMuscleIndex][frameIndex] = new Keyframe(t, rootPosition.z);
                        curves[HumanRetargeterInfo.RootMotionAngleYCurveMuscleIndex][frameIndex] = new Keyframe(t, appliedRootAngle);
                    }
                    curves[HumanRetargeterInfo.LocalPositionXCurveMuscleIndex][frameIndex] = new Keyframe(t, bodyLocalPosition.x);
                    curves[HumanRetargeterInfo.LocalPositionYCurveMuscleIndex][frameIndex] = new Keyframe(t, bodyLocalPosition.y);
                    curves[HumanRetargeterInfo.LocalPositionZCurveMuscleIndex][frameIndex] = new Keyframe(t, bodyLocalPosition.z);
                    curves[HumanRetargeterInfo.LocalRotationXCurveMuscleIndex][frameIndex] = new Keyframe(t, bodyLocalRotation.x);
                    curves[HumanRetargeterInfo.LocalRotationYCurveMuscleIndex][frameIndex] = new Keyframe(t, bodyLocalRotation.y);
                    curves[HumanRetargeterInfo.LocalRotationZCurveMuscleIndex][frameIndex] = new Keyframe(t, bodyLocalRotation.z);
                    curves[HumanRetargeterInfo.LocalRotationWCurveMuscleIndex][frameIndex] = new Keyframe(t, bodyLocalRotation.w);
                }
                if (extractRootMotion)
                {
                    builder.RootMotionLoopDisplacement = lastRootPosition - firstRootPosition;
                    builder.RootMotionLoopAngle = lastRootAngle - firstRootAngle;
                }
                if (referencePose != null)
                {
                    SubtractReferencePose(curves, referencePose, frameCount);
                }
                for (var i = 0; i < curves.Length; i++)
                {
                    SetTangents(curves[i]);
                }
                for (var m = 0; m < curveCount; m++)
                {
                    builder.SetCurve(m, curves[m]);
                }
                return builder;
            }
        }
    }
}
