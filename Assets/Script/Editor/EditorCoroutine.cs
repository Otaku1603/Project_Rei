#if UNITY_EDITOR
using System.Collections;
using UnityEditor;

namespace ThatGameJam.EditorTools
{
    /// <summary>编辑器协程：驱动冒烟测试在编辑器/Play 模式下逐帧执行。</summary>
    public sealed class EditorCoroutine
    {
        private readonly IEnumerator _routine;

        private EditorCoroutine(IEnumerator routine)
        {
            _routine = routine;
            EditorApplication.update += Tick;
        }

        public static EditorCoroutine Start(IEnumerator routine)
        {
            return new EditorCoroutine(routine);
        }

        private void Tick()
        {
            if (!_routine.MoveNext())
                EditorApplication.update -= Tick;
        }
    }
}
#endif
