using System;
using System.Collections;
using System.Collections.Generic;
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
        private const string NoneLabel = "(なし)";
        private const string MissingPrefix = "[missing] ";

        private const BindingFlags MemberBindingFlags =
            BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Static | BindingFlags.Instance |
            BindingFlags.DeclaredOnly;

        /// <summary>メンバーが見つからないと既にログを出した (型, メンバー名) の組。</summary>
        private static readonly HashSet<(Type, string)> ReportedMissingMembers = new();

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var attr = (PullDownArrayAttribute)attribute;
            var target = property.serializedObject.targetObject;

            // メンバー名の書き間違いは描画では直せないため、通常の入力欄で値を編集できる状態を保つ
            if (!TryGetCandidates(target, attr.MemberName, out object[] candidates))
            {
                ReportMissingMember(target, attr.MemberName);
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            // string は ScenePopup と同じく先頭を「(なし)」にし、空文字を未選択として扱う
            bool hasNone = property.propertyType == SerializedPropertyType.String;
            int offset = hasNone ? 1 : 0;

            var options = new List<GUIContent>(candidates.Length + 2);
            if (hasNone)
            {
                options.Add(new GUIContent(NoneLabel));
            }

            foreach (var candidate in candidates)
            {
                options.Add(new GUIContent(ToDisplayName(candidate)));
            }

            object currentValue = GetValue(property);
            int current;

            if (hasNone && string.IsNullOrEmpty((string)currentValue))
            {
                current = 0;
            }
            else
            {
                int found = Array.FindIndex(candidates, candidate => IsSameValue(property, candidate, currentValue));
                if (found >= 0)
                {
                    current = found + offset;
                }
                else
                {
                    // 候補から消えた値も、先頭の候補が選ばれているように見せず、そのまま残して選択中にする
                    options.Add(new GUIContent(MissingPrefix + ToDisplayName(currentValue)));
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
                else if (selected >= offset && selected < offset + candidates.Length)
                {
                    SetValue(property, candidates[selected - offset]);
                }
            }

            EditorGUI.EndProperty();
        }

        /// <summary>
        /// 対象の型と基底型から指定名のフィールドかプロパティを探し、その値を候補の一覧として取り出す。
        /// static とインスタンスのどちらのメンバーも対象にする。インスタンスメンバーは対象のオブジェクトから読む。
        /// </summary>
        /// <param name="target">描画中のオブジェクト</param>
        /// <param name="memberName">候補を持つメンバー名</param>
        /// <param name="candidates">取り出した候補。メンバーが null を返した場合は空</param>
        /// <returns>メンバーが見つかり、列挙できる値か null を返した場合はtrue</returns>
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
                        // 描画のたびに呼ばれるため、ログを繰り返さずに候補なしとして扱う
                        candidates = Array.Empty<object>();
                        return true;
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
            switch (value)
            {
                case null:
                    candidates = Array.Empty<object>();
                    return true;

                case IEnumerable enumerable and not string:
                    candidates = enumerable.Cast<object>().ToArray();
                    return true;

                default:
                    candidates = null;
                    return false;
            }
        }

        /// <summary>
        /// 候補を返すメンバーが無い、または列挙できない値を返すことを、(型, メンバー名) ごとに1回だけログに出す。
        /// </summary>
        private static void ReportMissingMember(UnityEngine.Object target, string memberName)
        {
            if (target == null) return;

            var type = target.GetType();
            if (!ReportedMissingMembers.Add((type, memberName))) return;

            Debug.LogError(
                $"[UsefulToolkit] PullDownArray : {type.FullName} に、配列やリストを返すフィールドかプロパティ " +
                $"[{memberName}] が見つかりませんでした。通常の入力欄で表示します。", target);
        }

        /// <summary>
        /// 候補の表示名を作る。Popup は '/' をサブメニューの区切りとして扱うため、見た目の近い文字に置き換える。
        /// </summary>
        private static string ToDisplayName(object value)
        {
            return (value?.ToString() ?? "null").Replace('/', '∕');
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
