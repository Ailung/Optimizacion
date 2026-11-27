# CLAUDE.md

Guía para Claude (y cualquier agente) que trabaje en este repo. El usuario escribe en español: respondé, comentá el código y documentá en español.

## Qué es

**Opti Survivors**: juego 3D tipo *Vampire Survivors* en Unity `6000.3.13f1` (URP) para el **Trabajo Final de Optimización de Videojuegos**. La nota depende sobre todo de la **arquitectura** y de las **métricas de rendimiento**, no del contenido del juego.

- WASD + salto (espacio), Esc pausa. Ataque melee automático (Tajo) cada 2,5 s.
- 20 rondas de 1 minuto (`WaveConfig.roundDuration`), élite cada 5 rondas. Morir = game over, pasar la última = victoria.
- Enemigos: melee, a distancia (proyectil) y kamikaze. Sueltan almas de XP (3 tamaños; las chicas se funden en grandes); al subir de nivel se pausa y se elige 1 de 3 upgrades (cada uno hasta nivel 5, máximo 5 upgrades distintos; el Tajo no cuenta).
- Barriles que aparecen cada cierto tiempo alrededor del jugador y sueltan curación o un pergamino: imán (atrae todas las almas), escudo (invulnerabilidad), agua bendita (daño en área) o reloj de arena (congela enemigos). El efecto se aplica al tomarlo. La pasiva Suerte mejora las chances (`LootConfig`).

## Restricciones duras de la consigna

Romper cualquiera de estas baja la nota o desaprueba. Antes de proponer un cambio, verificá que no viole ninguna.

| Regla | Cómo se cumple hoy |
|---|---|
| **Máx. 3 MonoBehaviours propios** (4 → nota máx 9, 5 → máx 8, >5 no se acepta) | Hay **uno solo**: `Bootstrap`. No agregues otro sin consultarlo con Alan. |
| **Custom Update Manager; prohibido `Update`/`FixedUpdate`/`LateUpdate`** (solo `Awake`) | `UpdateManager` enganchado al PlayerLoop por `PlayerLoopDriver`. Todo sistema implementa `IUpdatable` y se registra en `IUpdateScheduler`. |
| **Un único Singleton (el Bootstrap) / Service Locator** | Cero singletons: inyección por constructor desde el composition root `GameContext`. |
| **Sin `FindObjectOfType`, `GameObject.Find`, ni referencias directas innecesarias** | Dependencias por constructor; comunicación por interfaces (`IEnemyRegistry`, `IPlayerTarget`, …) y `EventBus`. `GetComponent` solo al inicializar, nunca en `Tick`. |
| **≤ 10 campos expuestos por script** | El resto va en ScriptableObjects (`Game/Config`). Para agrupar settings sin sumar campos, usar una clase `[Serializable]` anidada (ej. `EliteSettings`). |
| **Pooling** de enemigos, proyectiles y VFX | `ObjectPool<T>` con prewarm y tope. Nada de `Instantiate`/`Destroy` en gameplay. |
| **≤ 500 draw calls** en gameplay con waves avanzadas | GPU Instancing, sin sombras en objetos chicos, UI en Canvas separados con SpriteAtlas único. Ver `Docs/TecnicasDeOptimizacion.md`. |
| **60 FPS en build Standalone** | Sistemas en lote, grilla espacial, trabajo repartido entre frames. |
| **≤ 10 warnings propios** | Compilar con cero warnings. |
| **Luces y sombras obligatorias** | Luz direccional con sombras en la escena generada. |
| **Desaprobación automática:** StackOverflow, memory leak, errores de runtime persistentes | `GameContext.Dispose` desengancha el PlayerLoop, limpia suscripciones y destruye pools. |

Entregables de profiling (los hace Alan en local): capturas del CPU Profiler (GC Alloc + draw calls) con waves activas, 2+ snapshots del Memory Profiler y comparación pooling vs Instantiate/Destroy.

## Arquitectura

Los GameObjects son **solo vistas**; la lógica vive en **sistemas C# puros** que recorren listas de datos.

```
Bootstrap (MonoBehaviour: solo Awake/OnDestroy, 1 campo SceneReferences)
  └── GameContext (composition root)
        ├── crea servicios y sistemas con new, inyecta por constructor (ver InstallGame)
        ├── PlayerLoopDriver.Install() → UpdateManager.Tick(fase, dt)
        └── Dispose() al destruir la escena
```

- **Loop:** cada sistema se registra en su constructor, p. ej. `scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Enemies));`. Una registración define fase (Update/Fixed/Late), orden (`UpdateOrder`: Input → Player → Waves → Navigation → Enemies → Projectiles → Combat → Pickups → VFX → Audio → Camera → UI), intervalo (`Every(0.25f, …)` para lo no frecuente) y si es pausable.
- **Pausa:** `PauseService` con motivos acumulables (menú, Esc, level-up, game over); pone `Time.timeScale = 0`. La UI no es pausable.
- **Eventos:** `EventBus` tipado con eventos `struct` (sin GC), definidos en `Game/Events/GameEvents.cs`.
- **Colisiones:** por distancia sobre `SpatialGrid` (celdas de 2 m). Enemigos, balas y almas no tienen Collider ni Rigidbody.
- **Navegación:** `NavigationField` mide el mapa una vez (grilla de alturas de 1 m) y hace un BFS desde el jugador: los enemigos rodean barandas y suben escaleras sin NavMesh. Se configura en `LevelConfig` (asignado en el Bootstrap junto con las luces que parpadean); sin él, línea recta + raycast al piso.
- **Config:** todos los números del juego están en ScriptableObjects (`Generated/Config`), no en código.
- **UI:** Canvas uGUI armado por código desde `UiSkin` (sprites de un SpriteAtlas, fuentes TMP, colores) por `GameUiPresenter` (C# puro). Un Canvas por pantalla (`UiScreen`); **ocultar = apagar el componente Canvas, nunca el GameObject**, y la pantalla oculta desregistra su lógica del UpdateManager. Cartas, sellos y avisos en pools (`PooledUiView`). El HUD refresca 4 veces por segundo con dirty flag y `TMP_Text.SetText` (sin strings nuevos). Assets: **Opti > UI > Generar skin de UI**.
- **Audio:** C# puro, sin MonoBehaviour. Los sistemas de gameplay solo publican eventos; `PlayerAudio`, `EnemyAudio`, `WorldAudio` y `MusicDirector` los traducen a sonidos. `SfxService` tiene un pool fijo de AudioSources por canal (`VoiceAllocator`: voz libre O(1), robo por importancia O(log n)) y `CrossfadeTrackPlayer` maneja música y ambiente. Todo se configura en `AudioConfig` + `SoundCue` (ScriptableObjects). Sin `AudioConfig` en `GameConfig`, el juego corre en silencio.

### Carpetas

```
Assets/_Project/
  Scripts/                (asmdef Opti.Runtime, namespace Opti.*)
    Bootstrap/            Bootstrap, SceneReferences, GameContext
    Core/Loop/            UpdateManager, PlayerLoopDriver, UpdateOrder/Phase/Registration
    Core/Pause/           PauseService
    Core/Events/          EventBus
    Core/Pooling/         ObjectPool<T>, GameObjectPoolFactory
    Core/Collections/     IndexedMinHeap<T>, EnumSize<T>
    Game/Config/          ScriptableObjects y enums (EnemyKind, WeaponKind, …); Audio/ tiene AudioConfig y SoundCue
    Game/Audio/           SfxService, VoiceAllocator, CrossfadeTrackPlayer, MusicDirector, Player/Enemy/WorldAudio
    Game/Player/          PlayerSystem, PlayerStats
    Game/Enemies/         EnemySystem + IEnemyBehaviour (Melee, Ranged, Kamikaze)
    Game/Spatial/         SpatialGrid, NavigationField (flow field), SpawnRing
    Game/Combat/          CombatService, DestructibleSystem
    Game/Projectiles/     ProjectileSystem
    Game/Weapons/         WeaponSystem, WeaponBase, Tajo/Cuchillos/Orbes/Rayo, AutoAim
    Game/Progression/     ExperienceSystem, PickupSystem (almas, fusión, pergaminos), PowerUpEffects, UpgradeSystem
    Game/Waves/           RoundSystem
    Game/Flow/            GameFlow (menú → jugando ⇄ pausa → victoria/derrota)
    Game/UI/              GameUiPresenter, UiScreen + pantallas, vistas en pool, UiFactory
    Game/View/            CameraFollowSystem, feedback visual y LightFlickerSystem
    Game/Vfx/             VfxService
  Shaders/                PickupGlow.shader (brillo unlit de almas y pergaminos, vaivén y giro en el vertex shader), SlashArc.shader (media luna del Tajo)
  UI/                     Sprites/ (PNG del atlas), Fonts/ (TTF OFL), Skin/ (atlas, fuentes SDF y UiSkin generados)
  Editor/                 (asmdef Opti.Editor) PlaceholderSceneBuilder, PickupPrefabBuilder, WeaponPrefabBuilder, DungeonArenaBuilder, DungeonMaterials, SanctuaryLighting, UiSkinBuilder
  Tests/EditMode/         (asmdef Opti.Tests.EditMode) tests NUnit del core
  Generated/              salida del menú de escena de prueba (se regenera)
  Content/Models/Personajes/  FBX animados (Caballero, Esqueleto, Hechicero, Goblin) + paleta 4x4 (la usan también las armas)
  Content/Models/Armas/   Daga.fbx (proyectil de Cuchillos)
  Content/Personajes/     material, Animator Controllers y prefabs generados por Opti > Personajes (no se borra al regenerar)
Art/Personajes/           Personajes.blend: fuente de los modelos (rigs con IK, acciones Caminar/Atacar/Morir/Quieto)
Art/Armas/                Armas.blend: fuente de la daga
Docs/                     GuiaDelCodigo.md, Arquitectura.md, TecnicasDeOptimizacion.md, SubirAssets.md
```

### Cómo extender

- **Sistema nuevo:** clase que implementa `IUpdatable`, se registra en su constructor y se construye en `GameContext.InstallGame`.
- **Enemigo nuevo:** implementar `IEnemyBehaviour`, registrarlo en el diccionario de `EnemySystem` y crear su `EnemyConfig`.
- **Arma nueva:** heredar de `WeaponBase`, agregar el `case` en `WeaponSystem.Create` y crear su `WeaponConfig`.
- **Sonido nuevo para un evento que ya existe:** crear un `SoundCue` y asignarlo en `AudioConfig`, sin tocar código. **Para un evento nuevo:** publicar un evento `struct` desde el sistema de gameplay, sumar el campo `SoundCue` al `*SoundSet` del dominio (≤ 10 campos) y suscribirse en el `*Audio` correspondiente (registrar el cue en el constructor, desuscribir en `Dispose`).
- Si agregás un asset o setting que la escena necesita, generalo también desde `PlaceholderSceneBuilder` para que el menú lo cree.

## Reglas al escribir código

1. Nunca `Update()`, `FixedUpdate()` ni `LateUpdate()`; nunca un MonoBehaviour nuevo sin consultar.
2. Nada de `Instantiate`/`Destroy` en gameplay: usar `ObjectPool<T>` (el pool devuelve `null` si está lleno; manejarlo).
3. Cero alocaciones en `Tick()`: nada de `new` de clases/listas/arrays, strings, LINQ, lambdas ni closures. Reservar en el constructor y reutilizar (`Clear()`, swap-remove).
4. Comparar distancias con `sqrMagnitude`.
5. Tintes y cambios visuales por instancia con `MaterialPropertyBlock`, nunca `renderer.material` (rompe batching y crea materiales).
6. Todo lo que se suscribe o engancha tiene que limpiarse en `Dispose`.
7. Respetar el estilo existente: `sealed class`, campos `_camelCase`, comentarios XML `<summary>` en español, un tipo por archivo.
8. Al tocar arquitectura o técnicas, actualizar `Docs/` (y la tabla de restricciones si cambia el conteo de MonoBehaviours o campos).

## Verificar sin Unity

**Unity no corre en el contenedor de la nube.** Alan compila, juega y perfila en su máquina. Antes de entregar un cambio, validá lo que se pueda:

1. **Compilación:** instalar mono (`apt-get install -y mono-mcs`) y compilar `Assets/_Project/Scripts/**/*.cs` con `mcs -target:library -warn:4` contra **stubs mínimos** de `UnityEngine` / `UnityEngine.UI` / `TMPro` / `UnityEngine.InputSystem` / `UnityEngine.LowLevel` escritos en un directorio temporal (fuera del repo; no se commitean). Solo hace falta declarar los tipos y miembros que el código usa. Objetivo: **0 errores y 0 warnings**.
2. **Tests:** los tests de `Tests/EditMode` (UpdateManager, EventBus, ObjectPool) son NUnit y no dependen de la escena; se pueden compilar con los stubs + NUnit (paquete NuGet) y correr con un runner de consola. En Unity: Window > General > Test Runner > EditMode.
3. El editor (`Editor/PlaceholderSceneBuilder.cs`) usa `UnityEditor`; revisalo con cuidado porque los stubs suelen no cubrirlo.
4. En el PR, decí explícitamente qué se validó (compilación con stubs, tests) y qué **no** (comportamiento en el Editor, Profiler).

## Probar en Unity (lo hace Alan)

1. Abrir con Unity `6000.3.13f1`.
2. Menú **Opti > Crear escena de prueba**: genera `Assets/_Project/Scenes/Game.unity` (y la agrega al Build), con mapa con alturas, barriles, jugador, luces con sombras, prefabs, partículas, materiales, sonidos (usa `Audio/Placeholder/Config/AudioConfig` si existe, con los sonidos elegidos por el equipo; si no, sintetiza placeholders en `Generated/Audio`) y todas las configs en `Assets/_Project/Generated`, y conecta todo al `Bootstrap`. Si el Fantastic Dungeon Pack está importado, el mapa se arma con sus modelos (`DungeonArenaBuilder`); si no, con primitivas.
   - Para cambiar solo el mapa de la escena abierta, sin regenerar nada más: **Opti > Mapa > Reconstruir mapa dungeon** (reemplaza el objeto `Arena`).
   - Después de generar o reconstruir: **Opti > Mapa > Bakear luces y oclusión** (calcula el occlusion culling y lanza el bake de lightmaps; tarda unos minutos). Sin bake el sol se ve en tiempo real.
   - Para cambiar solo la UI de la escena abierta: **Opti > UI > Generar skin de UI** (configura los sprites, crea el SpriteAtlas, las fuentes SDF y el `UiSkin` en `UI/Skin`, lo asigna al Bootstrap y borra el objeto de la UI vieja de UI Toolkit si quedó). La primera vez pide importar *Window > TextMeshPro > Import TMP Essential Resources*.
3. Play en `Game.unity`. Para llegar rápido a rondas pesadas, bajar `roundDuration` en `WaveConfig`.
   - Para sumar solo el audio a una escena existente, sin regenerarla: **Opti > Audio > Agregar sonidos de prueba**. Crea clips, `SoundCue` y `AudioConfig` en `Assets/_Project/Audio/Placeholder` (fuera de `Generated/`) y los asigna al `GameConfig` del proyecto (o al seleccionado, si hay varios).
4. Si un cambio agrega prefabs o configs nuevas, hay que volver a correr el menú (regenera `Generated/`; las configs personalizadas conviene duplicarlas fuera de esa carpeta).
5. Para medir: build Development con *Autoconnect Profiler*; medir en el Editor infla los números.

## Flujo de trabajo

- Ramas `claude/...` y PR a `main`; Alan revisa y mergea.
- Commits y PR en estilo descriptivo; el PR explica antes/después, cómo, y qué se validó.
- Cuando llegue el asset de la Asset Store, se reemplazan los prefabs en las configs; el resto del código no debería cambiar. Paso a paso en `Docs/SubirAssets.md` (incluye la sección *Sonidos y música* para reemplazar clips).
