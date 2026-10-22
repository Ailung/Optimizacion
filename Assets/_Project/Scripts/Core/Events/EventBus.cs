using System;
using System.Collections.Generic;

namespace Opti.Core.Events
{
    public sealed class EventBus : IEventBus
    {
        private abstract class Channel
        {
            public abstract void Clear();
        }

        private sealed class Channel<T> : Channel where T : struct
        {
            public readonly List<Action<T>> Handlers = new List<Action<T>>(8);
            public override void Clear() => Handlers.Clear();
        }

        private readonly Dictionary<Type, Channel> _channels = new Dictionary<Type, Channel>(32);

        public void Subscribe<T>(Action<T> handler) where T : struct
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            var handlers = GetChannel<T>().Handlers;
            if (!handlers.Contains(handler))
                handlers.Add(handler);
        }

        public void Unsubscribe<T>(Action<T> handler) where T : struct
        {
            if (handler == null) return;
            if (_channels.TryGetValue(typeof(T), out var channel))
                ((Channel<T>)channel).Handlers.Remove(handler);
        }

        public void Publish<T>(in T message) where T : struct
        {
            if (!_channels.TryGetValue(typeof(T), out var channel))
                return;

            // Se recorre al revés para que un handler pueda desuscribirse durante el Publish.
            var handlers = ((Channel<T>)channel).Handlers;
            for (var i = handlers.Count - 1; i >= 0; i--)
            {
                if (i < handlers.Count)
                    handlers[i](message);
            }
        }

        /// <summary>Elimina todas las suscripciones. Se llama al destruir la escena para no retener referencias.</summary>
        public void Clear()
        {
            foreach (var channel in _channels.Values)
                channel.Clear();
            _channels.Clear();
        }

        private Channel<T> GetChannel<T>() where T : struct
        {
            if (_channels.TryGetValue(typeof(T), out var channel))
                return (Channel<T>)channel;

            var created = new Channel<T>();
            _channels.Add(typeof(T), created);
            return created;
        }
    }
}
