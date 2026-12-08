using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UsefulToolkit.BlackBoard.BlackBoard;

namespace UsefulToolkit.BlackBoard.Input
{
    /// <summary>
    /// 入力の窓口。InputBoard から取得し、入力に関わる操作はすべてこの型を通して行う。
    ///
    /// 状態の確認、入力コールバックの登録、ActionMap と入力全体の有効・無効の切り替え、
    /// 外部入力の書き込みを受け持つ。map / action / slot には自動生成された enum を渡す。
    ///
    /// 入力コールバックの登録はフェーズの組み合わせごとにメソッドを分けている。
    /// 戻り値の IDisposable を Dispose すると登録が解除される。解除は登録した側の責任で、
    /// シーンをまたいで残る登録は OnDestroy などで必ず Dispose すること。
    /// </summary>
    public interface IInputState : IStateGetter
    {
        /// <summary> 入力全体を受け付けるか </summary>
        bool InputEnabled { get; }

        /// <summary> 現在有効なActionMap名 </summary>
        IReadOnlyList<string> ActiveActionMaps { get; }

        /// <summary>
        /// 指定したActionMapが有効か。mapがnullの場合はfalseを返す。
        /// enum値を直接渡した場合はボックス化しない方のオーバーロードが選ばれる。
        /// </summary>
        /// <param name="map">確認するActionMapを表すenum</param>
        bool IsActionMapActive(Enum map);

        /// <summary>
        /// 指定したActionMapが有効か。enumの型が静的に決まる為、確保が起きない。
        /// </summary>
        /// <param name="map">確認するActionMapを表すenum</param>
        bool IsActionMapActive<TMap>(TMap map) where TMap : struct, Enum;

        /// <summary>
        /// 指定したActionの現在値を読み出す。Actionが見つからない場合はdefaultを返す。
        /// 毎フレーム呼ばれうる経路のため、map・actionがnullでも例外は投げずdefaultを返す。
        ///
        /// enum値をEnum型の引数へ渡す時点でボックス化による確保が起きる。
        /// 毎フレーム呼ぶ場合は、呼び出し側でstatic readonly Enumとして保持しておくと確保を避けられる。
        /// <code>
        /// private static readonly Enum PlayerMap = ActionMaps.Player;
        /// private static readonly Enum MoveAction = PlayerActions.Move;
        ///
        /// // Update内
        /// var move = inputState.ReadValue&lt;Vector2&gt;(PlayerMap, MoveAction);
        /// </code>
        /// </summary>
        /// <param name="map">ActionMapを表すenum</param>
        /// <param name="action">Actionを表すenum</param>
        TValue ReadValue<TValue>(Enum map, Enum action) where TValue : struct;

        /// <summary>
        /// 指定したActionの現在のフェーズを返す。Actionが見つからない場合はDisabledを返す。
        /// フェーズの通知が当てにならないデバイスでは、コールバックの代わりにこれで判定する。
        /// </summary>
        /// <param name="map">ActionMapを表すenum</param>
        /// <param name="action">Actionを表すenum</param>
        InputActionPhase GetPhase(Enum map, Enum action);

        /// <summary> started で呼ばれるハンドラを登録する。 </summary>
        /// <inheritdoc cref="RegisterInputStartedPerformed"/>
        IDisposable RegisterInputStarted(Enum map, Enum action, Action<InputAction.CallbackContext> handler);

        /// <summary> performed で呼ばれるハンドラを登録する。 </summary>
        /// <inheritdoc cref="RegisterInputStartedPerformed"/>
        IDisposable RegisterInputPerformed(Enum map, Enum action, Action<InputAction.CallbackContext> handler);

        /// <summary> canceled で呼ばれるハンドラを登録する。 </summary>
        /// <inheritdoc cref="RegisterInputStartedPerformed"/>
        IDisposable RegisterInputCanceled(Enum map, Enum action, Action<InputAction.CallbackContext> handler);

        /// <summary>
        /// started と performed で呼ばれるハンドラを登録する。
        /// ハンドラはエンジン側のActionの発火へ直接繋がる。CallbackContext はハンドラの中でだけ有効。
        /// 値の型がActionと食い違う場合は、発火時に ReadValue が例外を出す。
        /// </summary>
        /// <param name="map">ActionMapを表すenum</param>
        /// <param name="action">Actionを表すenum</param>
        /// <param name="handler">入力時に実行するハンドラ</param>
        /// <returns>Disposeすると登録を解除できる</returns>
        /// <exception cref="ArgumentNullException">map・action・handlerがnullのときに出力</exception>
        /// <exception cref="ArgumentException">map・actionに対応するActionが見つからないときに出力</exception>
        /// <exception cref="InvalidOperationException">同じActionへ同じハンドラが既に登録されているときに出力</exception>
        IDisposable RegisterInputStartedPerformed(Enum map, Enum action, Action<InputAction.CallbackContext> handler);

        /// <summary> started と canceled で呼ばれるハンドラを登録する。 </summary>
        /// <inheritdoc cref="RegisterInputStartedPerformed"/>
        IDisposable RegisterInputStartedCanceled(Enum map, Enum action, Action<InputAction.CallbackContext> handler);

        /// <summary> performed と canceled で呼ばれるハンドラを登録する。 </summary>
        /// <inheritdoc cref="RegisterInputStartedPerformed"/>
        IDisposable RegisterInputPerformedCanceled(Enum map, Enum action, Action<InputAction.CallbackContext> handler);

        /// <summary>
        /// 入力の有効・無効が変わった際に実行するアクションを登録する。
        /// </summary>
        /// <param name="changedAction">変化時に実行するアクション。引数に変更前後の値が入る</param>
        /// <returns>Disposeすると登録を解除できる</returns>
        /// <exception cref="ArgumentNullException">changedActionにActionが設定されていないときに出力</exception>
        /// <exception cref="InvalidOperationException">同じアクションが既に登録されているときに出力</exception>
        IDisposable RegisterEventOnInputEnabledChanged(ActionEntry<StateContext<bool>> changedAction);

        /// <summary>
        /// 有効なActionMapが変わった際に実行するアクションを登録する。
        /// </summary>
        /// <param name="changedAction">変化時に実行するアクション</param>
        /// <returns>Disposeすると登録を解除できる</returns>
        /// <exception cref="ArgumentNullException">changedActionにActionが設定されていないときに出力</exception>
        /// <exception cref="InvalidOperationException">同じアクションが既に登録されているときに出力</exception>
        IDisposable RegisterEventOnActiveActionMapsChanged(ActionEntry changedAction);

        /// <summary>
        /// 指定したActionMapだけを有効にする。他の有効なActionMapは全て無効になる。
        /// 有効なままのActionMapも張り直すため、進行中の入力は打ち切られる。
        /// </summary>
        /// <param name="map">有効にするActionMapを表すenum</param>
        /// <exception cref="ArgumentNullException">mapがnullのときに出力</exception>
        void SwitchActionMap(Enum map);

        /// <summary>
        /// 指定したActionMapを、現在有効なものへ追加で有効にする。他のActionMapの進行中の入力は保たれる。
        /// </summary>
        /// <param name="map">有効にするActionMapを表すenum</param>
        /// <exception cref="ArgumentNullException">mapがnullのときに出力</exception>
        void EnableActionMap(Enum map);

        /// <summary>
        /// 指定したActionMapを無効にする。他のActionMapの進行中の入力は保たれる。
        /// </summary>
        /// <param name="map">無効にするActionMapを表すenum</param>
        /// <exception cref="ArgumentNullException">mapがnullのときに出力</exception>
        void DisableActionMap(Enum map);

        /// <summary> 入力全体を有効にする。 </summary>
        void EnableInput();

        /// <summary> 入力全体を無効にする。有効なActionMapの内容は保持される。 </summary>
        void DisableInput();

        /// <summary>
        /// 外部入力スロットへ値を書き込む。書き込んだ値は仮想デバイスを経由して、
        /// バインドされたActionの入力として届く。
        /// Buttonのスロットはbool、それ以外は宣言した型で書き込む。型が違う場合はエラーログを出して何もしない。
        /// </summary>
        /// <param name="slot">書き込み先のスロットを表すenum</param>
        /// <param name="value">書き込む値</param>
        /// <exception cref="ArgumentNullException">slotがnullのときに出力</exception>
        void WriteExternalInput<TValue>(Enum slot, TValue value) where TValue : struct;
    }
}
