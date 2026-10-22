# Arquitectura

Juego tipo *Vampire Survivors* en 3D (Unity 6, URP) para el Trabajo Final de Optimización de Videojuegos.

## Principios (exigidos por la consigna)

| Restricción | Cómo se cumple |
|---|---|
| Máx. 3 MonoBehaviours propios | `Bootstrap` es el único hasta ahora. Toda la lógica vive en clases C# puras. |
| Custom Update Manager, sin `Update()` | `UpdateManager` se engancha al **PlayerLoop** de Unity con `PlayerLoopDriver`. No existe ningún `Update()`, `FixedUpdate()` ni `LateUpdate()` propio. |
| Sin Singletons | Inyección de dependencias por constructor desde `GameContext` (composition root). Hay cero Singletons. |
| Sin referencias directas innecesarias | Los sistemas reciben interfaces (`IUpdateScheduler`, `IEventBus`, `IPauseService`) y se comunican por eventos. |
| Máx. 10 campos expuestos | `Bootstrap` expone un solo campo (`SceneReferences`, 5 referencias). Toda la configuración va en ScriptableObjects de 10 campos o menos. |
| Object Pooling | `ObjectPool<T>` con prewarm y tope de tamaño para enemigos, proyectiles, gemas de XP, curaciones y VFX. |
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
    Game/Config/            ScriptableObjects: jugador, enemigos, waves, armas, pasivas, progresión, VFX
    Game/Player/            PlayerSystem (WASD + salto, vida) y PlayerStats
    Game/Enemies/           EnemySystem + IEnemyBehaviour (Melee, Ranged, Kamikaze)
    Game/Spatial/           SpatialGrid: consultas por radio en O(vecinos)
    Game/Combat/            CombatService (golpes en área/cono) y DestructibleSystem
    Game/Projectiles/       ProjectileSystem (jugador y enemigos)
    Game/Weapons/           WeaponSystem + armas: Tajo (melee), Cuchillos, Orbes, Rayo
    Game/Progression/       Experiencia, gemas/curaciones (PickupSystem) y UpgradeSystem
    Game/Waves/             RoundSystem: 20 rondas, curvas de dificultad, élite cada 5
    Game/Flow/              GameFlow: menú → jugando ⇄ pausa → victoria/derrota
    Game/UI/                GameUiPresenter (UI Toolkit)
    Game/View/              Cámara
  UI/                       GameUI.uxml, GameUI.uss, tema runtime
  Editor/                   Menú "Opti > Crear escena de prueba"
  Tests/EditMode/           Tests del core (Window > General > Test Runner)
```

## MonoBehaviours propios

1. `Bootstrap`, que es el único por ahora. Quedan 2 libres sin penalización.

Enemigos, proyectiles, gemas y efectos no tienen scripts: sus GameObjects son solo vistas que mueven los sistemas.

## Diseño del gameplay

- **Rondas:** 20 rondas de `roundDuration` segundos (60 por defecto). Las curvas de `WaveConfig` suben los spawns por segundo, la vida, la velocidad y la proporción de enemigos a distancia y kamikazes. Cada 5 rondas aparece un élite. Superar la última ronda da la victoria, y morir es game over.
- **Armas:** el jugador arranca con el Tajo (melee automático cada 2,5 s). Al subir de nivel se pausa el juego y se elige 1 de 3 opciones entre armas nuevas, mejoras y pasivas. Cada upgrade llega hasta nivel 5, y se pueden tener como máximo 5 upgrades distintos (el Tajo no cuenta).
- **Comunicación:** `EnemySystem` no conoce a la UI ni a los pickups. Publica `EnemyKilled` y cada interesado se suscribe. Los enemigos a distancia publican `EnemyProjectileFired`, y `ProjectileSystem` lo escucha.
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

Luego se lo construye en `GameContext.InstallGameplay(...)`.

## Setup en Unity

1. Abrir el proyecto y esperar a que compile.
2. Menú **Opti > Crear escena de prueba**. Genera `Assets/_Project/Scenes/Game.unity` y la agrega al Build. También crea materiales, prefabs, partículas y configs en `Assets/_Project/Generated` y conecta todo al `Bootstrap`.
3. Darle Play a `Game.unity`.

Para pasar a los assets de la Asset Store, reemplazá los prefabs dentro de las configs de `Generated/Config` (o duplicá las configs a otra carpeta, porque el menú regenera `Generated`).
