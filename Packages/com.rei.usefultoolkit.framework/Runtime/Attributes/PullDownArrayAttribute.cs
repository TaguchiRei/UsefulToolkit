using UnityEngine;

namespace UsefulToolkit.Attributes
{
    /// <summary>
    /// フィールドを、同じクラス(基底クラスを含む)のメンバーが持つ値を候補にしたポップアップで表示する。
    /// 候補の配列を enum の定義のように扱い、フィールドにはその中から選んだ値を1つ保存する。
    /// 候補のメンバーは static とインスタンスのどちらでもよく、フィールドでもプロパティでもよい。
    /// string のフィールドでは先頭に「(なし)」が付き、選ぶと空文字になる。
    /// </summary>
    public class PullDownArrayAttribute : PropertyAttribute
    {
        /// <summary>候補を返すフィールドまたはプロパティの名前。</summary>
        public string MemberName { get; }

        /// <param name="memberName">候補を返すフィールドまたはプロパティの名前。配列やリストなど列挙できる値を返すこと</param>
        public PullDownArrayAttribute(string memberName)
        {
            MemberName = memberName;
        }
    }
}
