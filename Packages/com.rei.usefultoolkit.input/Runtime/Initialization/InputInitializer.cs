using UnityEngine;
using UnityEngine.InputSystem;
using UsefulToolkit.Attributes;
using UsefulToolkit.BlackBoard.BlackBoard;
using UsefulToolkit.BlackBoard.Input;
using UsefulToolkit.BlackBoard.Logger;
using UsefulToolkit.EngineAdapter.Input;
using UsefulToolkit.Utility;

namespace UsefulToolkit.Initialization
{
    /// <summary>
    /// 入力システムを初期化する Initializer。常駐シーンへ置く。
    ///
    /// <see cref="InputState"/> を生成して InputBoard へ <see cref="IInputState"/> として登録する。
    /// 入力を使う側は InputBoard から IInputState を取得するだけでよく、この型を意識する必要は無い。
    /// IInputState を読む Initializer より先に初期化される実行順を宣言している。
    /// </summary>
    [InitializeOrder(InitializeOrderConst.InitializerEarly)]
    public sealed class InputInitializer : InitializerBase
    {
        [SerializeField]
        [Tooltip("入力に使う InputActionAsset。未設定の場合は Project-wide Actions を使う。")]
        private InputActionAsset _actionAsset;

        [SerializeField]
        [Tooltip("開始時に有効にする ActionMap 名。空の場合は全ての ActionMap を有効にする。")]
        private string _startActionMap;

        private InputState _inputState;

        /// <summary>
        /// InputState を生成して InputBoard へ登録する。
        /// </summary>
        /// <param name="blackBoard">InputState の登録先</param>
        public override void Initialize(IBlackBoard blackBoard)
        {
            var actionAsset = _actionAsset != null ? _actionAsset : InputSystem.actions;

            if (actionAsset == null)
            {
                UsefulLogger.LogError(
                    "InputActionAsset が設定されておらず、Project-wide Actions も無い為、入力システムを初期化できません。", this);
                return;
            }

            if (!blackBoard.TryGetStateBoard<InputBoard>(out var inputBoard))
            {
                UsefulLogger.LogError(
                    "InputBoard が BlackBoard に登録されていない為、入力システムを初期化できません。" +
                    "常駐シーンの Root Compositor を再生成してください。", this);
                return;
            }

            _inputState = new InputState(actionAsset, _startActionMap);
            inputBoard.RegisterGameState<IInputState>(_inputState);

            base.Initialize(blackBoard);
        }

        private void OnDestroy()
        {
            _inputState?.Dispose();
            _inputState = null;
        }
    }
}
