using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace TriLibCore.LegacyHumanoidPlayer
{
    /// <summary>Builds packed humanoid animation clip data from individual curves.</summary>
    public sealed class HumanoidClipBuilder
    {
        private readonly HumanoidKeyframe[][] _curves;

        /// <summary>Gets or sets the clip name.</summary>
        public string Name { get; set; }
        /// <summary>Gets or sets the clip length, in seconds.</summary>
        public float Length { get; set; }
        /// <summary>Gets or sets the clip wrap mode.</summary>
        public WrapMode WrapMode { get; set; } = WrapMode.Loop;
        /// <summary>Gets or sets the normalized cycle offset.</summary>
        public float CycleOffset { get; set; }
        /// <summary>Gets or sets whether the clip is additive.</summary>
        public bool IsAdditive { get; internal set; }
        /// <summary>Gets whether the clip contains root-motion curves.</summary>
        public bool HasRootMotion { get; }
        /// <summary>Gets or sets the root-motion displacement over one loop.</summary>
        public Vector3 RootMotionLoopDisplacement { get; internal set; }
        /// <summary>Gets or sets the root-motion rotation, in degrees, over one loop.</summary>
        public float RootMotionLoopAngle { get; internal set; }
        /// <summary>Gets or sets the curve interpolation mode.</summary>
        public HumanoidCurveInterpolation Interpolation { get; set; } = HumanoidCurveInterpolation.Linear;
        /// <summary>Gets the number of curves in the clip.</summary>
        internal int CurveCount => _curves.Length;

        /// <summary>Creates a clip builder.</summary>
        /// <param name="withRootMotion">Whether to allocate root-motion curves.</param>
        internal HumanoidClipBuilder(bool withRootMotion)
        {
            HasRootMotion = withRootMotion;
            _curves = new HumanoidKeyframe[withRootMotion ? HumanRetargeterInfo.TotalCurvesWithRootMotionCount : HumanRetargeterInfo.TotalCurvesCount][];
        }

        /// <summary>Assigns humanoid keyframes to a curve.</summary>
        /// <param name="curveIndex">The curve index.</param>
        /// <param name="keys">The keyframes, or null to clear the curve.</param>
        internal void SetCurve(int curveIndex, HumanoidKeyframe[] keys)
        {
            if (curveIndex < 0 || curveIndex >= _curves.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(curveIndex), curveIndex + " is outside the " + _curves.Length + " curves this clip holds.");
            }
            _curves[curveIndex] = keys;
        }

        /// <summary>Assigns Unity keyframes to a curve.</summary>
        /// <param name="curveIndex">The curve index.</param>
        /// <param name="keys">The keyframes, or null to clear the curve.</param>
        internal void SetCurve(int curveIndex, Keyframe[] keys)
        {
            if (keys == null)
            {
                SetCurve(curveIndex, (HumanoidKeyframe[])null);
                return;
            }
            var converted = new HumanoidKeyframe[keys.Length];
            for (var i = 0; i < keys.Length; i++)
            {
                converted[i] = new HumanoidKeyframe(keys[i]);
            }
            SetCurve(curveIndex, converted);
        }

        /// <summary>Assigns an animation curve.</summary>
        /// <param name="curveIndex">The curve index.</param>
        /// <param name="curve">The animation curve, or null to clear it.</param>
        internal void SetCurve(int curveIndex, AnimationCurve curve)
        {
            SetCurve(curveIndex, curve == null ? null : curve.keys);
        }

        /// <summary>Gets the keyframes assigned to a curve.</summary>
        /// <param name="curveIndex">The curve index.</param>
        /// <returns>The assigned keyframes, or null when the index is invalid or the curve is empty.</returns>
        internal HumanoidKeyframe[] GetCurve(int curveIndex)
        {
            return curveIndex >= 0 && curveIndex < _curves.Length ? _curves[curveIndex] : null;
        }

        /// <summary>Builds packed, native clip data.</summary>
        /// <param name="allocator">The allocator for the native arrays.</param>
        /// <returns>The built clip data. The caller must dispose it.</returns>
        public HumanoidClipData Build(Allocator allocator = Allocator.Persistent)
        {
            var totalKeys = 0;
            for (var i = 0; i < _curves.Length; i++)
            {
                if (_curves[i] != null)
                {
                    totalKeys += _curves[i].Length;
                }
            }
            var keys = new NativeArray<HumanoidKeyframe>(totalKeys, allocator);
            var curveStarts = new NativeArray<int>(_curves.Length + 1, allocator);
            var cursor = 0;
            for (var i = 0; i < _curves.Length; i++)
            {
                curveStarts[i] = cursor;
                var curve = _curves[i];
                if (curve == null || curve.Length == 0)
                {
                    continue;
                }
                if (!IsSortedByTime(curve))
                {
                    curve = (HumanoidKeyframe[])curve.Clone();
                    Array.Sort(curve, TimeComparer.Instance);
                }
                for (var k = 0; k < curve.Length; k++)
                {
                    keys[cursor++] = curve[k];
                }
            }
            curveStarts[_curves.Length] = cursor;
            return new HumanoidClipData(
                keys,
                curveStarts,
                Name,
                Length,
                WrapMode,
                CycleOffset,
                IsAdditive,
                HasRootMotion,
                RootMotionLoopDisplacement,
                RootMotionLoopAngle,
                Interpolation);
        }

        private static bool IsSortedByTime(HumanoidKeyframe[] curve)
        {
            for (var i = 1; i < curve.Length; i++)
            {
                if (curve[i].Time < curve[i - 1].Time)
                {
                    return false;
                }
            }
            return true;
        }

        private sealed class TimeComparer : IComparer<HumanoidKeyframe>
        {
            /// <summary>The shared comparer instance.</summary>
            public static readonly TimeComparer Instance = new TimeComparer();

            /// <summary>Compares keyframes by time.</summary>
            /// <param name="x">The first keyframe.</param>
            /// <param name="y">The second keyframe.</param>
            /// <returns>The relative ordering of the keyframes.</returns>
            public int Compare(HumanoidKeyframe x, HumanoidKeyframe y)
            {
                return x.Time.CompareTo(y.Time);
            }
        }
    }
}
