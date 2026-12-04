# Opti Survivors

Juego tipo *Vampire Survivors* en 3D (Unity 6, URP) para el Trabajo Final de Optimización de Videojuegos.

## Cómo correrlo

1. Abrir el proyecto con Unity `6000.3.13f1`.
2. Abrir `Assets/_Project/Scenes/Game.unity` y darle Play.
3. En el menú principal se elige el mapa: **El Santuario** (`Game.unity`) o **Las Catacumbas** (`Game_2.unity`). Se juega con WASD para moverse, espacio para saltar y Esc para pausar.

Las escenas ya están armadas y con las luces bakeadas. No hace falta correr **Opti > Crear escena de prueba**: regenera `Game.unity` y `Generated/` desde cero y se pierde el bake.

## Documentación

- [Guía del código](Docs/GuiaDelCodigo.md): cómo está armado el proyecto, a grandes rasgos.
- [Arquitectura](Docs/Arquitectura.md): estructura de carpetas, Game Loop y restricciones de la consigna.
- [Técnicas de optimización](Docs/TecnicasDeOptimizacion.md): qué está aplicado, qué falta, reglas para el equipo y cómo medir.
- [Subir assets](Docs/SubirAssets.md): paso a paso para reemplazar modelos, efectos, sonidos y música.
