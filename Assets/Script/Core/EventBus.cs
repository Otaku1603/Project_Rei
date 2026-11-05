using System;
using System.Collections.Generic;
using System.Threading;

namespace ThatGameJam.Core
{
    /// <summary>
    /// 线程安全的强类型事件总线。
    ///
    /// 事件类型 T 可以是 class，也可以是 struct。Fire<T> 的调用链中不会
    /// 通过 object 或 Delegate 传递事件，因此结构体事件不会发生装箱。
    /// </summary>
    public sealed class EventBus
    {
        private readonly object _channelsGate = new object();
        private readonly Dictionary<Type, IEventChannel> _channels =
            new Dictionary<Type, IEventChannel>();

        /// <summary>
        /// 订阅一个事件类型。重复订阅同一个 handler 会收到多次回调，行为与 .NET event 一致。
        /// </summary>
        public void Subscribe<T>(Action<T> handler)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            GetOrCreateChannel<T>().Subscribe(handler);
        }

        /// <summary>
        /// 取消一个事件类型的订阅。重复订阅时只移除最后一次匹配的 handler。
        /// </summary>
        public void Unsubscribe<T>(Action<T> handler)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            EventChannel<T> channel = FindChannel<T>();
            if (channel != null)
            {
                channel.Unsubscribe(handler);
            }
        }

        /// <summary>
        /// 发布事件。
        /// Fire 本身不分配内存；订阅快照只在 Subscribe/Unsubscribe 时复制。
        /// </summary>
        public void Fire<T>(T e)
        {
            EventChannel<T> channel = FindChannel<T>();
            if (channel != null)
            {
                channel.Fire(e);
            }
        }

        private EventChannel<T> GetOrCreateChannel<T>()
        {
            Type eventType = typeof(T);

            lock (_channelsGate)
            {
                IEventChannel existing;
                if (_channels.TryGetValue(eventType, out existing))
                {
                    return (EventChannel<T>)existing;
                }

                EventChannel<T> created = new EventChannel<T>();
                _channels.Add(eventType, created);
                return created;
            }
        }

        private EventChannel<T> FindChannel<T>()
        {
            lock (_channelsGate)
            {
                IEventChannel existing;
                if (_channels.TryGetValue(typeof(T), out existing))
                {
                    return (EventChannel<T>)existing;
                }

                return null;
            }
        }

        private interface IEventChannel
        {
        }

        /// <summary>
        /// 每种 T 一个独立频道。handler 数组采用写时复制，Fire 只读取当前快照，
        /// 因此回调过程中增删订阅不会影响本次遍历，也不会让 Fire 持有锁。
        /// </summary>
        private sealed class EventChannel<T> : IEventChannel
        {
            private readonly object _handlersGate = new object();
            private Action<T>[] _handlers = Array.Empty<Action<T>>();

            public void Subscribe(Action<T> handler)
            {
                lock (_handlersGate)
                {
                    Action<T>[] current = Volatile.Read(ref _handlers);
                    Action<T>[] next = new Action<T>[current.Length + 1];

                    Array.Copy(current, next, current.Length);
                    next[current.Length] = handler;
                    Volatile.Write(ref _handlers, next);
                }
            }

            public void Unsubscribe(Action<T> handler)
            {
                lock (_handlersGate)
                {
                    Action<T>[] current = Volatile.Read(ref _handlers);
                    int index = Array.LastIndexOf(current, handler);
                    if (index < 0)
                    {
                        return;
                    }

                    if (current.Length == 1)
                    {
                        Volatile.Write(ref _handlers, Array.Empty<Action<T>>());
                        return;
                    }

                    Action<T>[] next = new Action<T>[current.Length - 1];
                    if (index > 0)
                    {
                        Array.Copy(current, 0, next, 0, index);
                    }

                    if (index < current.Length - 1)
                    {
                        Array.Copy(
                            current,
                            index + 1,
                            next,
                            index,
                            current.Length - index - 1);
                    }

                    Volatile.Write(ref _handlers, next);
                }
            }

            public void Fire(T e)
            {
                Action<T>[] handlers = Volatile.Read(ref _handlers);
                for (int i = 0; i < handlers.Length; i++)
                {
                    handlers[i](e);
                }
            }
        }
    }
}
