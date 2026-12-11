namespace RuniOS.Sounds
{
    public interface ILoopable : IAudioPlayer
    {
        public bool loop { get; set; }
    }
}