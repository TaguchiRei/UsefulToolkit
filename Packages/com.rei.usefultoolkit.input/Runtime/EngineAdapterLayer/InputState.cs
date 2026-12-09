using System;
using System.Collections.Generic;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UsefulToolkit.BlackBoard.BlackBoard;
using UsefulToolkit.BlackBoard.Input;
using UsefulToolkit.BlackBoard.Logger;
using UsefulToolkit.Utility;

namespace UsefulToolkit.EngineAdapter.Input
{
    /// <summary>
    /// 入力の状態。有効なActionMapと入力全体の有効・無効を保持し、InputActionAssetへ反映する。
    /// InputActionAssetのActionMapの有効状態を直接変えてはいけない。
    /// </summary>
    [RegisterBoard(typeof(InputBoard))]
    public sealed class InputState : GameStateBase, IInputState, IDisposable
    {
        // 状態として持つのは有効なActionMapと入力全体の有効・無効だけで、コールバックの多重配信や値の読み取りは InputAction に任せる。
        // ハンドラは InputAction のイベントへ直接繋ぎ、登録の一覧は重複の検出と Dispose での一括解除にだけ使う。
        // map / action は公開APIの境界でenumから名前の文字列へ変換し、内部では文字列で扱う。
        // nullの扱いは、状態を変える操作と登録は例外、値を読むだけの問い合わせは安全な既定値、で統一している。

        /// <summary> 外部入力を受ける仮想デバイスのレイアウト名 </summary>
        private const string ExternalInputDeviceLayout = "UsefulInput";

        private readonly InputActionAsset _actionAsset;

        private readonly List<string> _activeActionMaps = new();

        private readonly ActionEntryList<StateContext<bool>> _inputEnabledChangedActions = new();
        private readonly ActionEntryList _activeActionMapsChangedActions = new();

        /// <summary> 解決済みのInputAction。見つからなかった組み合わせはnullで覚える </summary>
        private readonly Dictionary<(Enum Map, Enum Action), InputAction> _actionCache = new();

        /// <summary> 解決済みの外部入力スロットのコントロール </summary>
        private readonly Dictionary<Enum, InputControl> _externalControlCache = new();

        /// <summary> 解除されていない入力コールバックの登録 </summary>
        private readonly List<Registration> _registrations = new();

        public bool InputEnabled { get; private set; } = true;

        public IReadOnlyList<string> ActiveActionMaps => _activeActionMaps;

        /// <summary>
        /// InputActionAssetを受け取り、開始時のActionMapを反映する。
        /// </summary>
        /// <param name="actionAsset">写しとして扱うInputActionAsset</param>
        /// <param name="startActionMaps">開始時に有効にするActionMap名。空の名前と重複は無視し、残りが無い場合は全てのActionMapを有効にする</param>
        /// <exception cref="ArgumentNullException">actionAssetかstartActionMapsがnullのときに出力</exception>
        public InputState(InputActionAsset actionAsset, IReadOnlyList<string> startActionMaps)
        {
            _actionAsset = actionAsset ? actionAsset : throw new ArgumentNullException(nameof(actionAsset));

            if (startActionMaps == null) throw new ArgumentNullException(nameof(startActionMaps));

            for (int i = 0; i < startActionMaps.Count; i++)
            {
                string actionMapName = startActionMaps[i];

                if (!string.IsNullOrEmpty(actionMapName) && !_activeActionMaps.Contains(actionMapName))
                {
                    _activeActionMaps.Add(actionMapName);
                }
            }

            if (_activeActionMaps.Count == 0)
            {
                foreach (var actionMap in _actionAsset.actionMaps)
                {
                    _activeActionMaps.Add(actionMap.name);
                }
            }

            // 生成前のActionMapの有効状態は不定なので、全て無効にしてから反映する
            ApplyExclusive();
        }

        public override string GetLog()
        {
            string maps = _activeActionMaps.Count == 0 ? "なし" : string.Join(", ", _activeActionMaps);

            return $"InputEnabled : {InputEnabled} / ActiveActionMaps : {maps} / " +
                   $"登録中のコールバック : {_registrations.Count}";
        }

        /// <summary>
        /// 解除されていない入力コールバックを全て解除し、InputActionAssetを無効にする。
        /// </summary>
        public void Dispose()
        {
            // InputActionAssetはプレイ終了後も残るため、解除し忘れたハンドラが次のプレイへ持ち越されないようにする
            for (int i = _registrations.Count - 1; i >= 0; i--)
            {
                _registrations[i].Detach();
            }

            _registrations.Clear();
            _actionAsset.Disable();
        }

        #region 状態の確認

        public bool IsActionMapActive(Enum map)
        {
            return map != null && _activeActionMaps.Contains(EnumNameCache.GetName(map));
        }

        public bool IsActionMapActive<TMap>(TMap map) where TMap : struct, Enum
        {
            return _activeActionMaps.Contains(EnumNameCache<TMap>.GetName(map));
        }

        public TValue ReadValue<TValue>(Enum map, Enum action) where TValue : struct
        {
            var inputAction = FindAction(map, action);

            return inputAction == null ? default : inputAction.ReadValue<TValue>();
        }

        public InputActionPhase GetPhase(Enum map, Enum action)
        {
            var inputAction = FindAction(map, action);

            return inputAction == null ? InputActionPhase.Disabled : inputAction.phase;
        }

        public IDisposable RegisterEventOnInputEnabledChanged(ActionEntry<StateContext<bool>> changedAction)
        {
            return _inputEnabledChangedActions.Register(changedAction, nameof(changedAction));
        }

        public IDisposable RegisterEventOnActiveActionMapsChanged(ActionEntry changedAction)
        {
            return _activeActionMapsChangedActions.Register(changedAction, nameof(changedAction));
        }

        #endregion

        #region 入力コールバックの登録

        public IDisposable RegisterInputStarted(Enum map, Enum action, Action<InputAction.CallbackContext> handler)
        {
            return Register(map, action, handler, started: true, performed: false, canceled: false);
        }

        public IDisposable RegisterInputPerformed(Enum map, Enum action, Action<InputAction.CallbackContext> handler)
        {
            return Register(map, action, handler, started: false, performed: true, canceled: false);
        }

        public IDisposable RegisterInputCanceled(Enum map, Enum action, Action<InputAction.CallbackContext> handler)
        {
            return Register(map, action, handler, started: false, performed: false, canceled: true);
        }

        public IDisposable RegisterInputStartedPerformed(Enum map, Enum action,
            Action<InputAction.CallbackContext> handler)
        {
            return Register(map, action, handler, started: true, performed: true, canceled: false);
        }

        public IDisposable RegisterInputStartedCanceled(Enum map, Enum action,
            Action<InputAction.CallbackContext> handler)
        {
            return Register(map, action, handler, started: true, performed: false, canceled: true);
        }

        public IDisposable RegisterInputPerformedCanceled(Enum map, Enum action,
            Action<InputAction.CallbackContext> handler)
        {
            return Register(map, action, handler, started: false, performed: true, canceled: true);
        }

        #endregion

        #region 状態の変更

        public void SwitchActionMap(Enum map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));

            string name = EnumNameCache.GetName(map);

            if (_activeActionMaps.Count == 1 && _activeActionMaps[0] == name) return;

            _activeActionMaps.Clear();
            _activeActionMaps.Add(name);

            ApplyExclusive();
            _activeActionMapsChangedActions.Invoke();
        }

        public void EnableActionMap(Enum map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));

            string name = EnumNameCache.GetName(map);

            if (_activeActionMaps.Contains(name)) return;

            _activeActionMaps.Add(name);

            Apply();
            _activeActionMapsChangedActions.Invoke();
        }

        public void DisableActionMap(Enum map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));

            if (!_activeActionMaps.Remove(EnumNameCache.GetName(map))) return;

            Apply();
            _activeActionMapsChangedActions.Invoke();
        }

        public void EnableInput() => SetInputEnabled(true);

        public void DisableInput() => SetInputEnabled(false);

        public void WriteExternalInput<TValue>(Enum slot, TValue value) where TValue : struct
        {
            if (slot == null) throw new ArgumentNullException(nameof(slot));

            var control = FindExternalControl(slot);

            if (control == null) return;

            // Buttonは状態をfloatで持つため、boolを1と0へ変換して書き込む
            if (control is ButtonControl)
            {
                if (typeof(TValue) != typeof(bool))
                {
                    LogTypeMismatch(slot, typeof(bool), typeof(TValue));
                    return;
                }

                InputSystem.QueueDeltaStateEvent(control, UnsafeUtility.As<TValue, bool>(ref value) ? 1f : 0f);
                return;
            }

            if (control.valueType != typeof(TValue))
            {
                LogTypeMismatch(slot, control.valueType, typeof(TValue));
                return;
            }

            InputSystem.QueueDeltaStateEvent(control, value);
        }

        #endregion

        /// <summary>
        /// 指定したフェーズのイベントへハンドラを繋ぎ、解除用のIDisposableを返す。
        /// </summary>
        /// <param name="map">ActionMapを表すenum</param>
        /// <param name="action">Actionを表すenum</param>
        /// <param name="handler">入力時に実行するハンドラ</param>
        /// <param name="started">startedで呼ぶか</param>
        /// <param name="performed">performedで呼ぶか</param>
        /// <param name="canceled">canceledで呼ぶか</param>
        private IDisposable Register(Enum map, Enum action, Action<InputAction.CallbackContext> handler,
            bool started, bool performed, bool canceled)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (handler is null) throw new ArgumentNullException(nameof(handler));

            var inputAction = FindAction(map, action);

            if (inputAction == null)
            {
                throw new ArgumentException(
                    $"[{map}.{action}] がInputActionAssetに見つかりません。enumを再生成してください。");
            }

            // 同じハンドラが二重に繋がると1回の入力で2回呼ばれ、解除時にも区別できない為、登録時に弾く
            foreach (var registered in _registrations)
            {
                if (registered.Action == inputAction && registered.Handler == handler)
                {
                    throw new InvalidOperationException(
                        $"[{map}.{action}] には同じハンドラが既に登録されています。");
                }
            }

            var registration = new Registration(inputAction, handler, started, performed, canceled);
            registration.Attach();
            _registrations.Add(registration);

            return new BoardDispose(() =>
            {
                if (_registrations.Remove(registration)) registration.Detach();
            });
        }

        private void SetInputEnabled(bool enabled)
        {
            if (InputEnabled == enabled) return;

            bool oldValue = InputEnabled;
            InputEnabled = enabled;

            // 購読側が読み取る前にエンジンへ反映しておく
            Apply();
            _inputEnabledChangedActions.Invoke(new StateContext<bool>(oldValue, enabled));
        }

        /// <summary>
        /// 有効にすべきActionMapとの差分だけをInputActionAssetへ反映する。
        /// 有効なままのActionMapの進行中の入力は保たれる。
        /// </summary>
        private void Apply()
        {
            foreach (var actionMap in _actionAsset.actionMaps)
            {
                bool shouldEnable = InputEnabled && _activeActionMaps.Contains(actionMap.name);

                if (shouldEnable == actionMap.enabled) continue;

                if (shouldEnable) actionMap.Enable();
                else actionMap.Disable();
            }

            WarnUnknownActionMaps();
        }

        /// <summary>
        /// 全ActionMapを一度無効にしてから、有効にすべきActionMapだけを有効にする。
        /// 有効なままのActionMapも含め、進行中の入力は打ち切られる。
        /// </summary>
        private void ApplyExclusive()
        {
            foreach (var actionMap in _actionAsset.actionMaps)
            {
                actionMap.Disable();
            }

            if (InputEnabled)
            {
                foreach (var name in _activeActionMaps)
                {
                    _actionAsset.FindActionMap(name)?.Enable();
                }
            }

            WarnUnknownActionMaps();
        }

        /// <summary>
        /// 有効にすべきActionMapのうち、InputActionAssetに存在しないものを警告する。
        /// </summary>
        private void WarnUnknownActionMaps()
        {
            foreach (var name in _activeActionMaps)
            {
                if (_actionAsset.FindActionMap(name) == null)
                {
                    UsefulLogger.LogWarning($"ActionMap [{name}] が見つかりませんでした。", this);
                }
            }
        }

        /// <summary>
        /// 指定されたActionを取得する。一度調べた組み合わせはキャッシュから返す。
        /// 見つからない場合はnullを返し、同じ組み合わせにつき一度だけエラーを出す。
        /// </summary>
        /// <param name="map">ActionMapを表すenum</param>
        /// <param name="action">Actionを表すenum</param>
        private InputAction FindAction(Enum map, Enum action)
        {
            if (map == null || action == null) return null;

            // ReadValueは毎フレーム呼ばれうる経路のため、名前の解決と探索、エラーは組み合わせごとに一度だけ行う
            if (_actionCache.TryGetValue((map, action), out var cached)) return cached;

            string mapName = EnumNameCache.GetName(map);
            string actionName = EnumNameCache.GetName(action);
            var inputAction = _actionAsset.FindActionMap(mapName)?.FindAction(actionName);

            _actionCache[(map, action)] = inputAction;

            if (inputAction == null)
            {
                UsefulLogger.LogError($"[{mapName}.{actionName}] が見つかりませんでした。", this);
            }

            return inputAction;
        }

        /// <summary>
        /// 外部入力スロットに対応する仮想デバイスのコントロールを取得する。
        /// 見つからない場合はエラーを出してnullを返す。
        /// </summary>
        /// <param name="slot">スロットを表すenum</param>
        private InputControl FindExternalControl(Enum slot)
        {
            // デバイスが作り直された場合に備え、キャッシュはデバイスがシステムに居る間だけ使う
            if (_externalControlCache.TryGetValue(slot, out var cached) && cached.device.added) return cached;

            var device = InputSystem.GetDevice(ExternalInputDeviceLayout);

            if (device == null)
            {
                UsefulLogger.LogError(
                    "外部入力の仮想デバイスが見つかりません。" +
                    "UsefulToolkit/Input/Generate External Input Device で生成してください。", this);
                return null;
            }

            string slotName = EnumNameCache.GetName(slot);
            var control = device.TryGetChildControl(slotName);

            if (control == null)
            {
                UsefulLogger.LogError($"外部入力スロット [{slotName}] は仮想デバイスに生成されていません。", this);
                return null;
            }

            _externalControlCache[slot] = control;
            return control;
        }

        private void LogTypeMismatch(Enum slot, Type expected, Type actual)
        {
            UsefulLogger.LogError(
                $"外部入力スロット [{slot}] は {expected.Name} 型の為、{actual.Name} 型では書き込めません。", this);
        }

        /// <summary>
        /// 1つの入力コールバックの登録。どのActionのどのフェーズへ繋いだかを覚え、同じ組み合わせで解除する。
        /// </summary>
        private sealed class Registration
        {
            public InputAction Action { get; }
            public Action<InputAction.CallbackContext> Handler { get; }

            private readonly bool _started;
            private readonly bool _performed;
            private readonly bool _canceled;

            public Registration(InputAction action, Action<InputAction.CallbackContext> handler,
                bool started, bool performed, bool canceled)
            {
                Action = action;
                Handler = handler;
                _started = started;
                _performed = performed;
                _canceled = canceled;
            }

            public void Attach()
            {
                if (_started) Action.started += Handler;
                if (_performed) Action.performed += Handler;
                if (_canceled) Action.canceled += Handler;
            }

            public void Detach()
            {
                if (_started) Action.started -= Handler;
                if (_performed) Action.performed -= Handler;
                if (_canceled) Action.canceled -= Handler;
            }
        }
    }
}
