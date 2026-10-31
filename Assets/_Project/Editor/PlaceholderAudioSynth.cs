using System;
using System.IO;
using System.Text;

namespace Opti.Editor
{
    /// <summary>
    /// Sintetizador mínimo para los sonidos placeholder: barridos de frecuencia, arpegios, temas en loop
    /// y viento. Solo usa System (sin UnityEngine), así que se puede probar fuera de Unity.
    /// Es determinista: con la misma semilla genera siempre los mismos archivos.
    /// </summary>
    internal sealed class PlaceholderAudioSynth
    {
        public const int SampleRate = 22050;

        public enum Wave { Sine, Square, Triangle, Saw, Noise }

        private readonly Random _random;

        public PlaceholderAudioSynth(int seed)
        {
            _random = new Random(seed);
        }

        /// <summary>Efecto corto: barrido de <paramref name="fromHz"/> a <paramref name="toHz"/> con ataque rápido y caída.</summary>
        public float[] Effect(float seconds, float fromHz, float toHz, Wave wave, float noise)
        {
            var buffer = new float[Samples(seconds)];
            AddSweep(buffer, 0, buffer.Length, fromHz, toHz, wave, noise, 1f, 0.005f, 2f);
            Normalize(buffer, 0.9f);
            return buffer;
        }

        /// <summary>Notas MIDI una detrás de otra. La última dura el triple, para que el arpegio resuelva.</summary>
        public float[] Arpeggio(int[] notes, float noteSeconds, Wave wave)
        {
            var step = Samples(noteSeconds);
            var buffer = new float[step * (notes.Length + 2)];
            for (var i = 0; i < notes.Length; i++)
            {
                var length = i == notes.Length - 1 ? step * 3 : step;
                var hz = MidiToHz(notes[i]);
                AddSweep(buffer, i * step, length, hz, hz, wave, 0f, 0.8f, 0.005f, 1.5f);
            }
            Normalize(buffer, 0.9f);
            return buffer;
        }

        /// <summary>
        /// Tema de corcheas: una nota de <paramref name="melody"/> por paso (-1 = silencio), bajo en negras
        /// y, opcionalmente, bombo y hi-hat. Todas las notas terminan dentro de su paso, así el loop no hace clic.
        /// </summary>
        public float[] Song(int bpm, int[] melody, int[] bass, Wave lead, bool drums)
        {
            var step = (int)(SampleRate * 30f / bpm);
            var buffer = new float[step * melody.Length];
            var kick = Samples(0.12f);
            var hat = Samples(0.03f);

            for (var i = 0; i < melody.Length; i++)
            {
                var start = i * step;
                if (melody[i] >= 0)
                    AddSweep(buffer, start, step, MidiToHz(melody[i]), MidiToHz(melody[i]), lead, 0f, 0.35f, 0.01f, 1.5f);

                if (i % 2 == 0 && bass.Length > 0 && bass[(i / 2) % bass.Length] >= 0)
                {
                    var hz = MidiToHz(bass[(i / 2) % bass.Length]);
                    AddSweep(buffer, start, step * 2, hz, hz, Wave.Triangle, 0f, 0.45f, 0.01f, 0.8f);
                }

                if (!drums)
                    continue;
                if (i % 4 == 0)
                    AddSweep(buffer, start, kick, 110f, 40f, Wave.Sine, 0f, 0.6f, 0.002f, 2f);
                if (i % 2 == 1)
                    AddSweep(buffer, start, hat, 0f, 0f, Wave.Noise, 1f, 0.12f, 0.001f, 3f);
            }

            Normalize(buffer, 0.8f);
            return buffer;
        }

        /// <summary>Viento: ruido filtrado con ráfagas suaves. El final se funde con el principio para que el loop sea continuo.</summary>
        public float[] Wind(float seconds)
        {
            var length = Samples(seconds);
            var fade = SampleRate / 2;
            var raw = new float[length + fade];
            var low = 0f;
            var lower = 0f;

            for (var i = 0; i < raw.Length; i++)
            {
                low += 0.04f * (NextNoise() - low);
                lower += 0.05f * (low - lower);
                // Tres ráfagas exactas por loop: la amplitud en i y en i + length es la misma.
                var gust = 0.6f + 0.4f * (float)Math.Sin(2.0 * Math.PI * 3.0 * i / length);
                raw[i] = lower * gust;
            }

            var buffer = new float[length];
            for (var i = 0; i < length; i++)
            {
                var t = i < fade ? (float)i / fade : 1f;
                buffer[i] = i < fade ? raw[i] * t + raw[length + i] * (1f - t) : raw[i];
            }

            Normalize(buffer, 0.6f);
            return buffer;
        }

        /// <summary>WAV PCM de 16 bits, mono.</summary>
        public static byte[] ToWav(float[] samples)
        {
            const int bytesPerSample = 2;
            var dataSize = samples.Length * bytesPerSample;

            using (var stream = new MemoryStream(44 + dataSize))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + dataSize);
                writer.Write(Encoding.ASCII.GetBytes("WAVE"));
                writer.Write(Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);
                writer.Write((short)1); // PCM
                writer.Write((short)1); // mono
                writer.Write(SampleRate);
                writer.Write(SampleRate * bytesPerSample);
                writer.Write((short)bytesPerSample);
                writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(dataSize);
                foreach (var sample in samples)
                    writer.Write((short)Math.Round(Clamp(sample, -1f, 1f) * short.MaxValue));
                writer.Flush();
                return stream.ToArray();
            }
        }

        private void AddSweep(float[] buffer, int start, int length, float fromHz, float toHz, Wave wave, float noise,
            float gain, float attackSeconds, float decayPower)
        {
            var attack = Math.Max(1, Samples(attackSeconds));
            var phase = 0.0;
            for (var i = 0; i < length && start + i < buffer.Length; i++)
            {
                var t = (float)i / length;
                phase += (fromHz + (toHz - fromHz) * t) / SampleRate;

                var envelope = i < attack
                    ? (float)i / attack
                    : (float)Math.Pow(1.0 - (double)(i - attack) / Math.Max(1, length - attack), decayPower);
                var tone = Oscillator(wave, phase);
                var mixed = tone + (NextNoise() - tone) * noise;
                buffer[start + i] += mixed * envelope * gain;
            }
        }

        private float Oscillator(Wave wave, double phase)
        {
            var cycle = (float)(phase - Math.Floor(phase));
            switch (wave)
            {
                case Wave.Sine: return (float)Math.Sin(2.0 * Math.PI * cycle);
                case Wave.Square: return cycle < 0.5f ? 0.6f : -0.6f;
                case Wave.Triangle: return 4f * Math.Abs(cycle - 0.5f) - 1f;
                case Wave.Saw: return (2f * cycle - 1f) * 0.7f;
                default: return NextNoise();
            }
        }

        private float NextNoise() => (float)(_random.NextDouble() * 2.0 - 1.0);

        private static void Normalize(float[] buffer, float peak)
        {
            var max = 0f;
            foreach (var sample in buffer)
                max = Math.Max(max, Math.Abs(sample));
            if (max <= 0f)
                return;

            var scale = peak / max;
            for (var i = 0; i < buffer.Length; i++)
                buffer[i] *= scale;
        }

        private static float MidiToHz(int note) => 440f * (float)Math.Pow(2.0, (note - 69) / 12.0);

        private static int Samples(float seconds) => (int)(seconds * SampleRate);

        private static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;
    }
}
