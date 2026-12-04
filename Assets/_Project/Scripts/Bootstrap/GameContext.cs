using System;
using System.Collections.Generic;
using Opti.Core.Events;
using Opti.Core.Loop;
using Opti.Core.Pause;
using Opti.Game.Audio;
using Opti.Game.Combat;
using Opti.Game.Config;
using Opti.Game.Enemies;
using Opti.Game.Events;
using Opti.Game.Flow;
using Opti.Game.Input;
using Opti.Game.Player;
using Opti.Game.Progression;
using Opti.Game.Projectiles;
using Opti.Game.Spatial;
using Opti.Game.UI;
using Opti.Game.Vfx;
using Opti.Game.View;
using Opti.Game.Waves;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Opti.Bootstrap
{
    /// <summary>
    /// Composition root en C# puro: crea todos los servicios y sistemas y les inyecta sus
    /// dependencias por constructor. Nadie consulta este objeto en runtime: no es un Service Locator
    /// ni un Singleton, solo arma el grafo de objetos y lo desarma al final.
    /// </summary>
    public sealed class GameContext : IDisposable
    {
        private readonly List<IDisposable> _disposables = new List<IDisposable>();
        private readonly EventBus _events;
        private readonly UpdateManager _updateManager;
        private readonly PlayerLoopDriver _loopDriver;
        private readonly PauseService _pause;
        private readonly GameObject _poolRoot;
        private readonly Scene _scene;

        private readonly MusicHandoff _music;

        /// <param name="ownerScene">Escena del Bootstrap. Los objetos que se crean por código van a esta escena.</param>
        /// <param name="music">Música que sigue sonando entre escenas. La guarda el Bootstrap.</param>
        public GameContext(SceneReferences scene, Scene ownerScene, MusicHandoff music)
        {
            Validate(scene);
            _music = music;

            _pause = new PauseService();
            _events = new EventBus();
            _updateManager = new UpdateManager(() => _pause.IsPaused, 32);
            _loopDriver = new PlayerLoopDriver(_updateManager);
            _scene = ownerScene;
            // Explícitamente en la escena del Bootstrap: durante una recarga de escena la escena activa todavía
            // puede ser la vieja, y lo creado ahí se destruiría con ella (MissingReferenceException en los pools).
            _poolRoot = new GameObject("[Pools]");
            SceneManager.MoveGameObjectToScene(_poolRoot, _scene);

            InstallGame(scene, _updateManager, _events, _pause, _poolRoot.transform);
        }

        public void Start() => _loopDriver.Install();

        private void InstallGame(SceneReferences scene, IUpdateScheduler scheduler, IEventBus events, IPauseService pause, Transform pools)
        {
            var config = scene.config;

            // Jugador
            var input = Track(new InputSystemPlayerInput(events));
            var stats = new PlayerStats(config.player);
            var player = new PlayerSystem(scene.player, input, events, config.player, stats, scheduler);
            // Opcional: con el cuerpo de primitivas no hay Animator y el jugador no se anima.
            var playerAnimator = scene.player.GetComponentInChildren<Animator>();
            if (playerAnimator != null)
                new PlayerAnimationSystem(playerAnimator, player, events, scheduler);

            // Mundo y combate
            var level = scene.level;
            var navigation = level != null && level.navigation.enabled
                ? new NavigationField(level.navigation, config.waves.arenaHalfExtents, player, scheduler)
                : null;
            var vfx = new VfxService(config.vfx, pools, scheduler);
            var enemies = new EnemySystem(config.enemies, config.waves, player, vfx, navigation, events, scheduler, pools);
            var destructibles = new DestructibleSystem(config.loot, config.waves, config.progression.destructibleHealth,
                player, navigation, events, scheduler, pools);
            var combat = new CombatService(enemies, destructibles);
            var projectiles = new ProjectileSystem(combat, player, events, scheduler, pools,
                config.enemyProjectilePrefab, config.enemyProjectileRadius);
            var weapons = new Game.Weapons.WeaponSystem(stats, player, combat, enemies, projectiles, vfx, events, pools, scheduler);

            // Progresión y flujo de la partida
            var experience = new ExperienceSystem(config.progression, events);
            var powerUps = new PowerUpEffects(config.loot, player, combat, vfx, events);
            new PickupSystem(config.progression, config.loot, player, stats, experience, powerUps, vfx, events,
                scheduler, pools);
            var flow = new GameFlow(pause, events);
            var upgrades = new UpgradeSystem(config.upgrades, weapons, stats, player, pause, events);
            var rounds = new RoundSystem(config.waves, enemies, player, events, scheduler);
            events.Subscribe<LevelUpReached>(_ => vfx.Play(VfxKind.LevelUp, player.Position));

            // Presentación
            if (level != null)
            {
                new LightFlickerSystem(scene.flickerLights, level.flicker, scheduler);
                ApplyDecorCulling(scene.camera, level);
            }
            new CameraFollowSystem(scene.camera.transform, player, config.player.damageFeedback, events, scheduler);
            new PlayerDamageFeedback(scene.player.transform, config.player, vfx, events, scheduler);
            // Después de PlayerDamageFeedback, para que el escudo no entre en su lista de Renderers.
            Track(new ShieldFeedback(config.loot != null ? config.loot.shieldVisualPrefab : null,
                scene.player.transform, events));
            Track(new GameUiPresenter(scene.ui, config.waves, config.upgrades, flow, upgrades, rounds, events, scheduler,
                _scene));
            InstallAudio(config.audio, scene.camera.transform, player, flow, pause, events, scheduler, pools);

            player.PublishHealth();
            experience.Publish();
        }

        /// <summary>
        /// Audio: un servicio de efectos con voces en pool, dos reproductores de temas (música y ambiente)
        /// y un traductor de eventos por dominio. Ningún sistema de gameplay depende del audio.
        /// </summary>
        private void InstallAudio(AudioConfig config, Transform listener, IPlayerTarget player, IGameFlow flow,
            IPauseService pause, IEventBus events, IUpdateScheduler scheduler, Transform pools)
        {
            if (config == null)
                return;

            var root = new GameObject("[Audio]").transform;
            root.SetParent(pools, false);

            var volumes = new AudioVolumes(config);
            var sfx = new SfxService(config, volumes, listener, root, scheduler);
            // La música no se crea por escena: sigue sonando al reiniciar o cambiar de mapa.
            var music = _music != null
                ? _music.Acquire(config, volumes, scheduler)
                : new CrossfadeTrackPlayer(AudioChannel.Music, config, volumes, config.music.crossfadeSeconds,
                    ignoreListenerPause: true, root, scheduler);
            var ambience = new CrossfadeTrackPlayer(AudioChannel.World, config, volumes, config.world.ambienceFadeSeconds,
                ignoreListenerPause: false, root, scheduler);

            Track(new AudioPauseBinding(pause));
            Track(new PlayerAudio(config.player, sfx, player, events));
            Track(new EnemyAudio(config.enemies, sfx, events));
            Track(new WorldAudio(config.world, sfx, ambience, events));
            Track(new MusicDirector(config.music, music, flow, pause, events));
        }

        /// <summary>
        /// Corte por distancia de la capa de decoración: la cámara deja de dibujar los props chicos lejanos
        /// (además del frustum culling, que Unity siempre hace). Se configura una sola vez al arrancar.
        /// </summary>
        private static void ApplyDecorCulling(Camera camera, LevelConfig level)
        {
            if (level.decorLayer < 0 || level.decorLayer > 31 || level.decorCullDistance <= 0f)
                return;
            var distances = new float[32]; // 0 = usa el far plane de la cámara.
            distances[level.decorLayer] = level.decorCullDistance;
            camera.layerCullDistances = distances;
        }

        private T Track<T>(T disposable) where T : IDisposable
        {
            _disposables.Add(disposable);
            return disposable;
        }

        private static void Validate(SceneReferences scene)
        {
            if (scene.config == null) throw new ArgumentException("Falta asignar GameConfig en el Bootstrap.");
            if (scene.player == null) throw new ArgumentException("Falta asignar el CharacterController del jugador en el Bootstrap.");
            if (scene.camera == null) throw new ArgumentException("Falta asignar la cámara en el Bootstrap.");
            if (scene.ui == null) throw new ArgumentException("Falta asignar el UiSkin en el Bootstrap (Opti > UI > Generar skin de UI).");
        }

        public void Dispose()
        {
            _loopDriver.Dispose();
            for (var i = _disposables.Count - 1; i >= 0; i--)
                _disposables[i].Dispose();
            _disposables.Clear();
            _updateManager.Clear();
            _events.Clear();
            if (_poolRoot != null)
                Object.Destroy(_poolRoot);
            Time.timeScale = 1f;
        }
    }
}
