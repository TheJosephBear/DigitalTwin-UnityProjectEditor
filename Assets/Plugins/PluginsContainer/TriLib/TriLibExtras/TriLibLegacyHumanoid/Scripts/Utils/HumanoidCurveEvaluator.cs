using Unity.Collections;
using UnityEngine;

namespace TriLibCore.LegacyHumanoidPlayer
{
    /// <summary>Provides operations for evaluating and wrapping humanoid animation curves.</summary>
    internal static class HumanoidCurveEvaluator
    {
        /// <summary>Evaluates a packed animation curve at the specified time.</summary>
        /// <param name="keys">The packed keyframes for all curves.</param>
        /// <param name="curveStarts">The start offset of each curve in <paramref name="keys"/>.</param>
        /// <param name="curveIndex">The curve to evaluate.</param>
        /// <param name="time">The sample time, in seconds.</param>
        /// <param name="interpolation">The interpolation mode.</param>
        /// <returns>The evaluated value, or zero when the curve is unavailable.</returns>
        public static float Evaluate(NativeArray<HumanoidKeyframe> keys, NativeArray<int> curveStarts, int curveIndex, float time, HumanoidCurveInterpolation interpolation)
        {
            if (curveIndex < 0 || curveIndex + 1 >= curveStarts.Length)
            {
                return 0f;
            }
            var start = curveStarts[curveIndex];
            var count = curveStarts[curveIndex + 1] - start;
            if (count <= 0)
            {
                return 0f;
            }
            var first = keys[start];
            if (count == 1 || time <= first.Time)
            {
                return first.Value;
            }
            var last = keys[start + count - 1];
            if (time >= last.Time)
            {
                return last.Value;
            }
            var lo = 0;
            var hi = count - 1;
            while (hi - lo > 1)
            {
                var mid = (lo + hi) >> 1;
                if (keys[start + mid].Time <= time)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }
            var k0 = keys[start + lo];
            var k1 = keys[start + lo + 1];
            var span = k1.Time - k0.Time;
            if (span <= 0f)
            {
                return k0.Value;
            }
            var t = (time - k0.Time) / span;
            if (interpolation == HumanoidCurveInterpolation.Linear)
            {
                return k0.Value + (k1.Value - k0.Value) * t;
            }
            var t2 = t * t;
            var t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * k0.Value + (t3 - 2f * t2 + t) * span * k0.OutTangent + (t3 - t2) * span * k1.InTangent + (-2f * t3 + 3f * t2) * k1.Value;
        }

        /// <summary>Wraps a time value according to an animation wrap mode.</summary>
        /// <param name="time">The time to wrap.</param>
        /// <param name="length">The animation length.</param>
        /// <param name="wrapMode">The wrap mode to apply.</param>
        /// <returns>The wrapped time, or zero when <paramref name="length"/> is not positive.</returns>
        public static float Wrap(float time, float length, WrapMode wrapMode)
        {
            if (length <= 0f)
            {
                return 0f;
            }
            switch (wrapMode)
            {
                case WrapMode.Loop:
                    return Mathf.Repeat(time, length);
                case WrapMode.PingPong:
                    return Mathf.PingPong(time, length);
                default:
                    return Mathf.Clamp(time, 0f, length);
            }
        }
    }
}
