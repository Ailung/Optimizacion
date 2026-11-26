# Cómo subir e integrar assets propios

Guía paso a paso para sumar modelos, texturas, materiales o efectos propios (o de la Asset Store) a **Opti Survivors**. Está pensada para alguien que todavía no conoce el proyecto.

## Antes de empezar: tres ideas del proyecto

1. **El código no se toca para cambiar el arte.** Los GameObjects son solo "dibujos": no tienen scripts. Toda la lógica vive en clases C# que mueven esos dibujos. Cambiar el modelo de un enemigo es cambiar un **prefab** en un **ScriptableObject de config**, nada más.
2. **Está prohibido agregar MonoBehaviours.** La consigna permite como máximo 3 y el proyecto usa uno solo (`Bootstrap`). Un prefab nuevo **no puede traer scripts propios** (ni los de demo que vienen con los packs).
3. **Se evalúa el rendimiento:** máximo 500 draw calls con muchas oleadas, 60 FPS en build y nada de `Instantiate`/`Destroy` durante el juego. Un asset pesado o con muchos materiales puede bajar la nota aunque el juego "funcione".

Requisitos: Unity **6000.3.13f1** (el proyecto usa **URP**), Git, y Git LFS si vas a subir archivos grandes (ver paso 7).

---

## Paso 1: Generar la escena de prueba

La escena y las configs no están en el repo: se generan con un menú.

1. Abrí el proyecto con Unity 6000.3.13f1.
2. Menú **Opti > Crear escena de prueba**.
3. Se crean:
   - `Assets/_Project/Scenes/Game.unity` (la escena, ya agregada al Build).
   - `Assets/_Project/Generated/Config/` (todas las configs: `GameConfig`, `Enemy_Melee`, `Weapon_Knife`, `VfxConfig`, …).
   - `Assets/_Project/Generated/Prefabs/` y `Generated/Materials/` (los placeholders hechos con primitivas).
4. Dale Play para ver cómo se juega con los placeholders.

> ⚠️ **Cada vez que se corre el menú, se borra y se regenera `Generated/` y `Game.unity`.** Nunca guardes nada tuyo ahí adentro: se pierde.

## Paso 2: Copiar las configs a una carpeta propia

Como `Generated/` se regenera, primero sacá una copia de las configs a una carpeta que sea del equipo:

1. Creá `Assets/_Project/Content/` con estas subcarpetas: `Config/`, `Models/`, `Textures/`, `Materials/`, `Prefabs/`, `Vfx/`.
2. Copiá todo el contenido de `Generated/Config/` a `Content/Config/` (seleccionar los assets + Ctrl+D, y arrastrar las copias), y lo mismo con los prefabs y materiales de `Generated/` que vayas a seguir usando (por ejemplo, los VFX que no reemplaces).
3. **Revisá las referencias**: abrí la copia de `GameConfig` y verificá que `player`, `enemies`, `waves`, `upgrades`, `progression` y `vfx` apunten a las copias de `Content/Config/` y no a `Generated/`. Hacé lo mismo dentro de `UpgradeCatalog` (armas y pasivas) y `VfxConfig`. Si algo apunta a `Generated/`, arrastrá la copia correcta al campo.
4. En `Game.unity`, seleccioná el objeto **Bootstrap** y en `References > Config` poné tu copia de `GameConfig`.

Desde acá, todos los cambios de arte se hacen sobre `Content/`. Pónganse de acuerdo en el equipo para no volver a correr el menú sin avisar, porque pisa `Game.unity` y la referencia del Bootstrap vuelve a `Generated/`.

## Paso 3: Importar el asset

1. Arrastrá el archivo (`.fbx`, `.png`, etc.) a la subcarpeta que corresponda de `Content/`. Si es un pack de la Asset Store, en la ventana de importación **destildá** escenas de demo, scripts y todo lo que no vayas a usar.
2. Configuración de importación del **modelo** (Inspector del `.fbx`):
   - *Model*: `Read/Write` **desactivado**, `Import Cameras` y `Import Lights` **desactivados**, `Mesh Compression` en Low o Medium.
   - *Rig*: si el modelo es estático, `Animation Type = None`.
   - *Animation*: si no tiene animaciones, desactivá `Import Animation`.
   - *Materials*: extraé los materiales (`Extract Materials…`) para poder asignarles shaders URP.
3. Configuración de importación de las **texturas**:
   - `Max Size`: 512 para enemigos, proyectiles y pickups; 1024 como máximo para el resto. Casi nunca hace falta 2048 o más.
   - `Compression`: Normal Quality (nunca `None`). `Generate Mipmaps` activado en texturas 3D.
   - Los normal maps con `Texture Type = Normal map`.

## Paso 4: Materiales (URP)

1. Todos los materiales tienen que usar un shader de URP, por ejemplo **Universal Render Pipeline/Lit** (o `Simple Lit`/`Unlit` si alcanza, que son más baratos). Si un material se ve **rosa/magenta**, es porque tiene un shader del pipeline viejo: cambiale el shader a mano o usá **Window > Rendering > Render Pipeline Converter**.
2. Activá **Enable GPU Instancing** en los materiales de todo lo que aparece muchas veces (enemigos, proyectiles, pickups).
3. **Compartí materiales**: si varios enemigos pueden usar la misma textura (atlas) y el mismo material, mejor. Cada material distinto por objeto suma draw calls; el objetivo es **1 material por enemigo**.
4. Para variar el color por instancia, no dupliques materiales: se hace por código con `MaterialPropertyBlock` (avisale al que programa).

## Paso 5: Armar el prefab

Creá el prefab en `Content/Prefabs/` y cumplí esto según el tipo:

**Reglas para todos los prefabs**

- **Sin scripts**: borrá cualquier componente de script que traiga el pack.
- **Sin `Collider` ni `Rigidbody`**: las colisiones se calculan por distancia en código. Borralos también de los hijos.
- Sin luces, cámaras ni `AudioSource` adentro.
- Escala del objeto raíz en `1, 1, 1`: si el modelo es muy grande o muy chico, ajustá el `Scale Factor` del import o la escala de un hijo.
- **Mirando hacia +Z** (el eje azul): el código rota el objeto con `LookRotation`, así que el "frente" del modelo tiene que ser +Z.

**Enemigos** (`EnemyConfig.prefab`)

- El **pivote en los pies**: el código coloca el objeto raíz a la altura del suelo.
- Pocos polígonos (de referencia, entre 500 y 3.000 triángulos) porque puede haber hasta 400 vivos a la vez (`WaveConfig.maxAliveEnemies`).
- En los objetos chicos, `Mesh Renderer > Cast Shadows = Off` ahorra draw calls de sombras.
- El élite usa el mismo prefab escalado ×2 (`WaveConfig > Elite > Scale`), así que no hace falta un modelo aparte.
- **Animaciones**: un `Animator` por enemigo cuesta CPU, y los `SkinnedMeshRenderer` no se agrupan con GPU Instancing. Si el modelo es animado, hablenlo antes: con cientos de enemigos puede romper los 60 FPS. Lo más seguro son modelos estáticos (el código ya los mueve y los rota).

**Proyectiles** (`WeaponConfig.projectilePrefab` y `GameConfig.enemyProjectilePrefab`) y **pickups** (`ProgressionConfig.experienceGemPrefab`, `gems.mediumPrefab`, `gems.largePrefab` y `healPickupPrefab`)

- El pivote en el centro, malla muy simple, `Cast Shadows = Off`.
- Material emisivo o `Unlit` para que se vean sin depender de la luz.

**Efectos de partículas** (`VfxConfig > entries`)

- Un `ParticleSystem` **en el objeto raíz** del prefab (el código lo busca ahí).
- `Play On Awake` **desactivado** y `Looping` desactivado: el código lo dispara y lo apaga.
- Material de partículas URP (`Universal Render Pipeline/Particles/Unlit`).
- El `lifetime` de la entrada en `VfxConfig` tiene que cubrir la duración del efecto, porque cuando se cumple se corta.
- Cantidad de partículas moderada: algunos efectos (golpe, muerte) aparecen decenas de veces por segundo.

**Jugador** (está en la escena, no en un prefab)

- *Jugador*: en `Game.unity`, dentro del objeto `Player` (el que tiene el `CharacterController`), reemplazá el hijo `Body` por tu modelo. Dejá el modelo en la capa **Ignore Raycast**, como el resto del jugador, y borrale el collider.

## Paso 6: Conectar el prefab a la config

Abrí la config de `Content/Config/` que corresponda y arrastrá tu prefab al campo:

| Qué reemplazás | Config | Campo |
|---|---|---|
| Enemigo melee / a distancia / kamikaze | `Enemy_Melee`, `Enemy_Ranged`, `Enemy_Kamikaze` | `prefab` |
| Cuchillos / orbes | `Weapon_Knife`, `Weapon_Orbit` | `projectilePrefab` |
| Bala enemiga | `GameConfig` | `enemyProjectilePrefab` |
| Alma de XP chica / mediana / grande, curación | `ProgressionConfig` | `experienceGemPrefab` / `gems.mediumPrefab` / `gems.largePrefab` / `healPickupPrefab` |
| Barril / pergamino de imán / de escudo / aura del escudo | `LootConfig` | `barrelPrefab` / `magnetPickupPrefab` / `shieldPickupPrefab` / `shieldVisualPrefab` |
| Pergamino de agua bendita / de reloj de arena | `LootConfig` | `powerUps.holyWaterPrefab` / `powerUps.hourglassPrefab` |
| Golpe, muerte, explosión, tajo, rayo, subida de nivel | `VfxConfig` | `entries[n].prefab` (según `kind`) |

Si el modelo nuevo tiene otro tamaño, ajustá el campo `radius` de la config (`EnemyConfig.radius`, `GameConfig.enemyProjectileRadius`): es el radio que usa el código para las colisiones, y tiene que parecerse al tamaño visible.

No hace falta tocar código: los pools leen el prefab de la config al iniciar la escena y lo reutilizan (se activan y desactivan, no se crean ni se destruyen).

## Paso 7: Probar y medir

1. Play en `Game.unity`. Revisá la consola: tiene que estar **sin errores ni warnings nuevos**.
2. Para llegar rápido a oleadas pesadas, bajá `WaveConfig.roundDuration` (en tu copia).
3. Abrí **Window > Analysis > Profiler** y mirá:
   - *Rendering*: los **draw calls / batches** tienen que quedar **por debajo de 500** con muchas oleadas.
   - *CPU*: que no aparezcan picos ni `GC Alloc` nuevos durante el juego.
4. El Editor infla los números: para medir en serio, armá un build *Development* con *Autoconnect Profiler*.

Si se pasa de 500 draw calls, lo primero a revisar: materiales que no se comparten, GPU Instancing desactivado, sombras en objetos chicos, o modelos con varios submeshes/materiales.

## Paso 8: Subirlo a Git

1. **Siempre subí el `.meta` junto con cada archivo** (y cada carpeta). El `.meta` guarda el ID con el que se referencia el asset: si falta, las configs y los prefabs del resto del equipo quedan con referencias rotas ("Missing").
2. **Archivos grandes**: GitHub rechaza archivos de más de **100 MB** (y avisa a partir de 50 MB). Para modelos, texturas fuente (`.psd`) o audio pesados, usá **Git LFS** antes del primer commit de esos archivos:
   ```bash
   git lfs install
   git lfs track "*.fbx" "*.psd" "*.tga" "*.wav"
   git add .gitattributes
   ```
   Todo el equipo tiene que tener Git LFS instalado para poder clonar bien. Tengan en cuenta que la cuota de LFS gratis de GitHub es limitada.
3. No subas `Library/`, `Temp/`, `Logs/`, `UserSettings/` ni builds: ya están en el `.gitignore`.
4. Trabajá en una rama y abrí un Pull Request a `main`:
   ```bash
   git checkout -b assets/enemigos-nuevos
   git add Assets/_Project/Content
   git commit -m "Agregar modelos de enemigos y configs propias"
   git push -u origin assets/enemigos-nuevos
   ```
5. Si cambiaste `Game.unity` (por ejemplo, la referencia del Bootstrap o el modelo del jugador), avisá en el PR: las escenas son difíciles de mergear si dos personas las tocan a la vez.
6. Los packs de la Asset Store tienen licencia: el repo tiene que seguir siendo **privado**.

---

## Checklist rápido

- [ ] El asset está en `Assets/_Project/Content/`, no en `Generated/`.
- [ ] Las configs que uso son las copias de `Content/Config/` y el Bootstrap apunta a mi `GameConfig`.
- [ ] Texturas con `Max Size` acotado y compresión; modelo con `Read/Write` apagado.
- [ ] Materiales con shader URP (nada rosa) y GPU Instancing activado; 1 material por enemigo.
- [ ] El prefab no tiene scripts, colliders, rigidbodies, luces ni cámaras.
- [ ] Mira hacia +Z, escala raíz 1, pivote en los pies (enemigos) o en el centro (proyectiles/pickups).
- [ ] VFX: `ParticleSystem` en la raíz, sin `Play On Awake` ni `Looping`.
- [ ] `radius` de la config ajustado al tamaño nuevo.
- [ ] Probado en Play: sin errores ni warnings, y menos de 500 draw calls con muchas oleadas.
- [ ] Commit con los `.meta`; archivos grandes por Git LFS; PR a `main`.
