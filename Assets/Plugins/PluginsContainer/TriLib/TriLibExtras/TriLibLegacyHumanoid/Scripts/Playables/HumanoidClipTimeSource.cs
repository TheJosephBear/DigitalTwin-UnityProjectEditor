namespace TriLibCore.LegacyHumanoidPlayer
{
    /// <summary>Defines which clock controls humanoid clip playback.</summary>
    public enum HumanoidClipTimeSource
    {
        /// <summary>Uses the behaviour's Time field, advanced by scripts or by SelfAdvance.</summary>
        Manual = 0,
        /// <summary>Uses the playable's local time, so SetTime, SetSpeed, Pause, and Timeline control playback.</summary>
        Playable = 1
    }
}
