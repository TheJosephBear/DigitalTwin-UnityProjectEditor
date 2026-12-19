using Unity.Collections;
using UnityEngine.Animations;

namespace TriLibCore.LegacyHumanoidPlayer
{
    /// <summary>Shares one native array of humanoid muscle handles between all clip playables.</summary>
    internal static class HumanoidMuscleHandleCache
    {
        private static NativeArray<MuscleHandle> _muscleHandles;
        private static int _referenceCount;

        /// <summary>Gets the shared muscle handles, allocating them on first use.</summary>
        /// <returns>The shared muscle handles. Call <see cref="Release"/> once when done.</returns>
        public static NativeArray<MuscleHandle> Acquire()
        {
            if (_referenceCount++ == 0)
            {
                var muscleHandles = new MuscleHandle[MuscleHandle.muscleHandleCount];
                MuscleHandle.GetMuscleHandles(muscleHandles);
                _muscleHandles = new NativeArray<MuscleHandle>(muscleHandles, Allocator.Persistent);
            }
            return _muscleHandles;
        }

        /// <summary>Releases one reference, disposing the handles when none remain.</summary>
        public static void Release()
        {
            if (_referenceCount <= 0)
            {
                return;
            }
            _referenceCount--;
            if (_referenceCount == 0 && _muscleHandles.IsCreated)
            {
                _muscleHandles.Dispose();
            }
        }
    }
}
