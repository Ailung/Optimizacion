using System.IO;
using Opti.Game.Config;
using UnityEditor;
using UnityEngine;
using Wave = Opti.Editor.PlaceholderAudioSynth.Wave;

namespace Opti.Editor
{
    /// <summary>
    /// Genera sonidos placeholder sintetizados (WAV), sus <see cref="SoundCue"/> y el <see cref="AudioConfig"/>
    /// para la escena de prueba. Cuando estén los sonidos definitivos, alcanza con cambiar los clips en los cues.
    /// También deja aplicadas las opciones de importación recomendadas: los efectos cortos se descomprimen
    /// al cargar (ADPCM, sin costo de CPU al reproducir) y la música se lee en streaming (Vorbis, poca RAM).
    /// </summary>
    internal static class PlaceholderAudioBuilder
    {
        private static readonly int[] RoundBass = { 45, 45, 45, 45, 41, 41, 41, 41, 48, 48, 48, 48, 43, 43, 43, 43 };

        public static AudioConfig Create(string audioFolder, string configFolder)
        {
            var synth = new PlaceholderAudioSynth(11);

            var config = ScriptableObject.CreateInstance<AudioConfig>();
            config.masterVolume = 1f;
            config.channels = new[]
            {
                Channel(AudioChannel.Player, 0.9f, 8),
                Channel(AudioChannel.Enemies, 0.7f, 12),
                Channel(AudioChannel.World, 0.8f, 6),
                Channel(AudioChannel.Music, 0.55f, 0)
            };

            BuildPlayer(config.player, synth, audioFolder, configFolder);
            BuildEnemies(config.enemies, synth, audioFolder, configFolder);
            BuildWorld(config.world, synth, audioFolder, configFolder);
            BuildMusic(config.music, synth, audioFolder);

            AssetDatabase.CreateAsset(config, $"{configFolder}/AudioConfig.asset");
            return config;
        }

        private static void BuildPlayer(PlayerSoundSet set, PlaceholderAudioSynth synth, string audio, string configs)
        {
            set.hurt = Cue(configs, "Sfx_Player_Hurt", AudioChannel.Player, 90, 1, 0.1f, 0f,
                Clip(audio, "Player_Hurt_A", synth.Effect(0.22f, 260f, 120f, Wave.Square, 0.25f)),
                Clip(audio, "Player_Hurt_B", synth.Effect(0.22f, 240f, 100f, Wave.Square, 0.3f)));
            set.death = Cue(configs, "Sfx_Player_Death", AudioChannel.Player, 100, 1, 0.5f, 0f,
                Clip(audio, "Player_Death", synth.Effect(1f, 330f, 50f, Wave.Saw, 0.15f)));
            set.jump = Cue(configs, "Sfx_Player_Jump", AudioChannel.Player, 40, 1, 0.1f, 0f,
                Clip(audio, "Player_Jump", synth.Effect(0.16f, 280f, 720f, Wave.Triangle, 0f)));
            set.levelUp = Cue(configs, "Sfx_Player_LevelUp", AudioChannel.Player, 95, 1, 0.2f, 0f,
                Clip(audio, "Player_LevelUp", synth.Arpeggio(new[] { 72, 76, 79, 84 }, 0.09f, Wave.Square)));
            set.levelUp.playDuringPause = true; // Suena mientras el juego está pausado eligiendo la mejora.

            set.pickupExperience = Cue(configs, "Sfx_Pickup_Experience", AudioChannel.Player, 30, 3, 0.04f, 0f,
                Clip(audio, "Pickup_Experience", synth.Effect(0.07f, 1300f, 1900f, Wave.Sine, 0f)));
            set.pickupExperience.volume = 0.5f;
            // Variación chica: el pitch lo sube la cadena de almas (un semitono por alma).
            set.pickupExperience.pitchRange = new Vector2(0.98f, 1.02f);
            set.pickupHeal = Cue(configs, "Sfx_Pickup_Heal", AudioChannel.Player, 70, 1, 0.1f, 0f,
                Clip(audio, "Pickup_Heal", synth.Arpeggio(new[] { 76, 81, 88 }, 0.08f, Wave.Triangle)));
            set.powerUpStored = Cue(configs, "Sfx_PowerUp_Stored", AudioChannel.Player, 70, 1, 0.1f, 0f,
                Clip(audio, "PowerUp_Stored", synth.Effect(0.16f, 520f, 240f, Wave.Triangle, 0.7f)));
            set.powerUpUsed = Cue(configs, "Sfx_PowerUp_Used", AudioChannel.Player, 85, 1, 0.1f, 0f,
                Clip(audio, "PowerUp_Used", synth.Arpeggio(new[] { 67, 74, 79, 86 }, 0.06f, Wave.Square)));

            set.weapons = new[]
            {
                Weapon(WeaponKind.Melee, Cue(configs, "Sfx_Weapon_Melee", AudioChannel.Player, 60, 2, 0.1f, 0f,
                    Clip(audio, "Weapon_Melee", synth.Effect(0.22f, 700f, 180f, Wave.Saw, 0.65f)))),
                Weapon(WeaponKind.Knife, Cue(configs, "Sfx_Weapon_Knife", AudioChannel.Player, 50, 3, 0.05f, 0f,
                    Clip(audio, "Weapon_Knife", synth.Effect(0.09f, 1500f, 800f, Wave.Triangle, 0.2f)))),
                Weapon(WeaponKind.Lightning, Cue(configs, "Sfx_Weapon_Lightning", AudioChannel.Player, 70, 3, 0.1f, 0f,
                    Clip(audio, "Weapon_Lightning", synth.Effect(0.45f, 2000f, 70f, Wave.Saw, 0.6f))))
                // Los Orbes no tienen entrada: golpean cada medio segundo y serían un ruido constante.
            };
            EditorUtility.SetDirty(set.levelUp);
            EditorUtility.SetDirty(set.pickupExperience);
        }

        private static void BuildEnemies(EnemySoundSet set, PlaceholderAudioSynth synth, string audio, string configs)
        {
            set.hit = Cue(configs, "Sfx_Enemy_Hit", AudioChannel.Enemies, 10, 4, 0.035f, 1f,
                Clip(audio, "Enemy_Hit_A", synth.Effect(0.06f, 650f, 280f, Wave.Square, 0.45f)),
                Clip(audio, "Enemy_Hit_B", synth.Effect(0.06f, 560f, 260f, Wave.Square, 0.45f)),
                Clip(audio, "Enemy_Hit_C", synth.Effect(0.06f, 740f, 300f, Wave.Square, 0.45f)));
            set.hit.volume = 0.45f;
            set.death = Cue(configs, "Sfx_Enemy_Death", AudioChannel.Enemies, 30, 4, 0.05f, 1f,
                Clip(audio, "Enemy_Death_A", synth.Effect(0.28f, 420f, 90f, Wave.Square, 0.3f)),
                Clip(audio, "Enemy_Death_B", synth.Effect(0.28f, 360f, 80f, Wave.Square, 0.3f)));
            set.eliteDeath = Cue(configs, "Sfx_Enemy_EliteDeath", AudioChannel.Enemies, 90, 1, 0.5f, 0.5f,
                Clip(audio, "Enemy_EliteDeath", synth.Effect(1.2f, 200f, 35f, Wave.Saw, 0.4f)));
            set.eliteSpawn = Cue(configs, "Sfx_Enemy_EliteSpawn", AudioChannel.Enemies, 95, 1, 0.5f, 0f,
                Clip(audio, "Enemy_EliteSpawn", synth.Effect(1.3f, 55f, 110f, Wave.Saw, 0.25f)));
            set.explosion = Cue(configs, "Sfx_Enemy_Explosion", AudioChannel.Enemies, 60, 3, 0.08f, 1f,
                Clip(audio, "Enemy_Explosion", synth.Effect(0.7f, 140f, 30f, Wave.Sine, 0.85f)));
            set.shot = Cue(configs, "Sfx_Enemy_Shot", AudioChannel.Enemies, 25, 3, 0.08f, 1f,
                Clip(audio, "Enemy_Shot", synth.Effect(0.14f, 950f, 480f, Wave.Sine, 0.05f)));
            set.shot.volume = 0.5f;
            EditorUtility.SetDirty(set.hit);
            EditorUtility.SetDirty(set.shot);
        }

        private static void BuildWorld(WorldSoundSet set, PlaceholderAudioSynth synth, string audio, string configs)
        {
            set.ambience = Clip(audio, "World_Ambience", synth.Wind(8f), streaming: true);
            set.destructibleBreak = Cue(configs, "Sfx_World_Break", AudioChannel.World, 50, 2, 0.05f, 1f,
                Clip(audio, "World_Break", synth.Effect(0.3f, 320f, 90f, Wave.Triangle, 0.8f)));
            set.roundStart = Cue(configs, "Sfx_World_RoundStart", AudioChannel.World, 80, 1, 0.5f, 0f,
                Clip(audio, "World_RoundStart", synth.Arpeggio(new[] { 69, 76 }, 0.16f, Wave.Square)));
        }

        private static void BuildMusic(MusicSettings music, PlaceholderAudioSynth synth, string audio)
        {
            music.menu = Clip(audio, "Music_Menu", synth.Song(80,
                new[] { 69, -1, 72, -1, 76, -1, 72, -1, 65, -1, 69, -1, 72, -1, 69, -1, 67, -1, 72, -1, 76, -1, 72, -1, 67, -1, 71, -1, 74, -1, 71, -1 },
                RoundBass, Wave.Sine, false), streaming: true);
            music.rounds = new[]
            {
                Clip(audio, "Music_Round_1", synth.Song(110,
                    new[] { 69, -1, 72, 74, 76, -1, 74, 72, 65, -1, 69, 72, 74, -1, 72, 69, 67, -1, 72, 76, 79, -1, 76, 74, 67, -1, 71, 74, 76, 74, 72, 71 },
                    RoundBass, Wave.Triangle, true), streaming: true),
                Clip(audio, "Music_Round_2", synth.Song(130,
                    new[] { 69, 72, 76, 72, 69, 72, 76, 79, 65, 69, 72, 69, 65, 69, 72, 74, 67, 72, 76, 72, 67, 72, 76, 79, 67, 71, 74, 71, 67, 71, 74, 76 },
                    RoundBass, Wave.Square, true), streaming: true),
                Clip(audio, "Music_Round_3", synth.Song(150,
                    new[] { 81, -1, 79, 81, 84, 81, 79, 76, 77, -1, 76, 77, 81, 77, 76, 72, 79, -1, 76, 79, 84, 79, 76, 74, 79, -1, 78, 79, 83, 79, 78, 74 },
                    RoundBass, Wave.Saw, true), streaming: true)
            };
            music.victory = Clip(audio, "Music_Victory", synth.Song(120,
                new[] { 72, 76, 79, 84, -1, 84, 84, -1, -1, -1, -1, -1 }, new[] { 48, 48, 48, 48, 48, 48 }, Wave.Square, false), streaming: true);
            music.defeat = Clip(audio, "Music_Defeat", synth.Song(70,
                new[] { 69, 68, 67, 66, 65, -1, -1, -1 }, new[] { 45, 44, 43, 41 }, Wave.Triangle, false), streaming: true);
        }

        private static ChannelSettings Channel(AudioChannel channel, float volume, int voices)
            => new ChannelSettings { channel = channel, volume = volume, voices = voices };

        private static WeaponSound Weapon(WeaponKind kind, SoundCue cue) => new WeaponSound { weapon = kind, cue = cue };

        private static SoundCue Cue(string folder, string name, AudioChannel channel, int importance, int maxInstances,
            float minInterval, float spatialBlend, params AudioClip[] clips)
        {
            var cue = ScriptableObject.CreateInstance<SoundCue>();
            cue.clips = clips;
            cue.channel = channel;
            cue.importance = importance;
            cue.maxInstances = maxInstances;
            cue.minInterval = minInterval;
            cue.spatialBlend = spatialBlend;
            AssetDatabase.CreateAsset(cue, $"{folder}/{name}.asset");
            return cue;
        }

        private static AudioClip Clip(string folder, string name, float[] samples, bool streaming = false)
        {
            var path = $"{folder}/{name}.wav";
            File.WriteAllBytes(path, PlaceholderAudioSynth.ToWav(samples));
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            importer.forceToMono = true;
            importer.loadInBackground = streaming;
            var settings = importer.defaultSampleSettings;
            settings.loadType = streaming ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = streaming ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            settings.quality = 0.6f;
            settings.preloadAudioData = !streaming;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
    }
}
