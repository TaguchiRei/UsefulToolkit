using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UsefulToolkit.Attributes;

namespace UsefulToolkit.Editor.Attributes
{
    /// <summary>
    /// <see cref="ScenePopupAttribute"/> の描画。プロジェクト内の全シーンアセットを描画時に列挙し、
    /// 選択されたシーンのパスを string プロパティへ書き込む。
    /// </summary>
    [CustomPropertyDrawer(typeof(ScenePopupAttribute))]
    public class ScenePopupDrawer : PopupDrawerBase
    {
        // 表示はシーン名だけにする。パスを出すと '/' がサブメニューの区切りになり、全フォルダを辿らないと選べない。
        // 同名シーンがある時だけ親フォルダ名で区別する。保存するのはフルパスなので、識別は一意になる。
        protected override bool TryGetOptions(SerializedProperty property, out object[] values, out string[] labels)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                values = null;
                labels = null;
                return false;
            }

            string[] scenePaths = AssetDatabase.FindAssets("t:SceneAsset")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => path.StartsWith("Assets/", StringComparison.Ordinal))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();

            values = scenePaths.Cast<object>().ToArray();
            labels = BuildDisplayNames(scenePaths);
            return true;
        }

        protected override string GetMissingLabel(object storedValue)
        {
            return SceneNameOf((string)storedValue);
        }

        /// <summary>
        /// シーン名だけの表示名を作る。同名が複数ある場合のみ親フォルダ名で区別し、
        /// それでも重複するなら連番を付ける。'/' は一切含めない。
        /// </summary>
        private static string[] BuildDisplayNames(string[] scenePaths)
        {
            var names = scenePaths.Select(SceneNameOf).ToArray();

            var nameCounts = new Dictionary<string, int>();
            foreach (var name in names)
            {
                nameCounts.TryGetValue(name, out int count);
                nameCounts[name] = count + 1;
            }

            var result = new string[scenePaths.Length];
            var usedLabels = new HashSet<string>();

            for (int i = 0; i < scenePaths.Length; i++)
            {
                string label = names[i];

                if (nameCounts[label] > 1)
                {
                    string parent = ParentFolderNameOf(scenePaths[i]);
                    if (!string.IsNullOrEmpty(parent))
                    {
                        label = $"{label} — {parent}";
                    }
                }

                string unique = label;
                int suffix = 2;
                while (!usedLabels.Add(unique))
                {
                    unique = $"{label} ({suffix++})";
                }

                result[i] = unique;
            }

            return result;
        }

        private static string SceneNameOf(string scenePath)
        {
            return Path.GetFileNameWithoutExtension(scenePath);
        }

        private static string ParentFolderNameOf(string scenePath)
        {
            string dir = Path.GetDirectoryName(scenePath);
            return string.IsNullOrEmpty(dir) ? null : Path.GetFileName(dir);
        }
    }
}
