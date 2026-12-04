# Guía del código

Cómo está armado el proyecto, a grandes rasgos. Para el detalle de cada restricción, ver [Arquitectura.md](Arquitectura.md), y para las técnicas de optimización, [TecnicasDeOptimizacion.md](TecnicasDeOptimizacion.md). El código está en `Assets/_Project/`.

## 1. La idea central

Unity normalmente funciona con **un script por objeto**: cada enemigo tiene su `MonoBehaviour` con su `Update()`. La consigna prohíbe justamente eso, así que el proyecto se dio vuelta:

- **Los GameObjects son solo dibujos.** Un enemigo en la escena es una cápsula con un material, sin ningún script propio.
- **La lógica vive en "sistemas"**, que son clases C# comunes (no MonoBehaviour). Por ejemplo, un único `EnemySystem` mueve a *todos* los enemigos en un solo `for`.
- **Un único MonoBehaviour, `Bootstrap`,** arranca todo al abrir la escena y lo apaga al cerrarla.

## 2. El arranque: Bootstrap y GameContext

```
Bootstrap (MonoBehaviour)          → solo tiene Awake() y OnDestroy()
   └── crea GameContext            → el "composition root"
          ├── crea cada servicio y sistema con new
          ├── les pasa por constructor lo que necesitan (inyección de dependencias)
          └── engancha el Game Loop
```

- `Bootstrap.cs` tiene **un solo campo** en el Inspector, `SceneReferences`, con lo que la escena le tiene que dar: la config, el jugador, la cámara, el skin de la UI y, opcionales, el `LevelConfig` del mapa y las luces de los braseros que parpadean. Los barriles no están en la escena: salen de un pool.
- Cada mapa es **una escena con su propio Bootstrap**: `Game.unity` (El Santuario) y `Game_2.unity` (Las Catacumbas). Las dos usan el mismo `GameConfig` y el mismo `UiSkin`, así el balance es uno solo.
- Lo único que pasa de una escena a otra es la **música**: el Bootstrap guarda en un campo `static` un `MusicHandoff` que le entrega a cada `GameContext` el mismo reproductor (ver [Audio](#12-audio)). Es estado del Bootstrap, que es el único Singleton que permite la consigna, y nadie lo consulta desde afuera.
- `GameContext.cs` es el único lugar donde se ve **cómo se conecta todo**. Si querés entender quién depende de quién, leé el método `InstallGame`: va en orden, creando jugador, VFX, enemigos, combate, proyectiles, armas, progresión, flujo, rondas, UI y audio (`InstallAudio`).
- **Inyección de dependencias:** ningún sistema "busca" a otro. Por ejemplo, `RoundSystem` recibe un `IEnemySpawner` en el constructor y no sabe que detrás está `EnemySystem`. Por eso no hay Singletons ni `FindObjectOfType`.

## 3. El Game Loop: UpdateManager + PlayerLoop

Es lo más importante para la nota (Custom Update Manager obligatorio).

- `PlayerLoopDriver.cs` le agrega a Unity **tres funciones propias** dentro de su ciclo interno (el *PlayerLoop*), en las fases Update, FixedUpdate y LateUpdate. Así Unity nos llama cada frame **sin que exista ningún `Update()`** en el proyecto.
- Esas funciones llaman a `UpdateManager.Tick(fase, deltaTime)`, que recorre los sistemas registrados.
- Cada sistema se registra una vez en su constructor:

```csharp
scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Enemies));
```

Al registrarse, cada sistema define:

| Qué | Para qué |
|---|---|
| **Fase** (Update / Fixed / Late) | En qué momento del frame corre. La cámara corre en Late, después de que todo se movió. |
| **Orden** (`UpdateOrder`) | Quién corre antes. El orden es Input → Player → Waves → Enemies → Projectiles → Combat → Pickups → VFX → Camera → UI. |
| **Intervalo** | 0 significa todos los frames (frecuente). `Every(0.25f)` significa 4 veces por segundo (no frecuente), y así está la UI. |
| **Pausable** | Si el juego está en pausa, los pausables no corren. La UI no es pausable, porque tiene que responder en pausa. |

Al cerrar la escena, `Dispose()` saca esas funciones del PlayerLoop. Si no lo hiciéramos, quedarían colgadas, y eso sería un memory leak, que en la consigna es desaprobación automática.

## 4. La pausa

`PauseService` maneja la pausa **por motivos que se acumulan**: menú inicial, pausa (Esc), level-up y game over.

Cada escena arranca en el **menú principal**, con el mapa de fondo y el juego pausado. Desde ahí `GameFlow.LoadMap` carga la escena del mapa elegido (solo desde el menú, y si no es la actual); `Restart` recarga la escena actual por su índice en Build Settings.

- Si abrís la pausa durante la elección de upgrade y después la cerrás, el juego sigue pausado hasta que elijas el upgrade.
- Al pausar pone `Time.timeScale = 0`, así que también se frenan la física y las partículas, no solo nuestra lógica.

## 5. Comunicación entre sistemas: EventBus

Cuando un sistema tiene que avisar algo sin conocer a quién le importa, **publica un evento**:

```
EnemySystem mata un enemigo
   └── publica EnemyKilled { posición, XP }
          ├── PickupSystem lo escucha → suelta un alma de XP
          └── GameUiPresenter lo escucha → suma una baja en el HUD
```

`EnemySystem` no sabe que existen la UI ni las almas. Los eventos son `struct`, así que publicarlos no genera basura para el GC. Todos los eventos están en `Game/Events/GameEvents.cs`.

## 6. Object Pooling

`ObjectPool<T>` (`Core/Pooling`) guarda objetos ya creados y los recicla:

- **Prewarm:** al empezar se crean N objetos desactivados.
- **Get():** activa uno del pool en lugar de usar `Instantiate`.
- **Release():** lo desactiva y lo devuelve en lugar de usar `Destroy`.
- **Tope de tamaño:** si se llena, devuelve `null` en lugar de crecer sin control. Así la memoria no puede crecer indefinidamente.

Se usan pools para enemigos, proyectiles (los del jugador y los enemigos), almas de XP (un pool por tamaño), curaciones, pergaminos y todos los efectos de partículas.

## 7. Recorrido de un frame típico

1. **PlayerSystem** lee WASD y espacio, y mueve el `CharacterController`.
2. **NavigationField** (4 veces por segundo) recalcula el flow field si el jugador cambió de celda. **RoundSystem** descuenta el tiempo de la ronda y spawnea enemigos según las curvas de dificultad. Si se terminó el tiempo, pasa a la ronda siguiente o declara la victoria.
3. **EnemySystem**:
   - para cada enemigo, le pregunta a su comportamiento (`MeleeBehaviour`, `RangedBehaviour` o `KamikazeBehaviour`) hacia dónde moverse y si ataca;
   - si la recta hasta el jugador está bloqueada (baranda, columnas, la plataforma vista desde abajo), cambia esa dirección por la del **flow field** de `NavigationField`, que lleva por los huecos del anillo y las escaleras;
   - les suma una fuerza de separación para que no se encimen, y no los deja entrar en el cuerpo del jugador (la suma de los dos radios, en el plano);
   - frena los pasos inválidos (más de 0,6 m de desnivel) deslizándolos contra el borde, y les da la altura del piso leyendo la grilla de alturas (sin `LevelConfig`, vuelve al raycast al piso cada 4 frames);
   - reconstruye la **grilla espacial**.
4. **ProjectileSystem** mueve las balas y, consultando la grilla, chequea si tocaron algo.
5. **WeaponSystem** descuenta el cooldown de cada arma, y las que están listas disparan.
6. **PickupSystem** atrae las almas de XP cercanas y suma la XP, funde las almas chicas en grandes (dos veces por segundo), y aplica la curación y los pergaminos de los barriles apenas se toman (**PowerUpEffects**: imán, escudo, agua bendita o reloj de arena). **DestructibleSystem** (4 veces por segundo) hace aparecer un barril cada tanto y devuelve al pool los que quedaron lejos.
7. **VfxService** devuelve al pool las partículas que terminaron. En la misma fase, **PlayerDamageFeedback** tiñe de rojo y hace parpadear al jugador después de un golpe (con `MaterialPropertyBlock`, sin instanciar materiales); fuera de un golpe no hace nada.
8. **SfxService** libera las voces de audio que terminaron (solo esas, sin recorrer todas), y **CrossfadeTrackPlayer** avanza los fundidos de la música y del ambiente.
9. **CameraFollowSystem** sigue al jugador (fase Late) y tiembla un instante cuando recibe daño. La UI suma un borde rojo en su propio Canvas que se desvanece con `CanvasRenderer.SetAlpha`. Los tres escuchan el evento `PlayerDamaged`.
10. **GameUiPresenter** actualiza los textos, solo 4 veces por segundo y solo si algo cambió.

## 8. La grilla espacial (optimización de CPU)

Para saber qué enemigos tocó una bala, lo ingenuo es comparar la bala contra **todos** los enemigos: 300 enemigos × 50 balas son 15.000 comparaciones por frame.

`SpatialGrid` divide el mapa en celdas de 2×2 m. Cada frame anota en qué celda está cada enemigo, y una consulta por radio solo mira las celdas cercanas. Así se reemplazan las colisiones físicas (`OnTriggerEnter`, que además necesitaría un MonoBehaviour por enemigo) por cuentas de distancia baratas.

Cada cuerpo es un círculo en el plano: `EnemyConfig.radius` y `PlayerConfig.radius`. Los valores salen de medir los modelos de `Content/Personajes` (el radio que cubre ~90% de los vértices del cuerpo, sin las puntas de espada, escudo o bastón): caballero 0,4, esqueleto 0,35, hechicero 0,4 y goblin 0,35 (antes 0,5 / 0,5 / 0,5 / 0,4). Un golpe toca a un enemigo cuando el área del arma llega al borde de su círculo.

## 9. Armas y upgrades

- `IWeapon` / `WeaponBase` resuelven el nivel, el cooldown (escalado por velocidad de ataque) y el daño (escalado por nivel y pasivas).
- Hay cuatro armas:
  - **Tajo** (melee inicial): golpe en semicírculo cada 2,5 s, orientado hacia el enemigo más cercano. Se ve como una media luna de acero del tamaño del área de daño.
  - **Cuchillos:** dagas arrojadizas al enemigo más cercano (la punta mira hacia donde vuelan; el prefab la escala a ~0,9 m para que se lea desde la cámara).
  - **Escudos** (`WeaponKind.Orbit`): escudos guardianes que giran alrededor tuyo, con el frente hacia afuera y muy inclinado hacia arriba (`OrbitWeapon.FaceUpTilt`), así se ven de frente desde la cámara en toda la vuelta.
  - **Rayo:** una lanza de luz con un círculo rúnico cae sobre los enemigos más cercanos. La lanza se apaga hacia arriba con una textura de degradé y las chispas son puntos suaves aditivos.
  - Los modelos y efectos los genera `Editor/WeaponPrefabBuilder` al crear la escena de prueba. La daga sale de `Content/Models/Armas/Daga.fbx` (fuente en `Art/Armas/Armas.blend`); si no está, queda el cubo de prueba.
- **Autoapuntado:** las armas buscan el objetivo con `IEnemyRegistry.FindNearest`, que usa la grilla espacial, y calculan la dirección con `AutoAim.DirectionTo`. Si no hay ningún enemigo en rango, atacan hacia donde mira el jugador.
- **Al subir de nivel**, `ExperienceSystem` publica `LevelUpReached` y `UpgradeSystem` pausa el juego y ofrece 3 opciones. Se aplican las reglas de tu concept: máximo 5 upgrades distintos, cada uno hasta nivel 5, y el Tajo no cuenta para el máximo.

## 10. Configuración (ScriptableObjects)

Todos los números del juego están en assets de `Generated/Config`, no en el código: vida y velocidad de cada enemigo, curvas de dificultad, daño de las armas, XP por nivel, etc. Así cada script tiene 10 campos o menos, y se puede balancear el juego sin tocar código.

Lo propio de cada mapa (grilla de navegación, parpadeo de luces y corte de decoración) va en un `LevelConfig` por escena, fuera de `Generated/`: el de Las Catacumbas es `Content/Levels/Game_2_LevelConfig`. La lista de mapas del menú está en el `UiSkin` (`maps`: nombre, descripción, escena y plano).

## 11. UI (Canvas uGUI, estilo "Pergamino de guerra")

- La UI se arma **por código** al iniciar, a partir de un `UiSkin` (ScriptableObject con los sprites, las fuentes y los colores). La escena solo guarda la referencia al skin en el Bootstrap: no hay Canvas armados a mano ni referencias a cada botón.
- `GameUiPresenter` (C# puro) crea las pantallas y muestra la que corresponde según `GameFlow`: `MainMenuScreen`, `HudScreen`, `LevelUpScreen`, `PauseScreen`, `ResultScreen` y `DamageFlashOverlay`.
- **Menú principal con selector de mapa:** `MainMenuScreen` muestra una ficha por cada `MapEntry` del skin (nombre, descripción y plano). La del mapa actual va marcada con el marco azul; tocar otra llama a `GameFlow.LoadMap`, y la escena nueva abre el mismo menú con su ficha marcada. Con menos de dos mapas queda la carta chica sin fichas. Los planos son los sprites `Map_Game` y `Map_Game_2` de `UI/Sprites`, dentro del mismo atlas.
- Cada pantalla hereda de `UiScreen` y tiene **su propio Canvas**. Ocultarla **apaga el componente Canvas** (y el GraphicRaycaster), nunca el GameObject, y **desregistra su lógica** del UpdateManager.
- Cartas de mejora, sellos del arsenal y avisos flotantes son vistas en **pool** (`PooledUiView` + `ObjectPool<T>`).
- Los sprites están en un único **SpriteAtlas** y se tiñen con `Image.color`: rojo lacre para armas, azul para pasivas y escudo.
- Para generar o regenerar los assets: **Opti > UI > Generar skin de UI** (también lo hace "Crear escena de prueba").

## 12. Audio

El audio funciona igual que el resto: **los sistemas de gameplay no saben que existe**. Solo publican eventos (`PlayerDamaged`, `EnemyKilled`, `WeaponFired`, `PickupCollected`, etc.), y cuatro clases los traducen a sonidos:

| Clase | Qué suena |
|---|---|
| `PlayerAudio` | Daño, muerte, salto, subir de nivel, recoger XP o curación y el ataque de cada arma |
| `EnemyAudio` | Golpes, muertes (con sonido propio para el élite), aparición del élite, explosiones y disparos |
| `WorldAudio` | Loop de ambiente durante la partida, barriles rotos y aviso de ronda nueva |
| `MusicDirector` | Música del menú, temas de ronda que se intensifican con las waves, victoria y derrota |

**Cómo se configura (sin tocar código):**

- Cada sonido es un asset **`SoundCue`**: clips (se elige uno al azar sin repetir), canal, volumen, rango de pitch, 2D o 3D, importancia, cuántas copias pueden sonar a la vez y el intervalo mínimo entre dos reproducciones.
- **`AudioConfig`** junta todo: volumen general, volumen y cantidad de voces de cada canal (Jugador, Enemigos, Mundo, Música), atenuación 3D, música y qué `SoundCue` va con cada evento. Un hueco vacío significa que ese evento no suena, sin errores.
- Los valores se leen al reproducir, así que se pueden ajustar **en Play Mode** y se escuchan al instante.

**Por qué es rápido:**

- **Pooling de voces:** cada canal crea sus AudioSources al inicio y las recicla. No hay `AddComponent` ni `Instantiate` durante el juego.
- **Filtro antes de buscar voz:** si un sonido ya llegó a su tope de copias o sonó hace muy poco, se descarta en O(1). Con 50 enemigos golpeados en el mismo frame suenan 4 impactos, no 50.
- **Robo de voces por importancia:** si el canal está lleno, `VoiceAllocator` corta la voz menos importante en O(log n) usando un heap. Un sonido nuevo menos importante que todos los que suenan se descarta. Y como cada canal tiene sus propias voces, la horda nunca deja mudo al jugador.
- **Sin recorrer todas las voces:** las que terminan se sacan de un heap ordenado por hora de fin, así que cada frame cuesta solo lo que terminó.
- **Pausa:** `AudioListener.pause` congela todos los efectos de una vez. La música sigue, más baja, en el menú de pausa.
- **Música persistente:** el reproductor de música (`PersistentMusic`) vive en un objeto `[Música]` con `DontDestroyOnLoad`. Al reiniciar o cambiar de mapa, `MusicHandoff.Acquire` lo reutiliza y lo vuelve a registrar en el UpdateManager de la escena nueva (`CrossfadeTrackPlayer.Attach`): si la escena pide el mismo tema no se corta, y si pide otro pasa con el fundido cruzado. Se destruye al cerrar la aplicación. El ambiente sí se crea por escena.

## 13. La herramienta de editor

> ⚠️ `Game.unity` y `Game_2.unity` están en el repo con sus luces bakeadas y la decoración combinada. **No corras "Crear escena de prueba" sobre el proyecto actual**: regenera `Game.unity` y `Generated/` desde cero, y se pierden el bake y los ajustes a mano. Si hace falta, después hay que volver a correr "Bakear luces y oclusión", "Optimizar render del nivel" y "Conectar gameplay a la escena abierta" en `Game_2`.

`Editor/PlaceholderSceneBuilder.cs` agrega el menú **Opti > Crear escena de prueba**, que genera todo lo necesario para jugar: mapa con plataformas y rampas, barriles, jugador, luces con sombras, prefabs de enemigos, proyectiles y partículas, todas las configs y la UI, y lo conecta al Bootstrap. `PlaceholderAudioBuilder` sintetiza sonidos y temas placeholder (WAV en `Generated/Audio`) y arma el `AudioConfig` con sus `SoundCue`. `DungeonArenaBuilder` arma el mapa **Santuario central** con los modelos del Fantastic Dungeon Pack cuando está importado: plataforma de 16 × 16 m a 2 m con cuatro escaleras y braseros, anillo de barandas a ±16 m con huecos frente a las escaleras, columnas en las esquinas, paredes, antorchas y decoración. También tiene el menú **Opti > Mapa > Reconstruir mapa dungeon** para cambiar solo el mapa de la escena abierta. `SanctuaryLighting` configura el bake (sol Mixed con Shadowmask, GI y AO baked, light probes y reflection probe) y agrega el menú **Opti > Mapa > Bakear luces y oclusión**.

Los menús para los mapas hechos a mano y el render:

| Menú | Qué hace |
|---|---|
| **Opti > Mapa > Conectar gameplay a la escena abierta** (`LevelGameplaySetup`) | Le agrega el juego completo (Bootstrap, jugador, cámara, UI y audio) a un nivel armado a mano, como `Game_2`, con los mismos configs que `Game`. Pone colliders en las paredes y barandas que vienen sueltas de un FBX, pasa los props a la capa *Decor*, crea el `LevelConfig` del nivel en `Content/Levels/` y agrega la escena a Build Settings. El jugador aparece en el objeto `PlayerSpawn` si existe. Se puede volver a correr: reconecta las referencias. |
| **Opti > Mapa > Optimizar render del nivel** (`LevelRenderOptimizer`) | Baja los draw calls de la escena abierta sin cambiar el juego: far plane de la cámara a 80 m, sin sombras en estáticos chicos (< 2 m) y combina la decoración estática sin lightmap en una malla por material y celda de 16 m (en `Content/Levels/<escena>/`). No combina lo que tiene o va a tener lightmap. Se puede volver a correr; conviene después de bakear. |
| **Opti > Mapa > Bakear luces y oclusión** (`SanctuaryLighting`) | Bake de luces, light probes, reflection probe y occlusion culling. |
| **Opti > Personajes > Aplicar modelos a la escena** (`CharacterModelsSetup`) | Pone los modelos low-poly del caballero y los enemigos. |

Para agregar **solo el audio** a la escena que ya tenés, sin regenerar nada, está el menú **Opti > Audio > Agregar sonidos de prueba**. Crea los mismos sonidos en `Assets/_Project/Audio/Placeholder` y los conecta a tu `GameConfig`.

Cuando tengas el asset de la Asset Store, solo reemplazás los prefabs en las configs. Con los sonidos pasa lo mismo: cambiás los clips de los `SoundCue` y de la música. El paso a paso de ambos está en [SubirAssets.md](SubirAssets.md).

## 14. Cómo agregar algo nuevo (arquitectura escalable)

- **Un enemigo nuevo:** creás una clase que implemente `IEnemyBehaviour`, la registrás en el diccionario de `EnemySystem` y le hacés su `EnemyConfig`.
- **Un arma nueva:** creás una clase que herede de `WeaponBase`, le agregás un `case` en `WeaponSystem.Create` y le hacés su `WeaponConfig`.
- **Un sistema nuevo:** creás una clase que implemente `IUpdatable` y se registre en el constructor, y la construís en `GameContext.InstallGame`.
- **Un sonido nuevo:** si el evento ya existe, creás un `SoundCue` y lo asignás en `AudioConfig`. Si es un evento nuevo, el sistema publica un `struct` y el `*Audio` de su dominio lo escucha.

En ninguno de estos casos hay que tocar el resto del código.

## 15. Chuleta de restricciones para la defensa

| Restricción | Dónde se ve |
|---|---|
| ≤ 3 MonoBehaviours | Hay uno solo: `Bootstrap.cs`. |
| Custom Update Manager | `Core/Loop/UpdateManager.cs` y `PlayerLoopDriver.cs` |
| Sin Update/FixedUpdate/LateUpdate | No existe ninguno. El PlayerLoop llama al UpdateManager. |
| Un solo Singleton | El Bootstrap, que además guarda la música entre escenas (`MusicHandoff`, privado). El resto es inyección por constructor en `GameContext`. |
| Sin referencias directas innecesarias | Interfaces (`IEnemyRegistry`, `IPlayerTarget`, etc.) y `EventBus` |
| ≤ 10 campos expuestos | `Bootstrap` tiene 1 campo y las configs tienen 10 o menos. |
| Object Pooling | `Core/Pooling/ObjectPool.cs`, usado por enemigos, proyectiles, pickups y VFX. El audio recicla un número fijo de voces por canal (`SfxService` + `VoiceAllocator`). |
| Sin memory leaks | Pools con tope, `Dispose()` que desengancha el PlayerLoop y limpia los eventos |
| Pausa real | `PauseService`: frena los sistemas pausables y pone `timeScale` en 0. |
