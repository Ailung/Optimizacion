using Opti.Core.Events;
using Opti.Game.Config;
using Opti.Game.Events;

namespace Opti.Game.Progression
{
    public interface IExperienceSink
    {
        void AddExperience(int amount);
    }

    /// <summary>Nivel y experiencia del jugador. Publica LevelUpReached una vez por cada nivel ganado.</summary>
    public sealed class ExperienceSystem : IExperienceSink
    {
        private readonly ProgressionConfig _config;
        private readonly IEventBus _events;
        private int _experience;

        public ExperienceSystem(ProgressionConfig config, IEventBus events)
        {
            _config = config;
            _events = events;
            Level = 1;
        }

        public int Level { get; private set; }
        public int Required => _config.baseExperience + _config.experiencePerLevel * (Level - 1);

        public void AddExperience(int amount)
        {
            _experience += amount;
            while (_experience >= Required)
            {
                _experience -= Required;
                Level++;
                _events.Publish(new LevelUpReached { Level = Level });
            }
            Publish();
        }

        public void Publish() => _events.Publish(new ExperienceChanged { Current = _experience, Required = Required, Level = Level });
    }
}
