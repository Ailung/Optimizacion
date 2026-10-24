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

- `Bootstrap.cs` tiene **un solo campo** en el Inspector, `SceneReferences`, con las 5 cosas que la escena le tiene que dar: la config, el jugador, la cámara, la UI y el contenedor de barriles.
- `GameContext.cs` es el único lugar donde se ve **cómo se conecta todo**. Si querés entender quién depende de quién, leé el método `InstallGame`: va en orden, creando jugador, VFX, enemigos, combate, proyectiles, armas, progresión, flujo, rondas y UI.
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

- Si abrís la pausa durante la elección de upgrade y después la cerrás, el juego sigue pausado hasta que elijas el upgrade.
- Al pausar pone `Time.timeScale = 0`, así que también se frenan la física y las partículas, no solo nuestra lógica.

## 5. Comunicación entre sistemas: EventBus

Cuando un sistema tiene que avisar algo sin conocer a quién le importa, **publica un evento**:

```
EnemySystem mata un enemigo
   └── publica EnemyKilled { posición, XP }
          ├── PickupSystem lo escucha → suelta una gema de XP
          └── GameUiPresenter lo escucha → suma una baja en el HUD
```

`EnemySystem` no sabe que existen la UI ni las gemas. Los eventos son `struct`, así que publicarlos no genera basura para el GC. Todos los eventos están en `Game/Events/GameEvents.cs`.

## 6. Object Pooling

`ObjectPool<T>` (`Core/Pooling`) guarda objetos ya creados y los recicla:

- **Prewarm:** al empezar se crean N objetos desactivados.
- **Get():** activa uno del pool en lugar de usar `Instantiate`.
- **Release():** lo desactiva y lo devuelve en lugar de usar `Destroy`.
- **Tope de tamaño:** si se llena, devuelve `null` en lugar de crecer sin control. Así la memoria no puede crecer indefinidamente.

Se usan pools para enemigos, proyectiles (los del jugador y los enemigos), gemas de XP, curaciones y todos los efectos de partículas.

## 7. Recorrido de un frame típico

1. **PlayerSystem** lee WASD y espacio, y mueve el `CharacterController`.
2. **RoundSystem** descuenta el tiempo de la ronda y spawnea enemigos según las curvas de dificultad. Si se terminó el tiempo, pasa a la ronda siguiente o declara la victoria.
3. **EnemySystem**:
   - para cada enemigo, le pregunta a su comportamiento (`MeleeBehaviour`, `RangedBehaviour` o `KamikazeBehaviour`) hacia dónde moverse y si ataca;
   - les suma una fuerza de separación para que no se encimen;
   - cada 4 frames les ajusta la altura con un raycast al piso (repartido entre enemigos para que no sean cientos de raycasts por frame);
   - reconstruye la **grilla espacial**.
4. **ProjectileSystem** mueve las balas y, consultando la grilla, chequea si tocaron algo.
5. **WeaponSystem** descuenta el cooldown de cada arma, y las que están listas disparan.
6. **PickupSystem** atrae las gemas cercanas y suma la XP.
7. **VfxService** devuelve al pool las partículas que terminaron. En la misma fase, **PlayerDamageFeedback** tiñe de rojo y hace parpadear al jugador después de un golpe (con `MaterialPropertyBlock`, sin instanciar materiales); fuera de un golpe no hace nada.
8. **CameraFollowSystem** sigue al jugador (fase Late) y tiembla un instante cuando recibe daño. La UI suma un borde rojo que se desvanece con una transición de USS. Los tres escuchan el evento `PlayerDamaged`.
9. **GameUiPresenter** actualiza los textos, solo 4 veces por segundo y solo si algo cambió.

## 8. La grilla espacial (optimización de CPU)

Para saber qué enemigos tocó una bala, lo ingenuo es comparar la bala contra **todos** los enemigos: 300 enemigos × 50 balas son 15.000 comparaciones por frame.

`SpatialGrid` divide el mapa en celdas de 2×2 m. Cada frame anota en qué celda está cada enemigo, y una consulta por radio solo mira las celdas cercanas. Así se reemplazan las colisiones físicas (`OnTriggerEnter`, que además necesitaría un MonoBehaviour por enemigo) por cuentas de distancia baratas.

## 9. Armas y upgrades

- `IWeapon` / `WeaponBase` resuelven el nivel, el cooldown (escalado por velocidad de ataque) y el daño (escalado por nivel y pasivas).
- Hay cuatro armas:
  - **Tajo** (melee inicial): golpe en semicírculo cada 2,5 s, orientado hacia el enemigo más cercano.
  - **Cuchillos:** proyectiles al enemigo más cercano.
  - **Orbes:** giran alrededor tuyo.
  - **Rayo:** cae sobre los enemigos más cercanos.
- **Autoapuntado:** las armas buscan el objetivo con `IEnemyRegistry.FindNearest`, que usa la grilla espacial, y calculan la dirección con `AutoAim.DirectionTo`. Si no hay ningún enemigo en rango, atacan hacia donde mira el jugador.
- **Al subir de nivel**, `ExperienceSystem` publica `LevelUpReached` y `UpgradeSystem` pausa el juego y ofrece 3 opciones. Se aplican las reglas de tu concept: máximo 5 upgrades distintos, cada uno hasta nivel 5, y el Tajo no cuenta para el máximo.

## 10. Configuración (ScriptableObjects)

Todos los números del juego están en assets de `Generated/Config`, no en el código: vida y velocidad de cada enemigo, curvas de dificultad, daño de las armas, XP por nivel, etc. Así cada script tiene 10 campos o menos, y se puede balancear el juego sin tocar código.

## 11. UI (UI Toolkit)

- `UI/GameUI.uxml` define los paneles: menú, HUD, pausa, level-up y resultado. `GameUI.uss` define los estilos.
- `GameUiPresenter` es una clase C# pura que busca los elementos por nombre y los muestra u oculta según el estado de `GameFlow` (menú → jugando ⇄ pausa → victoria/derrota).
- No necesita un MonoBehaviour propio ni campos en el Inspector.

## 12. La herramienta de editor

`Editor/PlaceholderSceneBuilder.cs` agrega el menú **Opti > Crear escena de prueba**, que genera todo lo necesario para jugar: mapa con plataformas y rampas, barriles, jugador, luces con sombras, prefabs de enemigos, proyectiles y partículas, todas las configs y la UI, y lo conecta al Bootstrap.

Cuando tengas el asset de la Asset Store, solo reemplazás los prefabs en las configs.

## 13. Cómo agregar algo nuevo (arquitectura escalable)

- **Un enemigo nuevo:** creás una clase que implemente `IEnemyBehaviour`, la registrás en el diccionario de `EnemySystem` y le hacés su `EnemyConfig`.
- **Un arma nueva:** creás una clase que herede de `WeaponBase`, le agregás un `case` en `WeaponSystem.Create` y le hacés su `WeaponConfig`.
- **Un sistema nuevo:** creás una clase que implemente `IUpdatable` y se registre en el constructor, y la construís en `GameContext.InstallGame`.

En ninguno de los tres casos hay que tocar el resto del código.

## 14. Chuleta de restricciones para la defensa

| Restricción | Dónde se ve |
|---|---|
| ≤ 3 MonoBehaviours | Hay uno solo: `Bootstrap.cs`. |
| Custom Update Manager | `Core/Loop/UpdateManager.cs` y `PlayerLoopDriver.cs` |
| Sin Update/FixedUpdate/LateUpdate | No existe ninguno. El PlayerLoop llama al UpdateManager. |
| Un solo Singleton | Hay cero. Se usa inyección por constructor en `GameContext`. |
| Sin referencias directas innecesarias | Interfaces (`IEnemyRegistry`, `IPlayerTarget`, etc.) y `EventBus` |
| ≤ 10 campos expuestos | `Bootstrap` tiene 1 campo y las configs tienen 10 o menos. |
| Object Pooling | `Core/Pooling/ObjectPool.cs`, usado por enemigos, proyectiles, pickups y VFX |
| Sin memory leaks | Pools con tope, `Dispose()` que desengancha el PlayerLoop y limpia los eventos |
| Pausa real | `PauseService`: frena los sistemas pausables y pone `timeScale` en 0. |
