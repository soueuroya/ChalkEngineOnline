namespace ChalkEngine.Game
{
    /// <summary>
    /// The groups of the audio mixer that a player can turn up and down. The mixer exposes the volume of each
    /// as its name + "Volume".
    /// </summary>
    public enum AudioChannel
    {
        Master,
        Music,
        Effects,
        Train,
        Ambience
    }
}
