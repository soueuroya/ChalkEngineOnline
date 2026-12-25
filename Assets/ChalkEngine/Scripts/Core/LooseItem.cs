namespace ChalkEngine.Core
{
    /// <summary>Resources lying in the world. Where they were thrown from is kept, so every machine sees the same toss.</summary>
    public sealed class LooseItem
    {
        public readonly int Id;
        public readonly ResourceDefinition Resource;
        public readonly float X, Y, VelocityX, VelocityY;
        /// <summary>Put down on purpose, so picking it up takes a deliberate press.</summary>
        public readonly bool Dropped;
        /// <summary>It lies on a floor of the train and rides along. X then counts from the rear of the engine, and Y is the floor.</summary>
        public readonly bool Aboard;
        public int Amount { get; internal set; }

        public LooseItem(int id, ResourceDefinition resource, int amount, float x, float y, float velocityX, float velocityY, bool dropped,
            bool aboard = false)
        {
            Id = id;
            Resource = resource;
            Amount = amount;
            X = x;
            Y = y;
            VelocityX = velocityX;
            VelocityY = velocityY;
            Dropped = dropped;
            Aboard = aboard;
        }
    }
}
