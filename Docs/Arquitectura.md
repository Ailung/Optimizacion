# Arquitectura

Juego tipo *Vampire Survivors* en 3D (Unity 6, URP) para el Trabajo Final de Optimización de Videojuegos.

## Principios (exigidos por la consigna)

| Restricción | Cómo se cumple |
|---|---|
| Máx. 3 MonoBehaviours propios | `Bootstrap` es el único hasta ahora. Toda la lógica vive en clases C# puras. |
| Custom Update Manager, sin `Update()` | `UpdateManager` se engancha al **PlayerLoop** de Unity con `PlayerLoopDriver`. No existe ningún `Update()`, `FixedUpdate()` ni `LateUpdate()` propio. |
| Un solo Singleton | El único es `Bootstrap`: guarda en un campo privado `static` el `MusicHandoff`, lo único que pasa de una escena a otra (la música). Todo lo demás es inyección de dependencias por constructor desde `GameContext` (composition root). |
| Sin referencias directas innecesarias | Los sistemas reciben interfaces (`IUpdateScheduler`, `IEventBus`, `IPauseService`) y se comunican por eventos. |
| Máx. 10 campos expuestos | `Bootstrap` expone un solo campo (`SceneReferences`: config, jugador, cámara, skin de UI, `LevelConfig` y luces que parpadean). Toda la configuración va en ScriptableObjects de 10 campos o menos. |
| Object Pooling | `ObjectPool<T>` con prewarm y tope de tamaño para enemigos, proyectiles, almas de XP (un pool por tamaño), curaciones, pergaminos y VFX. |
| Sin `FindObjectOfType` | La escena entrega sus referencias una sola vez en el Bootstrap. Las colisiones se resuelven por distancia sobre una grilla espacial, sin `OnTriggerEnter`. |

## Estructura

```
Assets/_Project/
  Scripts/                  (asmdef Opti.Runtime)
    Bootstrap/              Bootstrap (MonoBehaviour), SceneReferences y GameContext (composition root)
    Core/Loop/              UpdateManager, PlayerLoopDriver, fases, orden e intervalos
    Core/Pause/             PauseService (pausa por motivos: menú inicial, pausa, level-up, game over)
    Core/Events/            EventBus tipado con eventos struct (sin basura)
    Core/Pooling/           ObjectPool<T>
    Core/Collections/       IndexedMinHeap<T> (heap con borrado en O(log n)) y EnumSize<T>
    Game/Config/            ScriptableObjects: jugador, enemigos, waves, armas, pasivas, progresión, VFX, nivel, mapas del menú (MapEntry) y audio (Audio/)
    Game/Audio/             Efectos con voces en pool, música persistente entre escenas, ambiente y traductores de eventos a sonidos
    Game/Player/            PlayerSystem (WASD + salto, vida) y PlayerStats
    Game/Enemies/           EnemySystem + IEnemyBehaviour (Melee, Ranged, Kamikaze)
    Game/Spatial/           SpatialGrid: consultas por radio en O(vecinos); NavigationField: alturas y flow field de enemigos
    Game/Combat/            CombatService (golpes en área/cono) y DestructibleSystem
    Game/Projectiles/       ProjectileSystem (jugador y enemigos)
    Game/Weapons/           WeaponSystem + armas: Tajo (melee), Cuchillos, Escudos (orbitan), Rayo
    Game/Progression/       Experiencia, almas/curaciones/pergaminos (PickupSystem, PowerUpEffects) y UpgradeSystem
    Game/Waves/             RoundSystem: 20 rondas, curvas de dificultad, élite cada 5
    Game/Flow/              GameFlow: menú (con selector de mapa) → jugando ⇄ pausa → victoria/derrota
    Game/UI/                GameUiPresenter + pantallas (Canvas uGUI armado por código)
    Game/View/              Cámara y parpadeo de luces
  Scenes/                   Game.unity (El Santuario) y Game_2.unity (Las Catacumbas), con su LightingData en Scenes/Game y Scenes/Game_2
  Content/                  Personajes, modelos de armas y Levels/ (LevelConfig de Game_2, LightingSettings y decoración combinada por escena)
  Generated/                Configs, prefabs y materiales que crea "Crear escena de prueba" (están en el repo)
  UI/                       Sprites/ (PNG del atlas), Fonts/ (TTF), Skin/ (atlas, fuentes SDF y UiSkin generados)
  Editor/                   Menús "Opti > …": escena de prueba, mapa, bake, render del nivel, conectar gameplay a un nivel, personajes, UI y audio
  Tests/EditMode/           Tests del core (Window > General > Test Runner)
```

## MonoBehaviours propios

1. `Bootstrap`, que es el único por ahora. Quedan 2 libres sin penalización.

Enemigos, proyectiles, almas y efectos no tienen scripts: sus GameObjects son solo vistas que mueven los sistemas.

## Diseño del gameplay

- **Rondas:** 20 rondas de `roundDuration` segundos (60 por defecto). Las curvas de `WaveConfig` suben los spawns por segundo, la vida, la velocidad y la proporción de enemigos a distancia y kamikazes. Cada 5 rondas aparece un élite. Superar la última ronda da la victoria, y morir es game over.
- **Enemigos lejanos:** si un enemigo queda a más de `recycle.distance` del jugador (28 m por defecto, siempre por encima de `spawnDistance.y`), `EnemySystem` lo estaciona: lo oculta y lo saca de la grilla, pero sigue vivo y contando para el tope. Después, cada turno de spawn de `RoundSystem` primero hace reaparecer a un estacionado (el más antiguo) y solo si no hay ninguno crea uno nuevo. Así los respawns salen al mismo ritmo que los spawns, de a uno y nunca de golpe, en un arco hacia donde mira el jugador (`recycle.aheadArcDegrees`). Es la misma instancia: no vuelve al pool ni se crea otra, y conserva su vida. Se configura en `WaveConfig > recycle`.
- **Barriles y power-ups:** el mapa arranca sin barriles. `DestructibleSystem` hace aparecer uno cada `barrels.spawnInterval` segundos (10 por defecto) alrededor del jugador, hasta `barrels.maxAlive` a la vez, y devuelve al pool los que quedan a más de `barrels.despawnDistance`. Al romperse, `PickupSystem` sortea con `LootTable` qué suelta: curación 34% o un **pergamino sellado**: imán 12% (todas las almas de XP vuelan al jugador), escudo 12% (`shieldDuration` segundos sin recibir daño), agua bendita 8% (daño en área alrededor del jugador) o reloj de arena 8% (congela a los enemigos), y nada 26%. La pasiva **Suerte** (Trébol, +0.2 por nivel) interpola linealmente hasta 40/15/15/15/15/0 en su nivel máximo. Todo se aplica apenas se toma (`PowerUpEffects`). Lo que queda en el piso desaparece a los `powerUps.floorLifetime` segundos (30). Todo se configura en `LootConfig` (`powerUps` agrupa lo nuevo).
- **Almas de XP:** cada enemigo suelta un alma azul que sale en un arco corto y queda flotando. Hay tres tamaños según lo que vale (`ProgressionConfig.gems`: chica, mediana desde 5, grande desde 25), cada uno con su prefab y su pool. Cada `fuseInterval` segundos (0,5) `PickupSystem` agrupa las almas quietas del mismo tamaño por celda de 2 m y, cuando una celda junta `fuseCount` (5), las reemplaza por una del tamaño siguiente que vale la suma: en las rondas pesadas quedan muchos menos objetos vivos. Dentro del radio de recolección vuelan al jugador acelerando (`startSpeed` → `magnetSpeed`) con una curva lateral. El sonido sube un semitono por cada alma que llega dentro de `chainWindow` (0,4 s) de la anterior, hasta 8.
- **Armas:** el jugador arranca con el Tajo (melee automático cada 2,5 s). Al subir de nivel se pausa el juego y se elige 1 de 3 opciones entre armas nuevas, mejoras y pasivas. Cada upgrade llega hasta nivel 5, y se pueden tener como máximo 5 upgrades distintos (el Tajo no cuenta).
- **Comunicación:** `EnemySystem` no conoce a la UI ni a los pickups. Publica `EnemyKilled` y cada interesado se suscribe. Los enemigos a distancia publican `EnemyProjectileFired`, y `ProjectileSystem` lo escucha.
- **Animación de personajes:** los modelos traen un `Animator` (componente de Unity, no un MonoBehaviour propio) con los estados `Quieto`, `Caminar`, `Atacar` y `Morir` y el parámetro bool `Moving`. Ningún script vive en la vista: `EnemySystem` manda `Moving` solo cuando cambia, dispara `Atacar` en el golpe melee y en el disparo, y en una muerte a manos del jugador reproduce `Morir` y recién devuelve la vista al pool cuando termina el clip (la explosión del kamikaze lo oculta en el acto). `PlayerAnimationSystem` hace lo mismo con el jugador: el Tajo va en una capa de torso para que las piernas sigan caminando, y al morir el Animator pasa a tiempo real porque la derrota pausa el juego. Los hashes están en `CharacterAnimation`. Sin Animator (las primitivas de prueba) todo sigue funcionando sin animar.
- **Audio:** ningún sistema de gameplay conoce al audio. Ver la sección [Audio](#audio).
- **Mapas:** hay dos, cada uno en su escena con su propio Bootstrap: **El Santuario** (`Game.unity`, generado por `DungeonArenaBuilder`) y **Las Catacumbas** (`Game_2.unity`, hecho a mano y conectado con *Opti > Mapa > Conectar gameplay a la escena abierta*). Comparten `GameConfig` y `UiSkin`. El menú principal muestra una ficha por mapa (`UiSkin.maps`) y elegir otra carga su escena con `GameFlow.LoadMap`.
- **Para probar rápido:** bajá `roundDuration` en `WaveConfig` (por ejemplo a 10 s) para llegar a las rondas pesadas y perfilar.

## Game Loop

1. `Bootstrap.Awake()` crea el `GameContext`, que construye todos los servicios y sistemas.
2. `PlayerLoopDriver.Install()` agrega tres callbacks al PlayerLoop (en las fases Update, FixedUpdate y PreLateUpdate).
3. En cada frame, `UpdateManager.Tick(fase, dt)` recorre los sistemas registrados en esa fase:
   - **Orden:** por `UpdateOrder` (Input → Player → Waves → Enemies → … → UI).
   - **Frecuencia:** con `Interval = 0` el sistema corre todos los frames, y con `Interval > 0` corre cada N segundos y recibe el tiempo acumulado. Por ejemplo, el spawner y la UI de texto no necesitan correr en cada frame.
   - **Pausa:** si `IPauseService.IsPaused`, se saltean los sistemas `Pausable`. La pausa también pone `Time.timeScale = 0`, así que la física y las partículas se detienen.
4. `Bootstrap.OnDestroy()` desengancha el PlayerLoop y limpia las suscripciones, para no dejar memory leaks entre escenas.

## Cómo agregar un sistema

```csharp
public sealed class EnemySystem : IUpdatable
{
    private readonly IEventBus _events;

    public EnemySystem(IUpdateScheduler scheduler, IEventBus events)
    {
        _events = events;
        scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Enemies));
    }

    public void Tick(float deltaTime) { /* mover todos los enemigos activos */ }
}
```

Luego se lo construye en `GameContext.InstallGame(...)`.

## Audio

Es un módulo de clases C# puras. No agrega MonoBehaviours ni Singletons, y se arma en `GameContext.InstallAudio`.

```
Sistemas de gameplay ──publican eventos struct──► EventBus
                                                    │
        ┌───────────────┬───────────────┬───────────┴──────┐
   PlayerAudio      EnemyAudio      WorldAudio        MusicDirector     (traducen evento → sonido)
        └───────┬───────┴───────┬───────┘                  │
           ISoundPlayer    ITrackPlayer (ambiente)    ITrackPlayer (música)
                │               │                          │
           SfxService    CrossfadeTrackPlayer      CrossfadeTrackPlayer
       (voces en pool por canal: VoiceAllocator)
```

| Pieza | Responsabilidad (SOLID) |
|---|---|
| `SoundCue` (ScriptableObject) | Datos de un sonido: clips, canal, volumen, rango de pitch, 2D/3D, importancia, tope de copias e intervalo mínimo. Se lee en cada reproducción, así que los cambios en Play Mode se escuchan al instante. |
| `AudioConfig` (ScriptableObject) | Volumen general y por canal, voces por canal, atenuación 3D, música y qué `SoundCue` va con cada evento (`PlayerSoundSet`, `EnemySoundSet`, `WorldSoundSet`). |
| `SfxService` : `ISoundPlayer` | Reproduce efectos. Filtra en O(1) (tope de copias e intervalo del cue) y pide voz al `VoiceAllocator` de su canal. |
| `VoiceAllocator` | C# puro y testeado. Voz libre en O(1); si no hay, corta la menos importante en O(log n) con un `IndexedMinHeap`; libera las que terminaron sin recorrer todas. |
| `CrossfadeTrackPlayer` : `ITrackPlayer` | Dos AudioSources con fundido cruzado. Una instancia para la música y otra para el ambiente (misma clase, distinta configuración). |
| `PlayerAudio`, `EnemyAudio`, `WorldAudio` | Uno por dominio. Se suscriben a eventos y llaman a `ISoundPlayer`. Para sumar un sonido no se toca `SfxService` (abierto/cerrado). |
| `MusicDirector` | Música por estado: menú, temas de ronda que se intensifican con las waves, victoria y derrota. Baja la música en la pausa. |
| `PersistentMusic` + `MusicHandoff` | El reproductor de música vive en un objeto `DontDestroyOnLoad` y pasa de escena en escena: al reiniciar o cambiar de mapa no se corta. `MusicHandoff` lo guarda el Bootstrap y se lo da a cada `GameContext`, que lo vuelve a registrar en su UpdateManager (`CrossfadeTrackPlayer.Attach`). Se destruye en `Application.quitting`. |
| `AudioVolumes` : `IAudioVolumes` | Volumen efectivo por canal, leído en vivo del config. Es el punto de entrada para un futuro menú de opciones. |
| `AudioPauseBinding` | Pausa todo el audio con `AudioListener.pause` (salvo música y sonidos marcados `playDuringPause`) y lo despausa en `Dispose`. |

Todas las suscripciones se deshacen en `Dispose` (las registra `GameContext.Track`). Los AudioSources cuelgan de `[Pools]/[Audio]` y se destruyen con el contexto.

## Setup en Unity

1. Abrir el proyecto con Unity `6000.3.13f1` y esperar a que compile.
2. Abrir `Assets/_Project/Scenes/Game.unity` y darle Play. Desde el menú principal se elige el mapa. Las dos escenas ya están en Build Settings (`Game` primera).

Las escenas, las configs de `Generated/` y los bakes están en el repo. **Opti > Crear escena de prueba** regenera `Game.unity` y `Generated/` desde cero y pierde el bake y los ajustes a mano, así que solo sirve para arrancar de nuevo. Si se corre, después hay que volver a bakear (*Opti > Mapa > Bakear luces y oclusión*), correr *Opti > Mapa > Optimizar render del nivel* en las dos escenas y *Opti > Mapa > Conectar gameplay a la escena abierta* en `Game_2`.
