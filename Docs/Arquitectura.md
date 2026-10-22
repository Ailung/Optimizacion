# Arquitectura

Juego tipo *Vampire Survivors* en 3D (Unity 6, URP) para el Trabajo Final de Optimización de Videojuegos.

## Principios (exigidos por la consigna)

| Restricción | Cómo se cumple |
|---|---|
| Máx. 3 MonoBehaviours propios | `Bootstrap` es el único hasta ahora. Toda la lógica vive en clases C# puras. |
| Custom Update Manager, sin `Update()` | `UpdateManager` se engancha al **PlayerLoop** de Unity con `PlayerLoopDriver`. No existe ningún `Update()`, `FixedUpdate()` ni `LateUpdate()` propio. |
| Sin Singletons | Inyección de dependencias por constructor desde `GameContext` (composition root). Hay cero Singletons. |
| Sin referencias directas innecesarias | Los sistemas reciben interfaces (`IUpdateScheduler`, `IEventBus`, `IPauseService`) y se comunican por eventos. |
| Máx. 10 campos expuestos | La configuración va en ScriptableObjects (próximamente). |
| Object Pooling | `ObjectPool<T>` y `GameObjectPoolFactory`, con prewarm y tope de tamaño. |

## Estructura

```
Assets/_Project/
  Scripts/                  (asmdef Opti.Runtime)
    Bootstrap/              Bootstrap (MonoBehaviour) y GameContext (composition root)
    Core/Loop/              UpdateManager, PlayerLoopDriver, fases, orden e intervalos
    Core/Pause/             PauseService (pausa por motivos: menú, level-up, game over)
    Core/Events/            EventBus tipado con eventos struct (sin basura)
    Core/Pooling/           ObjectPool<T>, pools de GameObjects
  Tests/EditMode/           Tests del core (Window > General > Test Runner)
```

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

En la escena de gameplay, crear un GameObject vacío llamado `Bootstrap` y agregarle el componente `Bootstrap`.
