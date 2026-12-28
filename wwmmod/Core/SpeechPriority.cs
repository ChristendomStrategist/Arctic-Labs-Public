namespace VI_Millionaire
{
    /// <summary>
    /// How aggressively an utterance competes for the screen reader.
    /// </summary>
    public enum SpeechPriority
    {
        /// <summary>Background colour. Dropped when something louder is already queued this frame.</summary>
        Low,

        /// <summary>The normal case: focus moves, value changes, item descriptions.</summary>
        Normal,

        /// <summary>Interrupts whatever is speaking. Reserve for things the player must hear now.</summary>
        High
    }
}
