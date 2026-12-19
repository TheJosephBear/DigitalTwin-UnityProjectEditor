using System.Runtime.InteropServices;
using UnityEngine;

namespace TriLibCore.LegacyHumanoidPlayer
{
    [StructLayout(LayoutKind.Sequential)]
    /// <summary>Represents a keyframe in a humanoid animation curve.</summary>
    internal struct HumanoidKeyframe
    {
        /// <summary>The keyframe time, in seconds.</summary>
        public float Time;
        /// <summary>The curve value at this keyframe.</summary>
        public float Value;
        /// <summary>The tangent entering this keyframe.</summary>
        public float InTangent;
        /// <summary>The tangent leaving this keyframe.</summary>
        public float OutTangent;

        /// <summary>Creates a humanoid keyframe.</summary>
        /// <param name="time">The keyframe time, in seconds.</param>
        /// <param name="value">The curve value.</param>
        /// <param name="inTangent">The incoming tangent.</param>
        /// <param name="outTangent">The outgoing tangent.</param>
        public HumanoidKeyframe(float time, float value, float inTangent = 0f, float outTangent = 0f)
        {
            Time = time;
            Value = value;
            InTangent = inTangent;
            OutTangent = outTangent;
        }

        /// <summary>Creates a humanoid keyframe from a Unity keyframe.</summary>
        /// <param name="keyframe">The source keyframe.</param>
        public HumanoidKeyframe(Keyframe keyframe)
        {
            Time = keyframe.time;
            Value = keyframe.value;
            InTangent = keyframe.inTangent;
            OutTangent = keyframe.outTangent;
        }
    }
}
