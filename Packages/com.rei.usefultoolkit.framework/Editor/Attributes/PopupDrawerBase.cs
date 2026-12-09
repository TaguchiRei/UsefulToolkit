using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UsefulToolkit.Editor.Attributes
{
    /// <summary>
    /// 候補の一覧から値を1つ選ばせるポップアップの描画。候補と表示名の取り出しは派生クラスが行う。
    /// </summary>
    public abstract class PopupDrawerBase : PropertyDrawer
    {
        private const string NoneLabel = "(なし)";
        private const string MissingPrefix = "[missing] ";

        public sealed override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (!TryGetOptions(property, out object[] values, out string[] labels))
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            // string は先頭を「(なし)」にし、空文字を未選択として扱う
            bool hasNone = property.propertyType == SerializedPropertyType.String;
            int offset = hasNone ? 1 : 0;

            var options = new List<GUIContent>(values.Length + 2);
            if (hasNone)
            {
                options.Add(new GUIContent(NoneLabel));
            }

            foreach (string optionLabel in labels)
            {
                options.Add(new GUIContent(ToPopupText(optionLabel)));
            }

            object currentValue = GetValue(property);
            int current;

            if (hasNone && string.IsNullOrEmpty((string)currentValue))
            {
                current = 0;
            }
            else
            {
                int found = Array.FindIndex(values, value => IsSameValue(property, value, currentValue));
                if (found >= 0)
                {
                    current = found + offset;
                }
                else
                {
                    // 候補から消えた値も、先頭の候補が選ばれているように見せず、そのまま残して選択中にする
                    options.Add(new GUIContent(MissingPrefix + ToPopupText(GetMissingLabel(currentValue))));
                    current = options.Count - 1;
                }
            }

            EditorGUI.BeginProperty(position, label, property);

            int selected = EditorGUI.Popup(position, label, current, options.ToArray());

            if (selected != current)
            {
                if (hasNone && selected == 0)
                {
                    property.stringValue = string.Empty;
                }
                else if (selected >= offset && selected < offset + values.Length)
                {
                    SetValue(property, values[selected - offset]);
                }
            }

            EditorGUI.EndProperty();
        }

        /// <summary>
        /// 選択肢として保存する値と、その表示名を取り出す。
        /// </summary>
        /// <param name="property">描画中のプロパティ</param>
        /// <param name="values">保存する値。labels と同じ順と長さにする</param>
        /// <param name="labels">ポップアップに出す表示名</param>
        /// <returns>ポップアップで描画する場合はtrue。falseなら通常の入力欄で描画する</returns>
        protected abstract bool TryGetOptions(SerializedProperty property, out object[] values, out string[] labels);

        /// <summary>
        /// 候補に無い保存値の表示名を返す。
        /// </summary>
        /// <param name="storedValue">保存されている値</param>
        protected virtual string GetMissingLabel(object storedValue)
        {
            return storedValue?.ToString() ?? "null";
        }

        /// <summary>
        /// Popup は '/' をサブメニューの区切りとして扱うため、見た目の近い文字に置き換える。
        /// </summary>
        private static string ToPopupText(string text)
        {
            return (text ?? string.Empty).Replace('/', '∕');
        }

        private static bool IsSameValue(SerializedProperty property, object candidate, object currentValue)
        {
            // enum はシリアライズ値(基底の整数値)で比べる。候補側が enum 型でも整数でも一致させるため
            if (property.propertyType == SerializedPropertyType.Enum)
            {
                return candidate != null && Convert.ToInt64(candidate) == Convert.ToInt64(currentValue);
            }

            return Equals(candidate, currentValue);
        }

        private static object GetValue(SerializedProperty property)
        {
            return property.propertyType switch
            {
                SerializedPropertyType.String => property.stringValue,
                SerializedPropertyType.Integer => property.intValue,
                SerializedPropertyType.Float => property.floatValue,
                SerializedPropertyType.Boolean => property.boolValue,
                SerializedPropertyType.Enum => property.intValue,
                SerializedPropertyType.ObjectReference => property.objectReferenceValue,
                _ => null
            };
        }

        private static void SetValue(SerializedProperty property, object value)
        {
            switch (property.propertyType)
            {
                case SerializedPropertyType.String:
                    property.stringValue = value?.ToString();
                    break;

                case SerializedPropertyType.Integer:
                    property.intValue = Convert.ToInt32(value);
                    break;

                case SerializedPropertyType.Float:
                    property.floatValue = Convert.ToSingle(value);
                    break;

                case SerializedPropertyType.Boolean:
                    property.boolValue = Convert.ToBoolean(value);
                    break;

                case SerializedPropertyType.Enum:
                    property.intValue = Convert.ToInt32(value);
                    break;

                case SerializedPropertyType.ObjectReference:
                    property.objectReferenceValue = value as UnityEngine.Object;
                    break;
            }
        }
    }
}
