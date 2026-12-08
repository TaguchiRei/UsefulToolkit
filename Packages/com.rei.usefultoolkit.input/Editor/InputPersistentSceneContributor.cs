using UnityEngine;
using UsefulToolkit.Editor.Initialize;
using UsefulToolkit.Initialization;

namespace UsefulToolkit.Editor.Input
{
    /// <summary>
    /// 常駐シーンの生成時に、<see cref="InputInitializer"/> を "UsefulToolkit System" ルートへ載せる
    /// <see cref="IPersistentSceneContributor"/> 実装。既に載っている場合は何もしない。
    /// </summary>
    internal sealed class InputPersistentSceneContributor : IPersistentSceneContributor
    {
        public int Order => 0;

        public void Contribute(GameObject systemRoot)
        {
            if (systemRoot.GetComponent<InputInitializer>() != null) return;

            systemRoot.AddComponent<InputInitializer>();
        }
    }
}
