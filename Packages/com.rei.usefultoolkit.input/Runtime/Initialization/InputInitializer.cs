using System;
using System.Linq;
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
    /// <see cref="InputState"/> を生成して InputBoard へ <see cref="IInputState"/> として登録する。
    /// </summary>
    // IInputState を読む Initializer より先に初期化する
    [InitializeOrder(InitializeOrderConst.InitializerEarly)]
    public sealed class InputInitializer : InitializerBase
    {
        [SerializeField]
        [Tooltip("入力に使う InputActionAsset。未設定の場合は Project-wide Actions を使う。")]
        private InputActionAsset _actionAsset;

        [SerializeField]
        [PullDownArray(nameof(ActionMapNames))]
        [Tooltip("開始時に有効にする ActionMap。空の場合は全ての ActionMap を有効にする。")]
        private string[] _startActionMaps;

        private InputState _inputState;

        /// <summary>開始 ActionMap の候補。使う InputActionAsset が持つ ActionMap 名。</summary>
        private string[] ActionMapNames
        {
            get
            {
                var actionAsset = ResolveActionAsset();
                return actionAsset != null
                    ? actionAsset.actionMaps.Select(actionMap => actionMap.name).ToArray()
                    : Array.Empty<string>();
            }
        }

        /// <summary>
        /// InputState を生成して InputBoard へ登録する。
        /// </summary>
        /// <param name="blackBoard">InputState の登録先</param>
        public override void Initialize(IBlackBoard blackBoard)
        {
            var actionAsset = ResolveActionAsset();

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

            _inputState = new InputState(actionAsset, _startActionMaps ?? Array.Empty<string>());
            inputBoard.RegisterGameState<IInputState>(_inputState);

            base.Initialize(blackBoard);
        }

        /// <summary>
        /// 使う InputActionAsset を返す。未設定の場合は Project-wide Actions。
        /// </summary>
        private InputActionAsset ResolveActionAsset()
        {
            return _actionAsset != null ? _actionAsset : InputSystem.actions;
        }

        private void OnDestroy()
        {
            _inputState?.Dispose();
            _inputState = null;
        }
    }
}
