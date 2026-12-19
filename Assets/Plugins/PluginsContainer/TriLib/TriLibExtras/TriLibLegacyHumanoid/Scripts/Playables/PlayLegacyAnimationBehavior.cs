using UnityEngine;

namespace TriLibCore.LegacyHumanoidPlayer
{
    /// <summary>Synchronizes a retargeted legacy clip with an Animator state.</summary>
    public class PlayLegacyAnimationBehavior : StateMachineBehaviour
    {
        /// <summary>Defines which timeline controls clip playback.</summary>
        public enum ClipTimingMode
        {
            /// <summary>Selects state-driven timing when the state and clip lengths match.</summary>
            Auto = 0,
            /// <summary>Advances time independently using the clip speed.</summary>
            ClipDriven = 1,
            /// <summary>Derives clip time from normalized Animator state time.</summary>
            StateDriven = 2
        }

        /// <summary>Defines how the state responds when clip playback finishes.</summary>
        public enum ClipExitMode
        {
            /// <summary>Does not request an exit.</summary>
            None = 0,
            /// <summary>Cross-fades to another Animator state.</summary>
            CrossFade = 1,
            /// <summary>Sets an Animator trigger.</summary>
            Trigger = 2
        }

        /// <summary>The clip timing mode.</summary>
        public ClipTimingMode Timing = ClipTimingMode.Auto;
        /// <summary>The action taken when the clip finishes.</summary>
        public ClipExitMode ExitMode = ClipExitMode.None;
        /// <summary>The state used by cross-fade exits.</summary>
        public string ExitStateName;
        /// <summary>The cross-fade duration, in seconds.</summary>
        public float ExitCrossFadeDuration = 0.25f;
        /// <summary>The trigger set when using trigger exits.</summary>
        public string ClipFinishedParameter;
        /// <summary>How early, in seconds, to request the exit.</summary>
        public float ExitLeadTime;
        /// <summary>Whether the Animator has exited this state.</summary>
        public bool Exited { get; private set; }
        /// <summary>The playables layer containing the clip.</summary>
        public int LayerIndex;
        /// <summary>The registered legacy animation name.</summary>
        public string LegacyAnimationName;
        /// <summary>The current clip time, in seconds.</summary>
        public float Time { get; private set; }
        /// <summary>The current output weight.</summary>
        public float Weight { get; private set; }

        private int _nameHash;
        private bool _stateDriven;
        private bool _exitResolved;
        private bool _exitRequested;
        private int _exitStateHash;
        private bool _hasExitState;
        private int _clipFinishedHash;
        private bool _hasClipFinishedParameter;
        private float _previousClipTime;

        /// <summary>Starts and rewinds the configured legacy clip.</summary>
        /// <param name="animator">The state machine's animator.</param>
        /// <param name="stateInfo">Information about the entered state.</param>
        /// <param name="layerIndex">The Animator layer index.</param>
        public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            _nameHash = stateInfo.shortNameHash;
            var legacyAsHumanoidPlayablesManager = animator.GetComponent<LegacyAsHumanoidPlayablesManager>();
            if (legacyAsHumanoidPlayablesManager.TryGetBehaviour(LayerIndex, LegacyAnimationName, out var humanoidBehaviour))
            {
                humanoidBehaviour.Rewind();
                humanoidBehaviour.OutputWeight = 1f;
                _stateDriven = ResolveStateDriven(stateInfo, humanoidBehaviour.HumanoidAnimationClip.Length);
                _previousClipTime = 0f;
                _exitRequested = false;
                ResolveExitTarget(animator, layerIndex);
                Exited = false;
            }
        }

        /// <summary>Stops the configured legacy clip.</summary>
        /// <param name="animator">The state machine's animator.</param>
        /// <param name="stateInfo">Information about the exited state.</param>
        /// <param name="layerIndex">The Animator layer index.</param>
        public override void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            var legacyAsHumanoidPlayablesManager = animator.GetComponent<LegacyAsHumanoidPlayablesManager>();
            if (legacyAsHumanoidPlayablesManager.TryGetBehaviour(LayerIndex, LegacyAnimationName, out var humanoidBehaviour))
            {
                humanoidBehaviour.OutputWeight = 0f;
            }
            if (_hasClipFinishedParameter)
            {
                animator.ResetTrigger(_clipFinishedHash);
            }
            if (humanoidBehaviour != null)
            {
                Weight = humanoidBehaviour.OutputWeight;
                Time = stateInfo.normalizedTime;
                Exited = true;
                legacyAsHumanoidPlayablesManager.SetLayerWeight(humanoidBehaviour.LayerIndex, humanoidBehaviour.OutputWeight);
            }
        }

        /// <summary>Updates clip timing, exits, and layer blending.</summary>
        /// <param name="animator">The state machine's animator.</param>
        /// <param name="stateInfo">Information about the active state.</param>
        /// <param name="layerIndex">The Animator layer index.</param>
        public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            var legacyAsHumanoidPlayablesManager = animator.GetComponent<LegacyAsHumanoidPlayablesManager>();
            if (legacyAsHumanoidPlayablesManager.TryGetBehaviour(LayerIndex, LegacyAnimationName, out var humanoidBehaviour))
            {
                var clip = humanoidBehaviour.HumanoidAnimationClip;
                if (_stateDriven)
                {
                    humanoidBehaviour.SelfAdvance = false;
                    humanoidBehaviour.Time = Mathf.Repeat(stateInfo.normalizedTime, 1f) * clip.Length;
                }
                else
                {
                    humanoidBehaviour.SelfAdvance = true;
                    humanoidBehaviour.Speed = stateInfo.speed * stateInfo.speedMultiplier;
                }
                UpdateExit(animator, layerIndex, clip, humanoidBehaviour.Time);
                if (animator.IsInTransition(layerIndex))
                {
                    var nextStateInfo = animator.GetNextAnimatorStateInfo(layerIndex);
                    var transitionInfo = animator.GetAnimatorTransitionInfo(layerIndex);
                    humanoidBehaviour.OutputWeight = nextStateInfo.shortNameHash == _nameHash ? transitionInfo.normalizedTime : 1f - transitionInfo.normalizedTime;
                }
                else
                {
                    humanoidBehaviour.OutputWeight = 1f;
                }
                Weight = humanoidBehaviour.OutputWeight;
                Time = humanoidBehaviour.Time;
                legacyAsHumanoidPlayablesManager.SetLayerWeight(humanoidBehaviour.LayerIndex, humanoidBehaviour.OutputWeight);
            }
        }

        private void UpdateExit(Animator animator, int layerIndex, HumanoidClipData clip, float time)
        {
            if (ExitMode == ClipExitMode.None || clip.Length <= 0f)
            {
                _previousClipTime = time;
                return;
            }
            var threshold = Mathf.Clamp(clip.Length - Mathf.Max(0f, ExitLeadTime), 0.0001f, clip.Length);
            var wrapped = time < _previousClipTime;
            var reachedEnd = _previousClipTime < threshold && (wrapped || time >= threshold);
            _previousClipTime = time;
            if (!reachedEnd)
            {
                return;
            }
            if (ExitMode == ClipExitMode.Trigger)
            {
                if (_hasClipFinishedParameter)
                {
                    animator.SetTrigger(_clipFinishedHash);
                }
                return;
            }
            if (!_hasExitState || _exitRequested)
            {
                return;
            }
            animator.CrossFadeInFixedTime(_exitStateHash, ExitCrossFadeDuration, layerIndex);
            _exitRequested = true;
        }

        private void ResolveExitTarget(Animator animator, int layerIndex)
        {
            if (_exitResolved)
            {
                return;
            }
            _exitResolved = true;
            _hasExitState = false;
            _hasClipFinishedParameter = false;
            switch (ExitMode)
            {
                case ClipExitMode.CrossFade:
                    {
                        if (string.IsNullOrEmpty(ExitStateName))
                        {
                            Debug.LogWarning("ExitMode is CrossFade but no ExitStateName is set, so this state will not exit on its own.");
                            return;
                        }
                        _exitStateHash = Animator.StringToHash(ExitStateName);
                        _hasExitState = animator.HasState(layerIndex, _exitStateHash);
                        if (!_hasExitState)
                        {
                            Debug.LogWarning($"Layer [{layerIndex}] has no state named [{ExitStateName}]. Use [SubMachine.State] for a state inside a sub-state machine.");
                        }
                        return;
                    }
                case ClipExitMode.Trigger:
                    {
                        if (string.IsNullOrEmpty(ClipFinishedParameter))
                        {
                            Debug.LogWarning("ExitMode is Trigger but no ClipFinishedParameter is set, so this state will not exit on its own.");
                            return;
                        }
                        var parameters = animator.parameters;
                        for (var i = 0; i < parameters.Length; i++)
                        {
                            if (parameters[i].name != ClipFinishedParameter)
                            {
                                continue;
                            }
                            if (parameters[i].type != AnimatorControllerParameterType.Trigger)
                            {
                                Debug.LogWarning($"Parameter [{ClipFinishedParameter}] must be a Trigger to signal the end of a clip.");
                                return;
                            }
                            _clipFinishedHash = parameters[i].nameHash;
                            _hasClipFinishedParameter = true;
                            return;
                        }
                        Debug.LogWarning($"The controller has no trigger named [{ClipFinishedParameter}], so this state will not exit on its own.");
                        return;
                    }
            }
        }

        private bool ResolveStateDriven(AnimatorStateInfo stateInfo, float clipLength)
        {
            switch (Timing)
            {
                case ClipTimingMode.ClipDriven:
                    return false;
                case ClipTimingMode.StateDriven:
                    return true;
                default:
                    return clipLength > 0f && Mathf.Abs(stateInfo.length - clipLength) <= clipLength * 0.02f;
            }
        }
    }
}
