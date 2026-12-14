using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

namespace Game.Simulation.Core
{
    /// <summary>
    /// Events are structs raised during a tick, queued, and delivered in raise order when the
    /// tick has finished (ADR007). Raising and flushing do not allocate once the buffers have grown.
    /// </summary>
    public sealed class EventBus
    {
        private abstract class Channel
        {
            public abstract void DeliverNext();
            public abstract void Reset();
            public abstract int SubscriberCount { get; }
        }

        private sealed class Channel<T> : Channel where T : struct
        {
            public readonly List<T> Queue = new List<T>();
            public readonly List<Action<T>> Subscribers = new List<Action<T>>();
            private int _read;

            public override int SubscriberCount { get { return Subscribers.Count; } }

            public override void DeliverNext()
            {
                T e = Queue[_read++];
                for (int i = 0; i < Subscribers.Count; i++) Subscribers[i](e);
            }

            public override void Reset()
            {
                Queue.Clear();
                _read = 0;
            }
        }

        // Never reset: TypeId<T>.Id values outlive a Play session without domain reload,
        // so a restarted counter would hand out IDs already in use.
        [NoAutoStaticsCleanup]
        private static int _typeCount;

        private static class TypeId<T>
        {
            [NoAutoStaticsCleanup]
            public static readonly int Id = _typeCount++;
        }

        private Channel[] _channels = new Channel[32];
        private readonly List<int> _order = new List<int>();
        private readonly List<int> _touched = new List<int>();

        private Channel<T> Get<T>() where T : struct
        {
            int id = TypeId<T>.Id;
            if (id >= _channels.Length) Array.Resize(ref _channels, Math.Max(id + 1, _channels.Length * 2));
            var channel = _channels[id] as Channel<T>;
            if (channel == null)
            {
                channel = new Channel<T>();
                _channels[id] = channel;
            }
            return channel;
        }

        public void Subscribe<T>(Action<T> handler) where T : struct
        {
            Get<T>().Subscribers.Add(handler);
        }

        public void Unsubscribe<T>(Action<T> handler) where T : struct
        {
            Get<T>().Subscribers.Remove(handler);
        }

        public void Raise<T>(in T e) where T : struct
        {
            var channel = Get<T>();
            if (channel.Queue.Count == 0) _touched.Add(TypeId<T>.Id);
            channel.Queue.Add(e);
            _order.Add(TypeId<T>.Id);
        }

        /// <summary>Number of events waiting for the next flush.</summary>
        public int PendingCount { get { return _order.Count; } }

        /// <summary>Total subscriptions, for the leaked-subscription debug check.</summary>
        public int SubscriptionCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _channels.Length; i++)
                    if (_channels[i] != null) n += _channels[i].SubscriberCount;
                return n;
            }
        }

        /// <summary>Delivers queued events in raise order. Events raised by a subscriber are delivered in the same flush.</summary>
        public void Flush()
        {
            for (int i = 0; i < _order.Count; i++) _channels[_order[i]].DeliverNext();
            _order.Clear();
            for (int i = 0; i < _touched.Count; i++) _channels[_touched[i]].Reset();
            _touched.Clear();
        }
    }
}
