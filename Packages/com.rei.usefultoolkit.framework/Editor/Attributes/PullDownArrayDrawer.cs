using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UsefulToolkit.Attributes;

namespace UsefulToolkit.Editor.Attributes
{
    /// <summary>
    /// <see cref="PullDownArrayAttribute"/> が付いたフィールドを、指定メンバーの値を候補にしたポップアップで描画する。
    /// </summary>
    [CustomPropertyDrawer(typeof(PullDownArrayAttribute))]
    public class PullDownArrayDrawer : PropertyDrawer
    {
        private const BindingFlags MemberBindingFlags =
            BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Static | BindingFlags.Instance |
            BindingFlags.DeclaredOnly;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var attr = (PullDownArrayAttribute)attribute;
            var target = property.serializedObject.targetObject;

            // 候補が取れない場合は通常の入力欄に戻し、値を編集できる状態を保つ
            if (!TryGetCandidates(target, attr.MemberName, out object[] candidates) || candidates.Length == 0)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            object currentValue = GetValue(property);
            int currentIndex = Array.FindIndex(candidates, candidate => IsSameValue(property, candidate, currentValue));

            // 現在値が候補に無いとき、先頭の候補が選ばれているように見えないよう、現在値を先頭に足して選択中にする
            bool missing = currentIndex < 0;
            int offset = missing ? 1 : 0;

            var displayNames = new GUIContent[candidates.Length + offset];
            if (missing)
            {
                displayNames[0] = new GUIContent($"(候補に無い: {currentValue ?? "null"})");
            }

            for (int i = 0; i < candidates.Length; i++)
            {
                displayNames[i + offset] = new GUIContent(candidates[i]?.ToString() ?? "null");
            }

            int selectedIndex = missing ? 0 : currentIndex;

            EditorGUI.BeginProperty(position, label, property);

            int newIndex = EditorGUI.Popup(position, label, selectedIndex, displayNames);

            if (newIndex != selectedIndex && newIndex >= offset)
            {
                SetValue(property, candidates[newIndex - offset]);
            }

            EditorGUI.EndProperty();
        }

        /// <summary>
        /// 対象の型と基底型から指定名のフィールドかプロパティを探し、その値を候補の一覧として取り出す。
        /// static とインスタンスのどちらのメンバーも対象にする。インスタンスメンバーは対象のオブジェクトから読む。
        /// </summary>
        /// <param name="target">描画中のオブジェクト</param>
        /// <param name="memberName">候補を持つメンバー名</param>
        /// <param name="candidates">取り出した候補</param>
        /// <returns>候補を取り出せた場合はtrue</returns>
        private static bool TryGetCandidates(UnityEngine.Object target, string memberName, out object[] candidates)
        {
            candidates = null;

            if (target == null || string.IsNullOrEmpty(memberName)) return false;

            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(memberName, MemberBindingFlags);
                if (field != null)
                {
                    return TryToArray(field.GetValue(field.IsStatic ? null : target), out candidates);
                }

                var property = type.GetProperty(memberName, MemberBindingFlags);
                if (property != null && property.GetIndexParameters().Length == 0)
                {
                    var getter = property.GetGetMethod(true);
                    if (getter == null) return false;

                    object value;
                    try
                    {
                        value = getter.Invoke(getter.IsStatic ? null : target, null);
                    }
                    catch (TargetInvocationException)
                    {
                        // 描画のたびに呼ばれるため、ログを繰り返さずに通常の入力欄へ戻す
                        return false;
                    }

                    return TryToArray(value, out candidates);
                }
            }

            return false;
        }

        /// <summary>
        /// 配列やリストなどの列挙できる値を object の配列にする。文字列は1文字ずつに分かれるため対象外。
        /// </summary>
        private static bool TryToArray(object value, out object[] candidates)
        {
            if (value is IEnumerable enumerable and not string)
            {
                candidates = enumerable.Cast<object>().ToArray();
                return true;
            }

            candidates = null;
            return false;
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
