using System;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

namespace Opti.Core.Loop
{
    /// <summary>
    /// Engancha el UpdateManager directamente al PlayerLoop de Unity.
    /// Así el proyecto no tiene ningún método Update() / FixedUpdate() / LateUpdate() propio:
    /// Unity llama a estas funciones en las mismas fases del frame.
    /// Hay que llamar a <see cref="Dispose"/> al cerrar la escena para no dejar callbacks
    /// colgados en el PlayerLoop (sería un memory leak entre escenas o al salir de Play Mode).
    /// </summary>
    public sealed class PlayerLoopDriver : IDisposable
    {
        private struct OptiUpdate { }
        private struct OptiFixedUpdate { }
        private struct OptiLateUpdate { }

        private readonly UpdateManager _manager;
        private bool _installed;

        public PlayerLoopDriver(UpdateManager manager)
        {
            _manager = manager ?? throw new ArgumentNullException(nameof(manager));
        }

        public void Install()
        {
            if (_installed)
                return;

            var loop = PlayerLoop.GetCurrentPlayerLoop();
            Append<Update>(ref loop, typeof(OptiUpdate), OnUpdate);
            Append<FixedUpdate>(ref loop, typeof(OptiFixedUpdate), OnFixedUpdate);
            Append<PreLateUpdate>(ref loop, typeof(OptiLateUpdate), OnLateUpdate);
            PlayerLoop.SetPlayerLoop(loop);
            _installed = true;
        }

        public void Dispose()
        {
            if (!_installed)
                return;

            var loop = PlayerLoop.GetCurrentPlayerLoop();
            Remove(ref loop, typeof(OptiUpdate));
            Remove(ref loop, typeof(OptiFixedUpdate));
            Remove(ref loop, typeof(OptiLateUpdate));
            PlayerLoop.SetPlayerLoop(loop);
            _installed = false;
        }

        private void OnUpdate() => _manager.Tick(UpdatePhase.Update, Time.deltaTime, Time.unscaledDeltaTime);
        private void OnFixedUpdate() => _manager.Tick(UpdatePhase.FixedUpdate, Time.fixedDeltaTime, Time.fixedUnscaledDeltaTime);
        private void OnLateUpdate() => _manager.Tick(UpdatePhase.LateUpdate, Time.deltaTime, Time.unscaledDeltaTime);

        private static void Append<TPhase>(ref PlayerLoopSystem root, Type marker, PlayerLoopSystem.UpdateFunction callback)
        {
            var subsystems = root.subSystemList;
            for (var i = 0; i < subsystems.Length; i++)
            {
                if (subsystems[i].type != typeof(TPhase))
                    continue;

                var phase = subsystems[i];
                var children = phase.subSystemList ?? Array.Empty<PlayerLoopSystem>();
                var extended = new PlayerLoopSystem[children.Length + 1];
                Array.Copy(children, extended, children.Length);
                extended[children.Length] = new PlayerLoopSystem { type = marker, updateDelegate = callback };
                phase.subSystemList = extended;
                subsystems[i] = phase;
                return;
            }

            throw new InvalidOperationException($"No se encontró la fase {typeof(TPhase).Name} en el PlayerLoop.");
        }

        private static void Remove(ref PlayerLoopSystem root, Type marker)
        {
            var subsystems = root.subSystemList;
            for (var i = 0; i < subsystems.Length; i++)
            {
                var children = subsystems[i].subSystemList;
                if (children == null)
                    continue;

                var index = Array.FindIndex(children, s => s.type == marker);
                if (index < 0)
                    continue;

                var reduced = new PlayerLoopSystem[children.Length - 1];
                Array.Copy(children, 0, reduced, 0, index);
                Array.Copy(children, index + 1, reduced, index, children.Length - index - 1);
                subsystems[i].subSystemList = reduced;
            }
        }
    }
}
