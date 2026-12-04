# Técnicas de optimización

Qué técnicas usa el proyecto, dónde están en el código, cuáles faltan aplicar y cómo medirlas. Los objetivos de la consigna son **60 FPS en build Standalone**, **un máximo de 500 draw calls** con waves avanzadas, **sin memory leaks** y **evidencia de profiling**.

Estados: ✅ implementado · 🔜 pendiente (para aplicar cuando el Profiler lo justifique)

---

## 1. CPU

| Estado | Técnica | Dónde / cómo |
|---|---|---|
| ✅ | **Custom Update Manager.** Un solo loop recorre todos los sistemas, en lugar de cientos de `Update()` que Unity invoca uno por uno desde C++. | `Core/Loop/UpdateManager.cs`, enganchado al PlayerLoop en `PlayerLoopDriver.cs` |
| ✅ | **Frecuencia por sistema.** Lo que no necesita correr en cada frame corre cada N segundos. | `UpdateRegistration.Every(0.25f, …)`. La UI se refresca 4 veces por segundo. |
| ✅ | **Sistemas en lugar de un script por entidad.** Un `for` sobre una lista de datos, sin un MonoBehaviour por enemigo. | `EnemySystem`, `ProjectileSystem`, `PickupSystem`, `VfxService` |
| ✅ | **Grilla espacial.** Las consultas por radio miran solo las celdas cercanas, no todos contra todos. | `Game/Spatial/SpatialGrid.cs`, usada en golpes, proyectiles y separación |
| ✅ | **Colisiones por distancia.** Enemigos, balas y almas no tienen Collider ni Rigidbody, y la física no los simula. | `CombatService`, `ProjectileSystem.HitPlayer` |
| ✅ | **Trabajo repartido entre frames.** El chequeo de camino recto de cada enemigo se hace 1 de cada 4 frames (y, sin `LevelConfig`, el raycast al piso). | `EnemySystem.DirectPathStride`, `GroundUpdateStride` |
| ✅ | **Flow field en lugar de NavMesh.** El mapa se mide una sola vez con raycasts (grilla de alturas de 1 m) y un BFS desde la celda del jugador da la dirección a todos los enemigos a la vez. Se recalcula como mucho 4 veces por segundo y solo si el jugador cambió de celda (~5.800 celdas, menos de 1 ms). Cada enemigo lee su dirección y su altura en O(1): el costo no crece con la cantidad de enemigos, cuando 400 `NavMeshAgent` serían 400 cálculos de camino y de avoidance. Los enemigos rodean barandas y columnas, suben por las escaleras y no "trepan" el borde de 2 m, sin Collider ni Rigidbody. Reemplaza el raycast al piso por enemigo. | `Game/Spatial/NavigationField.cs`, `LevelConfig.navigation` |
| ✅ | **Topes de carga.** Hay un máximo de enemigos vivos, de pickups y de cada pool. | `WaveConfig.maxAliveEnemies`, `ProgressionConfig.maxPickups` |
| ✅ | **Fusión de almas de XP.** Las almas quietas del mismo tamaño que se juntan en una celda de 2 m se funden en una más grande que vale la suma: en las rondas pesadas hay muchos menos objetos vivos que dibujar y recorrer. La pasada corre 2 veces por segundo, es O(n) y usa diccionarios reservados en el constructor. | `PickupSystem.Fuse`, `ProgressionConfig.gems` |
| ✅ | **Animación de pickups en el vertex shader.** El vaivén y el giro de almas y pergaminos los calcula `Opti/PickupGlow` con una fase que sale de la posición del objeto: los pickups quietos no escriben su Transform. Es unlit (sin luces ni sombras), compatible con SRP Batcher y GPU Instancing. Todos los pergaminos comparten una malla (rollo + sello en dos submallas). | `Shaders/PickupGlow.shader`, `Editor/PickupPrefabBuilder.cs` |
| ✅ | **Comparar distancias al cuadrado.** Se usa `sqrMagnitude` en lugar de `magnitude` para evitar raíces cuadradas. | En todos los chequeos de rango |
| 🔜 | **Jobs + Burst** para mover enemigos en paralelo, con `IJobParallelForTransform` y `TransformAccessArray`. | Candidato si `EnemySystem.Tick` domina el CPU con muchos enemigos. |
| ➖ | **`RaycastCommand`** para hacer los raycasts al piso en lote. | Ya no hace falta con `NavigationField`: la altura sale de la grilla. Solo queda el raycast como respaldo sin `LevelConfig`. |
| ✅ | **Parpadeo de luces sin Animator.** Las 4 luces de los braseros titilan desde un solo sistema que corre 20 veces por segundo con ruido Perlin, en vez de un Animator por antorcha como trae el pack. | `Game/View/LightFlickerSystem.cs` |
| ✅ | **Estacionar en vez de destruir.** Los enemigos que quedan lejos del jugador se ocultan y entran en una cola (`Queue` con capacidad reservada); reaparecen de a uno en los turnos del spawner, reusando la misma instancia: sin `Release`/`Get` del pool, sin `Instantiate`/`Destroy` y sin alocar. El chequeo es una distancia al cuadrado y se reparte entre frames (`recycle.checkStride`). | `EnemySystem.Park` / `TryRespawnParked`, `Spatial/SpawnRing` |
| ✅ | **Autoapuntado con la grilla.** `FindNearest` mira solo las celdas dentro del rango, y para varios objetivos hace una selección parcial en lugar de ordenar toda la lista. | `EnemySystem.FindNearest`, usado por Tajo, Cuchillos y Rayo |

## 2. Memoria y Garbage Collector

El objetivo es que la categoría **GC Alloc** del Profiler quede en ~0 B por frame durante el gameplay.

| Estado | Técnica | Dónde / cómo |
|---|---|---|
| ✅ | **Object Pooling** con prewarm y tope de tamaño, para enemigos, proyectiles, almas, curaciones, pergaminos y VFX. No hay `Instantiate`/`Destroy` durante el juego. | `Core/Pooling/ObjectPool.cs` |
| ✅ | **Eventos `struct`.** Publicarlos no aloca memoria. | `Core/Events/EventBus.cs`, `Game/Events/GameEvents.cs` |
| ✅ | **Buffers reutilizados.** Las listas se crean una vez y se hace `Clear()` en lugar de `new`. | Buffers de consulta en `EnemySystem` y `CombatService`, celdas de la grilla |
| ✅ | **Swap-remove.** Para borrar de una lista se mueve el último al hueco, sin reacomodar ni alocar. | `EnemySystem.RemoveDead`, `ProjectileSystem.Despawn` |
| ✅ | **UI con dirty flag.** Los strings del HUD se regeneran solo si algo cambió, como máximo 4 veces por segundo. | `GameUiPresenter.Tick` |
| ✅ | **Limpieza al salir.** Se desengancha el PlayerLoop, se limpian las suscripciones y se destruyen los pools. Es lo que evita leaks entre escenas. | `GameContext.Dispose` |
| 🔜 | **Revisar lambdas y closures en caliente.** Solo se crean al inicio, pero hay que confirmarlo con el Profiler (*GC Alloc* + *Call Stacks*). | — |

## 3. GPU y draw calls

Esta es la parte que más depende del asset de la Asset Store. **Primero hay que medir sin optimizar** (para la comparación) y después aplicar estas técnicas en orden.

| Estado | Técnica | Cómo aplicarla |
|---|---|---|
| ✅ | **GPU Instancing** en los materiales de enemigos, proyectiles y pickups. | Los materiales generados tienen `enableInstancing = true`. |
| ✅ | **Sin sombras en lo chico.** Proyectiles, pickups y partículas no proyectan sombras. | `ShadowCastingMode.Off` en el generador de escena |
| ✅ | **SRP Batcher** activo en el URP Asset de PC. Falta confirmar en el Frame Debugger que los shaders del pack sean compatibles. | `Assets/Settings/PC_RPAsset.asset` (*SRP Batcher*) |
| ✅ | **Static Batching** del escenario. | Los prefabs del pack vienen con todos los flags estáticos: piso, paredes, plataforma, barandas, columnas y props se juntan en el build. El barril rompible (lo mueve el pool) va sin flags. |
| ✅ | **Variedad con pocos materiales.** El piso y las paredes mezclan las texturas v1/v2/v3 del pack con unos pocos tintes (6 materiales de piso y 3 de pared, todos con GPU Instancing), repartidos por zonas grandes con ruido Perlin. Cada material extra es un lote más del static batching, por eso la variedad sale de zonas y props, no de un material por baldosa. | `Editor/DungeonMaterials.cs`, `DungeonArenaBuilder.FloorMaterialAt` |
| 🔜 | **Reducir materiales.** Unificar los materiales del asset y usar un atlas de texturas cuando compartan shader. | Cada material distinto rompe el batch. |
| ✅ | **Combinar meshes** de la decoración estática sin lightmap. En Game_2 las 399 piedras sueltas del piso no entraban en el static batching (eran ~216 batches, un tercio del frame): ahora son 36 mallas, una por material y celda de 16 m (la celda mantiene el frustum culling y la luz de las probes). Lo que tiene lightmap, o lo va a tener en el bake (ContributeGI con ReceiveGI = Lightmaps), no se combina porque perdería su luz baked. En Game se combinan 158 props iluminados por probes en 32 mallas. Los renderers originales se apagan; los GameObjects y colliders quedan. Se puede volver a correr: deshace la combinación anterior y la rehace. | **Opti > Mapa > Optimizar render del nivel** (`Editor/LevelRenderOptimizer.cs`); mallas en `Content/Levels/<escena>/` |
| ✅ | **Menos lightmaps en Game_2.** El static batching no junta objetos que están en lightmaps distintos: con 41 lightmaps de 1024 px los props quedaban partidos en muchos lotes. Se rebakeó con un máximo de 2048 px (12 lightmaps, misma resolución en texels por metro). Con 4096 quedaban 5, pero dos archivos EXR pasaban los 100 MB que acepta GitHub sin LFS. | `Content/Levels/Game_2/Game_2_LightingSettings.lighting` (asignado a la escena) |
| ✅ | **Sin sombras en objetos estáticos chicos** del nivel (lado mayor < 2 m: velas, libros, botellas, cascotes). Paredes, columnas, pisos y props grandes la mantienen. En Game_2 son 516 casters menos (~70 draw calls del shadow map). | Mismo menú |
| ✅ | **Far plane de la cámara a 80 m** (antes 1000). Con el encuadre cenital no se ve más lejos. | Mismo menú; también `PlaceholderSceneBuilder` y `LevelGameplaySetup` al crear la cámara |
| 🔜 | **LOD Groups** para los modelos pesados del asset. | Componente LOD Group con 2 o 3 niveles |
| ✅ | **Frustum culling.** Unity lo hace siempre: lo que queda fuera de la cámara no se dibuja. | Automático |
| ✅ | **Occlusion Culling** baked. Con la cámara cenital tapa poco (las paredes miden 3,7 m), pero las paredes, columnas y bloques son oclusores y el piso y los props solo oclusionados. | **Opti > Mapa > Bakear luces y oclusión** (`SanctuaryLighting`) |
| ✅ | **Distancia de culling por capa.** Los props chicos van en la capa *Decor* y la cámara no los dibuja más allá de 40 m de profundidad (el borde de arriba de la pantalla). | `LevelConfig.decorLayer` / `decorCullDistance`, aplicado una vez en `GameContext.ApplyDecorCulling` con `Camera.layerCullDistances` |
| ✅ | **Iluminación baked.** El sol es *Mixed* en modo **Shadowmask**: la geometría estática recibe sombras del lightmap y el shadow map en tiempo real solo dibuja lo que se mueve (jugador, enemigos). GI y AO también van al lightmap (no direccional). En Game: 8 texels/m, máx. 1024, 3 lightmaps (~12 MB). Game_2 tiene su propio `LightingSettings` con máx. 2048 (12 lightmaps). Cada escena queda enganchada a su `LightingData` (`Scenes/Game`, `Scenes/Game_2`): si no, en Play no carga los lightmaps y las luces Baked se dibujan en tiempo real. Las 8 antorchas son *Baked* (sin costo en runtime) y las únicas luces dinámicas son los 4 braseros, sin sombras. | `Editor/SanctuaryLighting.cs`, `DungeonArenaBuilder.BuildTorches` / `PlaceBrazier` |
| ✅ | **Light probes** (grilla cada 8 m, anillo y techo de la plataforma cada 4 m) para iluminar enemigos, jugador y props chicos con el GI baked, y **una sola reflection probe** baked de 128 px. Los props chicos reciben GI de las probes (`ReceiveGI.LightProbes`) en vez de ocupar lightmap. | `SanctuaryLighting.AddProbes`, `DungeonArenaBuilder.PlaceDecor` |
| ✅ | **Sombras más cortas y 2 cascadas.** Distancia de sombras de 50 a 35 m y de 4 a 2 cascadas: con Shadowmask, más allá igual se ven las sombras baked, y cada cascada vuelve a dibujar todos sus casters. | `Assets/Settings/PC_RPAsset.asset` |
| ✅ | **Sin SSAO.** El SSAO obligaba a una pasada de profundidad previa: cada objeto opaco (cada enemigo incluido) se dibujaba dos veces. Medido en el Editor: en Game_2 eran ~190 batches con el mapa vacío y ~2 batches por enemigo en las dos escenas. El AO sale del lightmap baked. La feature sigue en el renderer, apagada, por si se quiere comparar. | `Assets/Settings/PC_Renderer.asset` |
| ✅ | **Sin sombras en props chicos.** La decoración no proyecta sombras (cada caster suma draw calls al shadow map). | `DungeonArenaBuilder.PlaceDecor` |
| ✅ | **Personajes animados baratos.** Caballero y enemigos (esqueleto, hechicero, goblin) son modelos low-poly propios (850 a 1.260 triángulos), con un único material de paleta 4×4 para los cuatro. Pesos rígidos (`SkinQuality.Bone1`), *Optimize Game Objects* (sin un Transform por hueso), Animator con `CullCompletely` en enemigos (fuera de cámara no se evalúa nada) y sin sombras en enemigos. Los `SkinnedMeshRenderer` no usan GPU Instancing: hay que medir con waves llenas. | `Editor/CharacterModelsSetup.cs` (menú **Opti > Personajes > Aplicar modelos a la escena**), fuente en `Art/Personajes/Personajes.blend` |
| ✅ | **Armas low-poly con un solo material.** Escudos (unos 52 triángulos, antes una esfera de 768) y dagas usan el material de paleta 4×4 de los personajes, con GPU Instancing: todas las instancias de un arma salen en un draw call y comparten lote con los personajes en el SRP Batcher. Mallas con caras planas generadas por código. | `Editor/WeaponPrefabBuilder.cs` |
| ✅ | **Proyectil enemigo con un solo renderer.** La esquirla del hechicero era cristal + estela + halo (tres renderers, dos transparentes que cortaban el batching): ahora cristal y estela son una sola malla con un solo material opaco, y no lleva halo. Con muchas balas en pantalla salen en pocos lotes. | `PickupPrefabBuilder.CreateCursedShard` |
| ✅ | **Tajo sin TrailRenderer.** La media luna es una malla fija de 32 triángulos; el barrido y el desvanecido los hace el shader `Opti/SlashArc` con dos floats de un `MaterialPropertyBlock` reutilizado. El TrailRenderer rearmaba vértices en cada frame. | `Shaders/SlashArc.shader`, `MeleeWeapon` |
| ✅ | **Peso en disco.** Las texturas sin transparencia del pack están en JPEG (calidad 92, 95 en normal maps, sin submuestreo de croma) y todo el audio en MP3. Los PNG que usan alfa (MTSM con la suavidad en el alfa, sprites de UI, FX) y la paleta 4×4 quedan en PNG. Se borraron los assets sin uso del pack (prefabs, FBX, escenas demo y texturas que no carga ninguna escena ni `DungeonArenaBuilder`/`DungeonMaterials`) y el audio sintetizado de `Generated/`: `Assets` pasó de 447 MB a 96 MB. Al sumar Las Catacumbas se restauraron las piezas del pack que usa `Game_2` (476 assets) y entraron sus lightmaps: hoy el pack pesa ~92 MB y `Scenes/Game_2` ~377 MB, casi todo lightmaps EXR. No cambia el build: Unity recomprime las texturas al formato de la plataforma. | `Assets/Fantastic Dungeon Pack`, `Audio/Placeholder/Clips` |
| 🔜 | **Luces de los VFX.** El rayo ya no tiene luz puntual: la lanza de luz y el círculo rúnico son partículas de malla con material aditivo (antes, una luz por rayo con un pool de 16). La explosión todavía tiene una; si cuesta, se reemplaza igual. | `WeaponPrefabBuilder.AddLightningBeam`, prefabs de `Generated/Prefabs/Vfx_*` |
| 🔜 | **Partículas.** Bajar `maxParticles`, usar materiales de partículas compartidos y desactivar las colisiones de partículas. | Prefabs de `Generated/Prefabs/Vfx_*` |
| 🔜 | **Calidad de render.** Ajustar resolución de sombras, MSAA y render scale en el URP Asset de PC. | `Assets/Settings/PC_RPAsset.asset` |

### Mediciones de draw calls (Editor, Game view 1920×1080)

Batches promedio (máximo entre paréntesis) con `UnityStats`, ronda 15 forzada con más de 150 enemigos. Son números del Editor: la build tiene que medirse aparte con el Profiler.

| Escena | Momento | Antes | Sin SSAO + 2 cascadas + optimizar render | Después del rebake |
|---|---|---|---|---|
| Game (El Santuario) | Menú | 255 | 171 | 73 |
| Game (El Santuario) | Ronda 15 | 806 | 464 (565) | 348 (442) |
| Game_2 (Las Catacumbas) | Menú | 756 | 368 | 273 |
| Game_2 (Las Catacumbas) | Ronda 15 | 1026 | 516 | 430 |

## 4. UI

| Estado | Técnica | Dónde / cómo |
|---|---|---|
| ✅ | **Un Canvas por pantalla.** Menú, HUD, level-up, pausa, resultado y borde de daño tienen su propio Canvas: un cambio en uno no reconstruye los demás. | `UiFactory.RootCanvas`, `Game/UI/*Screen.cs` |
| ✅ | **Canvas anidados en el HUD según frecuencia de cambio.** Pergaminos y arsenal en el Canvas estático; reloj, barras y bajas en `HudDynamic`; avisos animados en `HudToasts`. | `HudScreen` |
| ✅ | **Ocultar = apagar el componente `Canvas`, nunca el GameObject.** El Canvas apagado no emite draw calls y conserva su malla: mostrarlo de nuevo no reconstruye nada. `SetActive` dispararía OnDisable/OnEnable en cada gráfico y un rebuild completo. También se apaga el `GraphicRaycaster`. | `UiScreen.Show/Hide` |
| ✅ | **La lógica de una pantalla oculta se pausa.** Las pantallas con Tick se desregistran del UpdateManager al ocultarse y se registran al mostrarse. El borde de daño y los avisos solo corren mientras hay algo animándose. | `UiScreen`, `ToastFeed`, `DamageFlashOverlay` |
| ✅ | **SpriteAtlas único.** Todos los sprites de la UI (pergamino, sellos, íconos, barras) en una textura: las imágenes se agrupan en el mismo batch. Los sprites son grises/blancos y se tiñen con `Image.color` (el mismo sello sirve rojo para armas y azul para pasivas). | `UI/Sprites`, `UI/Skin/UiAtlas.spriteatlasv2`, `Editor/UiSkinBuilder.cs` |
| ✅ | **Pool de elementos de UI.** Cartas de mejora, sellos del arsenal (HUD y pausa) y avisos flotantes salen de `ObjectPool<T>` con prewarm y tope; al devolverlos se apagan sus gráficos en vez de desactivar el GameObject. | `UpgradeCardView`, `SealView`, `ToastView`, `PooledUiView` |
| ✅ | **Animar sin reconstruir mallas.** Fades con `CanvasRenderer.SetAlpha` y hover con la transición ColorTint (cambia el color del CanvasRenderer, no los vértices). Barras con `Image.fillAmount`. | `ToastView`, `DamageFlashOverlay`, `UiFactory.Button` |
| ✅ | **Sin layout automático.** Ningún `LayoutGroup` ni `ContentSizeFitter`: posiciones fijas, cero recálculos de layout. | `UiFactory` |
| ✅ | **Raycast solo donde hace falta.** El HUD no tiene `GraphicRaycaster` y todos los gráficos salvo los botones tienen `raycastTarget = false`. | `UiFactory` |
| ✅ | **Texto sin basura.** Números con `TMP_Text.SetText("{0}", n)` (no genera strings); fuentes SDF con los caracteres del español precargados y atlas estático (TextMeshPro nunca reescribe la textura en runtime). | `HudScreen.Tick`, `UiSkinBuilder.CreateFont` |
| ✅ | **Actualización no frecuente y solo si cambió** (dirty flag, 4 veces por segundo). | `HudScreen.Tick`, `UiRunStats.Dirty` |

## 5. Audio

| Estado | Técnica | Dónde / cómo |
|---|---|---|
| ✅ | **Pooling de voces.** Cada canal crea al inicio un número fijo de AudioSources y las recicla, sin `AddComponent` ni `Instantiate` durante el juego. | `SfxService`, `ChannelSettings.voices` |
| ✅ | **Límite por sonido.** Cada `SoundCue` tiene tope de copias simultáneas e intervalo mínimo entre reproducciones. Se filtra en O(1), antes de buscar voz. | `SoundCue.maxInstances`, `SoundCue.minInterval` |
| ✅ | **Robo de voces por importancia en O(log n).** Con el canal lleno se corta la voz menos importante (y entre iguales, la que está por terminar). Si el sonido nuevo es menos importante que todos, se descarta. | `VoiceAllocator` + `Core/Collections/IndexedMinHeap.cs` |
| ✅ | **Liberación sin recorrer.** Las voces terminadas salen de un heap ordenado por hora de fin: cada frame cuesta O(k log n) para k voces que terminaron, no O(n). | `VoiceAllocator.TryReleaseFinished` |
| ✅ | **Canales separados.** Jugador, Enemigos y Mundo tienen voces propias: la horda no puede dejar mudo al jugador. | `AudioChannel`, `AudioConfig.channels` |
| ✅ | **Sin búsquedas al reproducir.** Los cues se registran una vez y se reproducen por un índice (`SoundHandle`). Los sonidos por tipo de arma están en un array indexado por enum. | `SoundHandle`, `EnumSize<T>`, `PlayerAudio` |
| ✅ | **Voces reales.** Las voces de efectos (26 por defecto) más las 4 de música y ambiente no superan las 32 voces reales que Unity mezcla por defecto (*Project Settings > Audio > Max Real Voices*). | `PlaceholderAudioBuilder` |
| ✅ | **Importación.** Los efectos cortos se descomprimen al cargar (ADPCM, sin costo de CPU al reproducir) y la música y el ambiente se leen en streaming (Vorbis, poca RAM). Todo se fuerza a mono. | `PlaceholderAudioBuilder.Clip` (aplicarlo también a los sonidos definitivos) |
| ✅ | **Pausa con `AudioListener.pause`.** Congela todos los efectos en una sola llamada, en lugar de pausar fuente por fuente. | `AudioPauseBinding` |

---

## 6. Reglas para el equipo al escribir código

1. **Nunca usar `Update()`, `FixedUpdate()` ni `LateUpdate()`.** Implementar `IUpdatable` y registrarse en el `IUpdateScheduler`.
2. **Nada de MonoBehaviours nuevos sin consultarlo**, porque hay un máximo de 3. Hoy hay 1 (`Bootstrap`).
3. **Nada de `Instantiate`/`Destroy` en gameplay.** Usar un `ObjectPool<T>`.
4. **No usar `new` dentro de `Tick()`** para clases, listas, arrays, strings ni lambdas. Reservar en el constructor y reutilizar.
5. **Prohibido usar `FindObjectOfType`, `GameObject.Find` y `GetComponent` en caliente.** Las dependencias llegan por constructor desde `GameContext`.
6. **Comunicar sistemas con interfaces o eventos `struct`**, nunca con referencias a clases concretas de otros sistemas.
7. **Como máximo 10 campos expuestos por script.** La configuración va en ScriptableObjects.
8. **Todo lo que se suscribe tiene que poder limpiarse** en el `Dispose` del contexto.

## 7. Cómo medir (evidencia para la entrega)

Para medir hay que hacer una **build Development** (File > Build Profiles > *Development Build* + *Autoconnect Profiler*) y conectar el Profiler. Medir en el Editor infla los números.

1. **CPU Usage Profiler con waves activas.** Conviene bajar `roundDuration` para llegar rápido a las rondas pesadas. La captura tiene que mostrar:
   - el tiempo de frame (objetivo ≤ 16,6 ms para 60 FPS);
   - la columna **GC Alloc** (objetivo ~0 B por frame en gameplay);
   - el módulo **Rendering** con **Batches / Draw Calls** (objetivo ≤ 500).
2. **Memory Profiler** (paquete `com.unity.memoryprofiler`): tomar **al menos dos snapshots**, por ejemplo en la ronda 3 y en la ronda 10, y compararlos con *Compare Snapshots*. Si no hay leaks, la memoria administrada y la cantidad de objetos se mantienen estables.
3. **Comparación de pooling:** medir los picos de **GC Alloc** y el tiempo de `Instantiate`/`Destroy` en una versión sin pool contra la versión actual. `ObjectPool.CreatedCount` muestra cuántos objetos se crearon en total.
4. **Antes y después de cada optimización de GPU:** capturar los draw calls y el tiempo de render sin optimizar, aplicar la técnica y volver a capturar. Ver el detalle de cada draw call en el **Frame Debugger** (Window > Analysis > Frame Debugger).

Conviene guardar las capturas en una carpeta `Docs/Profiling/`, con el nombre de la ronda y de la técnica, para armar la entrega.
