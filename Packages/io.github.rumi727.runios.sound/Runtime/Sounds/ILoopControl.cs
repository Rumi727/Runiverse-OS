namespace RuniOS.Sounds
{
    public interface ILoopControl : ILoopable
    {
        public double loopStart { get; set; }
        public double loopEnd { get; set; }
    }
}