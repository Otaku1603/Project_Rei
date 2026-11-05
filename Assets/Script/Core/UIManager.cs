using System;
using System.Collections.Generic;
using UnityEngine;

namespace ThatGameJam.Core
{
    /// <summary>
    /// 所有界面的基础类。
    /// UIManager 只负责栈和激活状态，具体界面逻辑放在派生类中。
    /// 依赖 Manager 的初始化应放在 OnOpen，不要放在 Awake/OnEnable。
    /// </summary>
    public abstract class UIBase : MonoBehaviour
    {
        /// <summary>
        /// 当前界面所属的管理器，可用于按钮回调中调用 Back/Close。
        /// </summary>
        public UIManager Manager { get; private set; }

        /// <summary>
        /// 界面第一次打开或再次打开时调用。
        /// </summary>
        public virtual void OnOpen()
        {
        }

        /// <summary>
        /// 界面被关闭并弹出栈时调用。
        /// </summary>
        public virtual void OnClose()
        {
        }

        /// <summary>
        /// 另一个界面压栈后调用，此时本界面会被停用。
        /// </summary>
        public virtual void OnPause()
        {
        }

        /// <summary>
        /// 上层界面关闭后调用，此时本界面会重新激活。
        /// </summary>
        public virtual void OnResume()
        {
        }

        internal void Initialize(UIManager manager)
        {
            Manager = manager;
        }
    }

    /// <summary>
    /// 战斗中的 HUD 界面示例。
    /// 可以直接替换或继续派生添加项目逻辑。
    /// </summary>
    public class HUDUI : UIBase
    {
    }

    /// <summary>
    /// 暂停弹窗示例。
    /// </summary>
    public class PauseUI : UIBase
    {
    }

    /// <summary>
    /// GameOver 结算弹窗示例。
    /// </summary>
    public class GameOverUI : UIBase
    {
    }

    /// <summary>
    /// 轻量 UI 栈管理器。
    /// UI Prefab 建议默认设为 inactive，必须挂有 UIBase 的派生组件，
    /// 并在 Inspector 中加入 UIPrefabs。
    /// Unity UI 操作必须在主线程执行。
    /// </summary>
    public sealed class UIManager : MonoBehaviour
    {
        [SerializeField] private Transform _uiRoot = null;
        [SerializeField] private UIBase[] _uiPrefabs = Array.Empty<UIBase>();

        private readonly Dictionary<Type, UIBase> _prefabs =
            new Dictionary<Type, UIBase>();
        private readonly Dictionary<Type, UIBase> _instances =
            new Dictionary<Type, UIBase>();
        private readonly List<UIBase> _stack = new List<UIBase>(8);
        private bool _initialized;

        /// <summary>
        /// 当前栈顶界面。没有打开界面时返回 null。
        /// </summary>
        public UIBase Current
        {
            get
            {
                return _stack.Count == 0 ? null : _stack[_stack.Count - 1];
            }
        }

        private Transform Root => _uiRoot != null ? _uiRoot : transform;

        private void Awake()
        {
            EnsureInitialized();
        }

        /// <summary>
        /// 打开一个界面：压入栈、暂停当前界面并激活新界面。
        /// 同一界面已经在栈顶时不会重复打开。
        /// </summary>
        public T Open<T>() where T : UIBase
        {
            EnsureInitialized();

            T ui = GetOrCreate<T>();
            int existingIndex = _stack.IndexOf(ui);

            if (existingIndex >= 0 && existingIndex == _stack.Count - 1)
            {
                return ui;
            }

            // 同一个界面已经在栈内时，先关闭它和其上层界面，避免同一实例重复入栈。
            if (existingIndex >= 0)
            {
                CloseFrom(existingIndex);
            }

            if (_stack.Count > 0)
            {
                UIBase current = _stack[_stack.Count - 1];
                current.OnPause();
                current.gameObject.SetActive(false);
            }

            _stack.Add(ui);
            ui.gameObject.SetActive(true);
            ui.OnOpen();
            return ui;
        }

        /// <summary>
        /// 关闭当前栈顶界面，并恢复上一层界面。
        /// </summary>
        public bool Close()
        {
            EnsureInitialized();
            if (_stack.Count == 0)
            {
                return false;
            }

            CloseTop();
            ResumeTop();
            return true;
        }

        /// <summary>
        /// 返回上一层，行为等同于 Close。
        /// </summary>
        public bool Back()
        {
            return Close();
        }

        /// <summary>
        /// 切换主界面：关闭并清空当前栈，然后打开新的主界面。
        /// 典型用法是 HUD、主菜单或结算主界面切换。
        /// </summary>
        public T SwitchMain<T>() where T : UIBase
        {
            EnsureInitialized();
            CloseAll();

            T main = GetOrCreate<T>();
            _stack.Add(main);
            main.gameObject.SetActive(true);
            main.OnOpen();
            return main;
        }

        private void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;

            for (int i = 0; i < _uiPrefabs.Length; i++)
            {
                UIBase prefab = _uiPrefabs[i];
                if (prefab == null)
                {
                    continue;
                }

                Type type = prefab.GetType();
                if (_prefabs.ContainsKey(type))
                {
                    throw new InvalidOperationException(
                        "Only one UI prefab can be registered for type " + type.Name + ".");
                }

                _prefabs.Add(type, prefab);
            }
        }

        private T GetOrCreate<T>() where T : UIBase
        {
            Type type = typeof(T);

            UIBase instance;
            if (_instances.TryGetValue(type, out instance))
            {
                return (T)instance;
            }

            UIBase prefab;
            if (!_prefabs.TryGetValue(type, out prefab))
            {
                throw new InvalidOperationException(
                    "No UI prefab registered for type " + type.Name + ".");
            }

            T created = Instantiate((T)prefab, Root, false);
            created.gameObject.SetActive(false);
            created.Initialize(this);
            _instances.Add(type, created);
            return created;
        }

        private void CloseTop()
        {
            int lastIndex = _stack.Count - 1;
            UIBase current = _stack[lastIndex];
            _stack.RemoveAt(lastIndex);

            current.OnClose();
            current.gameObject.SetActive(false);
        }

        private void ResumeTop()
        {
            if (_stack.Count == 0)
            {
                return;
            }

            UIBase previous = _stack[_stack.Count - 1];
            previous.gameObject.SetActive(true);
            previous.OnResume();
        }

        private void CloseFrom(int startIndex)
        {
            for (int i = _stack.Count - 1; i >= startIndex; i--)
            {
                UIBase ui = _stack[i];
                ui.OnClose();
                ui.gameObject.SetActive(false);
            }

            _stack.RemoveRange(startIndex, _stack.Count - startIndex);
        }

        private void CloseAll()
        {
            for (int i = _stack.Count - 1; i >= 0; i--)
            {
                UIBase ui = _stack[i];
                ui.OnClose();
                ui.gameObject.SetActive(false);
            }

            _stack.Clear();
        }
    }
}
