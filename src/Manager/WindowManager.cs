using COM3D2.MotionTimelineEditor;
using CrcMove;
using CrcMove.Controller;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 他の Manager と違い ManagerBase ではなく MTEUtils の WindowManagerBase を継承する。
    /// ウィンドウ管理の実装を MTEUtils と共有するための例外
    /// </summary>
    public class WindowManager : WindowManagerBase
    {
        public MainWindow mainWindow = null;

        private bool _isCameraControlDisabled = false;
        private bool _isUIInputDisabled = false;
        private EventSystem _disabledEventSystem = null;
        private bool _isCameraPressInProgress = false;
        private bool _isCameraDragFromOutside = false;
        private bool _hasUnlockedFieldCursor = false;
        private bool _clickToRotateBeforeUnlock = false;

        private static WindowManager _instance = null;
        public static WindowManager instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new WindowManager();
                }
                return _instance;
            }
        }

        private WindowManager()
        {
        }

        public override void Init()
        {
            base.Init();

            mainWindow = new MainWindow();
            AddWindow(mainWindow);

            // カラー編集・カーブ編集・画像選択ウィンドウはメインウィンドウの描画結果を参照するため後に登録する
            AddWindow(ColorPickerWindow.instance);
            AddWindow(CurveEditorWindow.instance);
            AddWindow(TexturePickerWindow.instance);

            // ComboBoxPopupWindow はホストの描画中に開閉が確定するため、
            // コンボボックスを持つウィンドウより後に登録すること (同フレームで描画させる)
            AddWindow(ComboBoxPopupWindow.instance);

            // モーダルダイアログは常に最前面へ出すため最後に登録する
            AddWindow(DialogPopupWindow.instance);
        }

        public override void Update()
        {
            // 窓の Update が倍率の変化を拾ってビューを組み直すため、それより前に入れる (同フレームの描画に間に合わせる)
            GUIScale.scale = UIScaleClient.Resolve(ConfigManager.instance.config.uiScale);

            base.Update();
        }

        protected override void OnAfterUpdate()
        {
            UpdateInputBlock();
            UpdateFieldCursor(IsAnyWindowShown());
        }

        private bool IsAnyWindowShown()
        {
            foreach (var window in windows)
            {
                if (window.isShowWnd)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// フィールドの移動中はゲームがカーソルをロックして隠すので、ウィンドウの表示中だけ外して操作できるようにする。
        /// 外し方と掛け直し方は、ゲームの F1 キー (カーソルのロックの切り替え) と同じ
        /// </summary>
        private void UpdateFieldCursor(bool isWindowShown)
        {
            var mainCamera = GameMain.MainCamera;
            if (mainCamera == null)
            {
                _hasUnlockedFieldCursor = false;
                return;
            }

            var action = FieldCursorRule.Decide(
                isWindowShown, Cursor.lockState == CursorLockMode.Locked, IsFieldMoveMode(), _hasUnlockedFieldCursor);
            if (action == FieldCursorRule.Action.Unlock)
            {
                _clickToRotateBeforeUnlock = mainCamera.clickToRotate;
                Cursor.lockState = CursorLockMode.None;
                mainCamera.clickToRotate = true;
                _hasUnlockedFieldCursor = true;
            }
            else if (action == FieldCursorRule.Action.Relock)
            {
                Cursor.lockState = CursorLockMode.Locked;
                mainCamera.clickToRotate = _clickToRotateBeforeUnlock;
            }

            if (!isWindowShown)
            {
                _hasUnlockedFieldCursor = false;
            }
        }

        private static bool IsFieldMoveMode()
        {
            var controller = PlayerMoveController.Instance;
            return controller != null
                && controller.playerInput != null
                && controller.playerInput.currentMode == PlayerInput.Mode.Move;
        }

        /// <summary>
        /// ウィンドウ上にカーソルがある間はゲーム側のマウス入力を止める。
        /// 止めないと右クリックや左ドラッグでカメラが動き、
        /// またウィンドウ裏に隠れたゲーム UI のボタンまで押されてしまう
        /// </summary>
        private void UpdateInputBlock()
        {
            var isMouseOverWindow = false;
            foreach (var window in windows)
            {
                if (window.isShowWnd && MTEUtils.IsMouseOverWindowRect(window.windowRect))
                {
                    isMouseOverWindow = true;
                    break;
                }
            }

            UpdateCameraDragFromOutside(isMouseOverWindow);

            // ウィンドウ外から始まったドラッグを逃がすのはカメラ操作だけ。
            // UI 入力は誤操作防止を優先し、カーソルがウィンドウに乗った時点で塞ぐ
            UpdateCameraControl(isMouseOverWindow && !_isCameraDragFromOutside);
            UpdateUIInput(isMouseOverWindow);
        }

        /// <summary>
        /// ウィンドウ外で押し始めたドラッグは、途中でカーソルがウィンドウ内へ入ってもカメラ操作を続けさせる。
        /// 判定は押下フレームのカーソル位置だけで行い、以降はボタンをすべて離すまで維持する
        /// </summary>
        private void UpdateCameraDragFromOutside(bool isMouseOverWindow)
        {
            if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1) && !Input.GetMouseButton(2))
            {
                _isCameraPressInProgress = false;
                _isCameraDragFromOutside = false;
                return;
            }

            if (_isCameraPressInProgress)
            {
                return;
            }
            _isCameraPressInProgress = true;

            _isCameraDragFromOutside = !isMouseOverWindow;
        }

        private void UpdateCameraControl(bool shouldBlock)
        {
            var mainCamera = GameMain.MainCamera;
            if (mainCamera == null)
            {
                return;
            }

            if (shouldBlock)
            {
                // 自分が無効化する前から無効ならゲーム本体等の管理下なので触らない（復帰時に誤って有効化しないため）。
                // 無効化後に外部から有効へ戻された場合は毎フレーム無効化し直す
                if (_isCameraControlDisabled || mainCamera.inputEnabled)
                {
                    mainCamera.inputEnabled = false;
                    _isCameraControlDisabled = true;
                }
            }
            else if (_isCameraControlDisabled)
            {
                mainCamera.inputEnabled = true;
                _isCameraControlDisabled = false;
            }
        }

        /// <summary>
        /// ゲーム UI（uGUI）のイベント処理を止める。
        /// EventSystem はゲーム本体も入力の遮断に使いうるので、
        /// カメラ操作と同様に「自分が無効化したときだけ戻す」ガードを入れている
        /// </summary>
        private void UpdateUIInput(bool shouldBlock)
        {
            if (shouldBlock)
            {
                if (_isUIInputDisabled)
                {
                    return;
                }

                var eventSystem = EventSystem.current;
                if (eventSystem != null && eventSystem.enabled)
                {
                    eventSystem.enabled = false;
                    _disabledEventSystem = eventSystem;
                    _isUIInputDisabled = true;
                }
            }
            else if (_isUIInputDisabled)
            {
                RestoreUIInput();
            }
        }

        private void RestoreUIInput()
        {
            // シーン遷移で破棄されていれば、戻す相手も居ない
            if (_disabledEventSystem != null)
            {
                _disabledEventSystem.enabled = true;
            }
            _disabledEventSystem = null;
            _isUIInputDisabled = false;
        }

        private void RestoreInputBlock()
        {
            if (_isCameraControlDisabled)
            {
                _isCameraControlDisabled = false;

                var mainCamera = GameMain.MainCamera;
                if (mainCamera != null)
                {
                    mainCamera.inputEnabled = true;
                }
            }

            if (_isUIInputDisabled)
            {
                RestoreUIInput();
            }

            _isCameraPressInProgress = false;
            _isCameraDragFromOutside = false;
        }

        protected override void OnBeforeCloseWindows()
        {
            RestoreInputBlock();
            UpdateFieldCursor(false);
        }

        public override void OnChangedSceneLevel(Scene scene, LoadSceneMode sceneMode)
        {
            RestoreInputBlock();

            base.OnChangedSceneLevel(scene, sceneMode);
        }
    }
}
