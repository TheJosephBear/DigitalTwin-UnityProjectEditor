using UnityEngine;

namespace TriLibCore.LegacyHumanoidPlayer
{
    /// <summary>Provides utilities for querying humanoid avatars.</summary>
    internal static class HumanAvatarUtility
    {
        /// <summary>Gets the avatar's human scale on a game object.</summary>
        /// <param name="gameObject">The avatar instance.</param>
        /// <param name="avatar">The humanoid avatar.</param>
        /// <returns>The human scale, or 1 when it cannot be determined.</returns>
        public static float GetHumanScale(GameObject gameObject, Avatar avatar)
        {
            if (gameObject == null || avatar == null || !avatar.isHuman)
            {
                return 1f;
            }
            if (!gameObject.TryGetComponent<Animator>(out var animator))
            {
                animator = gameObject.AddComponent<Animator>();
                if (animator == null)
                {
                    Debug.LogWarning($"GameObject [{gameObject.name}] will not accept an Animator, which usually means it is a prefab or model asset rather than an instance in the scene. Instantiate it first. Falling back to a human scale of 1, which will make any bake that uses it the wrong size.", gameObject);
                    return 1f;
                }
                animator.avatar = avatar;
                var existingScale = animator.humanScale;
                DestroyAnimator(animator);
                return existingScale;
            }
            var previousAvatar = animator.avatar;
            animator.avatar = avatar;
            var humanScale = animator.humanScale;
            animator.avatar = previousAvatar;
            return humanScale;
        }

        private static void DestroyAnimator(Animator animator)
        {
            if (Application.isPlaying)
            {
                Object.Destroy(animator);
                return;
            }
            Object.DestroyImmediate(animator);
        }
    }
}
