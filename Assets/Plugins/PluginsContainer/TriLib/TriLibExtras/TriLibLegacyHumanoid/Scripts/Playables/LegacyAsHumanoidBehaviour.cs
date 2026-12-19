using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TriLibCore.LegacyHumanoidPlayer
{
    /// <summary>Drives the playables that apply a retargeted legacy clip.</summary>
    public class LegacyAsHumanoidBehaviour : PlayableBehaviour
    {
        /// <summary>The output blend weight.</summary>
        internal float OutputWeight;
        /// <summary>The playback time, in seconds. Read-only in practice when <see cref="TimeSource"/> is Playable.</summary>
        public float Time;
        /// <summary>The playback speed multiplier used by <see cref="SelfAdvance"/>.</summary>
        public float Speed = 1f;
        /// <summary>Whether the behaviour advances its own time when <see cref="TimeSource"/> is Manual.</summary>
        public bool SelfAdvance;
        /// <summary>The source of playback time.</summary>
        public HumanoidClipTimeSource TimeSource;
        /// <summary>The scale applied to body-position curves. A managing component overrides it every frame.</summary>
        public Vector3 PositionScale = Vector3.one;
        /// <summary>The scale applied to extracted root motion. A managing component overrides it every frame.</summary>
        public float RootScale = 1f;

        private AnimationScriptPlayable _clipPlayable;
        private AnimationScriptPlayable _rootPlayable;
        private LegacyAsHumanoidPlayablesManager _legacyAsHumanoidPlayablesManager;
        private Playable _playable;
        private float _previousTime;
        private bool _ownsClip;
        private bool _hasMuscleHandles;

        /// <summary>Gets the clip played by this behaviour.</summary>
        public HumanoidClipData HumanoidAnimationClip { get; private set; }
        /// <summary>Gets the destination layer index, or -1 when no manager owns this behaviour.</summary>
        public int LayerIndex { get; private set; } = -1;

        /// <summary>Initializes the clip and root-motion playables.</summary>
        /// <param name="animator">The destination animator.</param>
        /// <param name="humanoidAnimationClip">The clip to play.</param>
        /// <param name="settings">The playback settings.</param>
        internal void Initialize(Animator animator, HumanoidClipData humanoidAnimationClip, HumanoidClipPlayableSettings settings)
        {
            HumanoidAnimationClip = humanoidAnimationClip;
            PositionScale = settings.PositionScale;
            RootScale = settings.RootScale;
            TimeSource = settings.TimeSource;
            _ownsClip = settings.OwnsClip;
            var graph = _playable.GetGraph();
            var muscleHandles = HumanoidMuscleHandleCache.Acquire();
            _hasMuscleHandles = true;
            var clipJob = new HumanoidClipJob
            {
                Keys = humanoidAnimationClip.Keys,
                CurveStarts = humanoidAnimationClip.CurveStarts,
                MuscleHandles = muscleHandles,
                Interpolation = humanoidAnimationClip.Interpolation,
                PositionScale = PositionScale
            };
            _clipPlayable = AnimationScriptPlayable.Create(graph, clipJob);
            var rootJob = new RootAnimationJob
            {
                Keys = humanoidAnimationClip.Keys,
                CurveStarts = humanoidAnimationClip.CurveStarts,
                Interpolation = humanoidAnimationClip.Interpolation,
                HasRootMotion = humanoidAnimationClip.HasRootMotion,
                HumanScale = animator.humanScale,
                Scale = RootScale,
                LoopDisplacement = humanoidAnimationClip.RootMotionLoopDisplacement,
                LoopAngle = humanoidAnimationClip.RootMotionLoopAngle
            };
            _rootPlayable = AnimationScriptPlayable.Create(graph, rootJob, 1);
            _rootPlayable.ConnectInput(0, _clipPlayable, 0, 1f);
            _playable.ConnectInput(0, _rootPlayable, 0);
            _playable.SetInputWeight(0, 1f);
        }

        /// <summary>Connects this behaviour to a manager layer.</summary>
        /// <param name="legacyAsHumanoidPlayablesManager">The owning playables manager.</param>
        /// <param name="layerIndex">The destination layer index.</param>
        internal void AttachToManager(LegacyAsHumanoidPlayablesManager legacyAsHumanoidPlayablesManager, int layerIndex)
        {
            _legacyAsHumanoidPlayablesManager = legacyAsHumanoidPlayablesManager;
            LayerIndex = layerIndex;
            legacyAsHumanoidPlayablesManager.ConnectLayerPlayable(layerIndex, _playable);
        }

        /// <summary>Moves playback to a specified time.</summary>
        /// <param name="time">The target time, in seconds.</param>
        public void Rewind(float time = 0f)
        {
            Time = time;
            _previousTime = SampleTimeFor(time);
            if (TimeSource == HumanoidClipTimeSource.Playable && _playable.IsValid())
            {
                _playable.SetTime(time);
            }
        }

        /// <summary>Stores the playable that owns this behaviour.</summary>
        /// <param name="playable">The owning playable.</param>
        public override void OnPlayableCreate(Playable playable)
        {
            _playable = playable;
            base.OnPlayableCreate(playable);
        }

        /// <summary>Releases the shared muscle handles and, when owned, the clip.</summary>
        /// <param name="playable">The owning playable.</param>
        public override void OnPlayableDestroy(Playable playable)
        {
            if (_hasMuscleHandles)
            {
                _hasMuscleHandles = false;
                HumanoidMuscleHandleCache.Release();
            }
            if (_ownsClip && HumanoidAnimationClip != null)
            {
                HumanoidAnimationClip.Dispose();
            }
            base.OnPlayableDestroy(playable);
        }

        /// <summary>Updates clip sampling and root-motion state before a frame is evaluated.</summary>
        /// <param name="playable">The owning playable.</param>
        /// <param name="info">The current frame data.</param>
        public override void PrepareFrame(Playable playable, FrameData info)
        {
            var clip = HumanoidAnimationClip;
            if (clip == null)
            {
                base.PrepareFrame(playable, info);
                return;
            }
            if (_legacyAsHumanoidPlayablesManager != null)
            {
                PositionScale = _legacyAsHumanoidPlayablesManager.PositionScale;
                RootScale = _legacyAsHumanoidPlayablesManager.RootScale;
            }
            var wrapMode = clip.WrapMode;
            var seekOccurred = false;
            if (TimeSource == HumanoidClipTimeSource.Playable)
            {
                Time = (float)playable.GetTime();
#if UNITY_2022_1_OR_NEWER
                seekOccurred = info.seekOccurred;
#endif
            }
            else if (SelfAdvance)
            {
                Time += info.deltaTime * Speed;
            }
            Time = HumanoidCurveEvaluator.Wrap(Time, clip.Length, wrapMode);
            var time = SampleTimeFor(Time);
            if (seekOccurred)
            {
                // Treat a jump in playable time like Rewind so root motion does not spike.
                _previousTime = time;
            }
            var clipJob = _clipPlayable.GetJobData<HumanoidClipJob>();
            clipJob.Time = time;
            clipJob.PositionScale = PositionScale;
            _clipPlayable.SetJobData(clipJob);
            var rootJob = _rootPlayable.GetJobData<RootAnimationJob>();
            rootJob.PreviousTime = _previousTime;
            rootJob.Time = time;
            rootJob.Looped = time < _previousTime && wrapMode != WrapMode.PingPong;
            rootJob.Scale = RootScale;
            _rootPlayable.SetJobData(rootJob);
            _previousTime = time;
            base.PrepareFrame(playable, info);
        }

        private float SampleTimeFor(float clipTime)
        {
            var clip = HumanoidAnimationClip;
            if (clip == null || clip.CycleOffset == 0f || clip.WrapMode != WrapMode.Loop || clip.Length <= 0f)
            {
                return clipTime;
            }
            return Mathf.Repeat(clipTime + clip.CycleOffset * clip.Length, clip.Length);
        }
    }
}
