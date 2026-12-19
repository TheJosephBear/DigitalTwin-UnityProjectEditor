using System;
using Unity.Collections;
using UnityEngine;

namespace TriLibCore.LegacyHumanoidPlayer
{
    /// <summary>Stores packed humanoid animation curves in native arrays.</summary>
    public sealed class HumanoidClipData : IDisposable
    {
        private NativeArray<HumanoidKeyframe> _keys;
        private NativeArray<int> _curveStarts;

        /// <summary>Gets or sets the clip name.</summary>
        public string Name { get; set; }
        /// <summary>Gets the clip length, in seconds.</summary>
        public float Length { get; }
        /// <summary>Gets or sets the clip wrap mode.</summary>
        public WrapMode WrapMode { get; set; }
        /// <summary>Gets or sets the normalized cycle offset.</summary>
        public float CycleOffset { get; set; }
        /// <summary>Gets whether the clip contains root motion.</summary>
        public bool HasRootMotion { get; }
        /// <summary>Gets whether the clip is additive.</summary>
        public bool IsAdditive { get; }
        /// <summary>Gets or sets the curve interpolation mode.</summary>
        public HumanoidCurveInterpolation Interpolation { get; set; }
        /// <summary>Gets the root-motion displacement over one loop.</summary>
        public Vector3 RootMotionLoopDisplacement { get; }
        /// <summary>Gets the root-motion rotation, in degrees, over one loop.</summary>
        public float RootMotionLoopAngle { get; }
        /// <summary>Gets whether the native data has been allocated.</summary>
        public bool IsCreated => _keys.IsCreated;
        /// <summary>Gets the number of curves.</summary>
        internal int CurveCount => _curveStarts.IsCreated ? _curveStarts.Length - 1 : 0;
        /// <summary>Gets the packed keyframes.</summary>
        internal NativeArray<HumanoidKeyframe> Keys => _keys;
        /// <summary>Gets the start offset of each curve.</summary>
        internal NativeArray<int> CurveStarts => _curveStarts;

        internal HumanoidClipData(
            NativeArray<HumanoidKeyframe> keys,
            NativeArray<int> curveStarts,
            string name,
            float length,
            WrapMode wrapMode,
            float cycleOffset,
            bool isAdditive,
            bool hasRootMotion,
            Vector3 rootMotionLoopDisplacement,
            float rootMotionLoopAngle,
            HumanoidCurveInterpolation interpolation)
        {
            _keys = keys;
            _curveStarts = curveStarts;
            Name = name;
            Length = length;
            WrapMode = wrapMode;
            CycleOffset = cycleOffset;
            IsAdditive = isAdditive;
            HasRootMotion = hasRootMotion;
            RootMotionLoopDisplacement = rootMotionLoopDisplacement;
            RootMotionLoopAngle = rootMotionLoopAngle;
            Interpolation = interpolation;
        }

        /// <summary>Evaluates a curve at the specified time.</summary>
        /// <param name="curveIndex">The curve index.</param>
        /// <param name="time">The sample time, in seconds.</param>
        /// <returns>The evaluated value.</returns>
        internal float Evaluate(int curveIndex, float time)
        {
            return HumanoidCurveEvaluator.Evaluate(_keys, _curveStarts, curveIndex, time, Interpolation);
        }

        /// <summary>Releases the native arrays owned by this clip.</summary>
        public void Dispose()
        {
            if (_keys.IsCreated)
            {
                _keys.Dispose();
            }
            if (_curveStarts.IsCreated)
            {
                _curveStarts.Dispose();
            }
        }
    }
}
