using System;
using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>
    /// Colores de la UI estilo "Pergamino de guerra". Los sprites del atlas son grises o blancos
    /// y se tiñen con estos colores desde el <c>Image.color</c>: así un mismo sprite (el sello de lacre)
    /// sirve en rojo para las armas y en azul para las pasivas sin sumar texturas.
    /// </summary>
    [Serializable]
    public sealed class UiPalette
    {
        [Tooltip("Papel claro: textos sobre fondo oscuro y fondos lisos (barras, insignias).")]
        public Color parchment = new Color32(232, 217, 184, 255);
        [Tooltip("Tinta principal de los textos sobre pergamino.")]
        public Color ink = new Color32(43, 33, 24, 255);
        [Tooltip("Tinta secundaria: subtítulos, rótulos y marcos de las barras.")]
        public Color inkMuted = new Color32(90, 70, 50, 255);
        [Tooltip("Lacre rojo: armas, botón principal y vida.")]
        public Color waxRed = new Color32(158, 42, 34, 255);
        [Tooltip("Lacre azul: pasivas, experiencia y escudo (el azul del caballero).")]
        public Color waxBlue = new Color32(35, 70, 143, 255);
        [Tooltip("Texto claro sobre los sellos.")]
        public Color sealText = new Color32(247, 234, 208, 255);
        [Tooltip("Velo que oscurece el juego detrás de los menús.")]
        public Color overlay = new Color(0.05f, 0.03f, 0.02f, 0.62f);
        [Tooltip("Borde rojo de la pantalla al recibir daño.")]
        public Color damageFlash = new Color(0.8f, 0.08f, 0.06f, 0.85f);
        [Tooltip("Color del sello de cada pergamino (avisos del HUD y materiales de los pergaminos).")]
        public PowerUpColors powerUps = new PowerUpColors();
    }
}
