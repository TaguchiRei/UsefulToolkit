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
    /// <see cref="PullDownArrayAttribute"/> の描画。指定メンバーの値を候補にしたポップアップにする。
    /// </summary>
    [CustomPropertyDrawer(typeof(PullDownArrayAttribute))]
    public class PullDownArrayDrawer : PopupDrawerBase
    {
        private const BindingFlags MemberBindingFlags =
            BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Static | BindingFlags.Instance |
            BindingFlags.DeclaredOnly;

        /// <summary>メンバーが見つからないと既にログを出した (型, メンバー名) の組。</summary>
        private static readonly HashSet<(Type, string)> ReportedMissingMembers = new();

        protected override bool TryGetOptions(SerializedProperty property, out object[] values, out string[] labels)
        {
            var attr = (PullDownArrayAttribute)attribute;
            var target = property.serializedObject.targetObject;

            // メンバー名の書き間違いは描画では直せないため、通常の入力欄で値を編集できる状態を保つ
            if (!TryGetCandidates(target, attr.MemberName, out values))
            {
                ReportMissingMember(target, attr.MemberName);
                labels = null;
                return false;
            }

            labels = values.Select(value => value?.ToString() ?? "null").ToArray();
            return true;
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
    }
}
