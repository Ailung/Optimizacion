using Opti.Core.Loop;
using Opti.Game.Config;
using UnityEngine;

namespace Opti.Game.View
{
    /// <summary>
    /// Parpadeo de las pocas luces de fuego en tiempo real (los braseros del santuario). Reemplaza al Animator que trae
    /// el pack en cada antorcha: un solo sistema recorre un array de luces 20 veces por segundo con ruido Perlin,
    /// cada luz con su propia semilla para que no titilen sincronizadas. No aloca en el Tick.
    /// Las antorchas de pared son Baked y no pasan por acá: su luz ya está en el lightmap.
    /// </summary>
    public sealed class LightFlickerSystem : IUpdatable
    {
        private readonly Light[] _lights;
        private readonly float[] _baseIntensity;
        private readonly float[] _baseRange;
        private readonly float[] _seed;
        private readonly LightFlickerSettings _settings;
        private float _time;

        public LightFlickerSystem(Light[] lights, LightFlickerSettings settings, IUpdateScheduler scheduler)
        {
            _settings = settings;
            var count = lights != null ? lights.Length : 0;
            _lights = new Light[count];
            _baseIntensity = new float[count];
            _baseRange = new float[count];
            _seed = new float[count];
            for (var i = 0; i < count; i++)
            {
                _lights[i] = lights[i];
                if (lights[i] == null)
                    continue;
                _baseIntensity[i] = lights[i].intensity;
                _baseRange[i] = lights[i].range;
                _seed[i] = i * 17.31f;
            }

            if (count > 0)
                scheduler.Register(this, UpdateRegistration.Every(settings.interval, UpdateOrder.Vfx));
        }

        public void Tick(float deltaTime)
        {
            _time += deltaTime * _settings.speed;
            for (var i = 0; i < _lights.Length; i++)
            {
                var light = _lights[i];
                if (light == null)
                    continue;
                // Perlin devuelve 0..1: se pasa a -1..1 y se escala por la amplitud.
                var noise = Mathf.PerlinNoise(_time, _seed[i]) * 2f - 1f;
                light.intensity = _baseIntensity[i] * (1f + noise * _settings.intensityAmplitude);
                light.range = _baseRange[i] * (1f + noise * _settings.rangeAmplitude);
            }
        }
    }
}
