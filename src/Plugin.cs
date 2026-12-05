using System;
using BepInEx;
using BepInEx.Logging;
using COM3D2.MotionTimelineEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CRC3D3.PostEffects.Plugin
{
    public class GUIOption : GUIOptionBase
    {
        public override float keyRepeatTimeFirst => config.keyRepeatTimeFirst;
        public override float keyRepeatTime => config.keyRepeatTime;
        public override bool useHSVColor
        {
            get => config.useHSVColor;
            set
            {
                config.useHSVColor = value;
                config.dirty = true;
            }
        }
        public override Color windowHoverColor => config.windowHoverColor;
        // UI のアクセントカラー（トグル・ボタン等の有効状態）をシアンにする
        public override Color accentColor => Color.cyan;
        public override Texture2D changeIcon => PluginResources.changeIcon;
        public override Texture2D favoriteOffIcon => null;
        public override Texture2D favoriteOnIcon => null;

        private static Config config => ConfigManager.instance.config;
    }

    [BepInPlugin(PluginInfo.PluginGuid, PluginInfo.PluginFullName, PluginInfo.PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;

        private bool _isEnable = false;
        /// <summary>メインウィンドウの表示状態。エフェクトの適用はこの値に関わらず続く</summary>
        public bool isEnable
        {
            get => _isEnable;
            set
            {
                if (_isEnable == value)
                {
                    return;
                }

                _isEnable = value;

                if (value)
                {
                    OnPluginEnable();
                }
                else
                {
                    OnPluginDisable();
                }
            }
        }

        public static Plugin instance { get; private set; }

        // タイトル画面のシーン名。戻ったらウィンドウを閉じる
        private const string TitleSceneName = "SceneTitle";

        private static ManagerRegistry managerRegistry => ManagerRegistry.instance;
        private static WindowManager windowManager => WindowManager.instance;
        private static ConfigManager configManager => ConfigManager.instance;
        private static Config config => ConfigManager.instance.config;
        private static PostEffectManager postEffectManager => PostEffectManager.instance;

        private bool _initialized = false;

        private bool _appliedWhileEnabled = false;

        private void Awake()
        {
            Log = Logger;
            MTEUtils.logOutput = WriteMteLog;
            instance = this;
            Log.LogInfo($"{PluginInfo.PluginFullName} {PluginInfo.PluginVersion} を読み込みました");
        }

        private void Start()
        {
            try
            {
                Initialize();
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        private void Update()
        {
            try
            {
                if (!_initialized || !config.pluginEnabled)
                {
                    return;
                }

                if (config.GetKeyDown(KeyBindType.PluginToggle))
                {
                    isEnable = !isEnable;
                }

                if (isEnable)
                {
                    managerRegistry.Update();
                }
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        private void LateUpdate()
        {
            try
            {
                if (!_initialized)
                {
                    return;
                }

                if (!config.pluginEnabled)
                {
                    if (_appliedWhileEnabled)
                    {
                        _appliedWhileEnabled = false;
                        postEffectManager.RestoreAll();
                    }
                    return;
                }
                _appliedWhileEnabled = true;

                // エフェクトはウィンドウ非表示 (isEnable=false) 中でも適用し続ける。
                // ゲーム側がカメラ設定を毎フレーム上書きするため LateUpdate で対抗する
                postEffectManager.LateUpdate();

                if (isEnable)
                {
                    managerRegistry.LateUpdate();
                }
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        private void OnChangedSceneLevel(Scene scene, LoadSceneMode sceneMode)
        {
            try
            {
                if (!config.pluginEnabled)
                {
                    return;
                }

                if (scene.name == TitleSceneName)
                {
                    this.isEnable = false;
                }

                managerRegistry.OnChangedSceneLevel(scene, sceneMode);
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        private void OnApplicationQuit()
        {
            if (_initialized)
            {
                configManager.SaveConfigXml();
            }
        }

        private void OnDestroy()
        {
            try
            {
                if (_initialized)
                {
                    // ウィンドウを閉じて入力遮断を解き、カメラ上のエフェクトを元の状態へ戻す (以後 Update が走らないため)
                    isEnable = false;
                    postEffectManager.RestoreAll();
                }
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }

            LegacyEffectHost.instance.Uninstall();
            GameHotkeyGuard.Uninstall();
            TaaJitterRestorer.Uninstall();
            GameBloomPrecisionPatch.Uninstall();
            SceneManager.sceneLoaded -= OnChangedSceneLevel;
            EditorStateClient.Unsubscribe(OnEditorEnabledChanged);
        }

        private void Initialize()
        {
            MTEUtils.Log("初期化中...");
            MTEUtils.LogDebug("Unity Version: " + Application.unityVersion);

            configManager.Init();

            GUIView.option = new GUIOption();

            if (!config.pluginEnabled)
            {
                MTEUtils.Log("プラグインが無効になっています");
                return;
            }

            SceneManager.sceneLoaded += OnChangedSceneLevel;

            // PostEffectManager はウィンドウ非表示中も動かすため registry には登録しない
            postEffectManager.Init();
            // カメラ未生成ならここでは何もせず、LateUpdate のカメラ検知で組み直される
            postEffectManager.PrepareAll();

            managerRegistry.RegisterManager(WindowManager.instance);
            managerRegistry.RegisterManager(ConfigManager.instance);
            managerRegistry.RegisterManager(PresetManager.instance);

            LegacyEffectHost.instance.Install();
            GameHotkeyGuard.Install();
            TaaJitterRestorer.Install();
            GameBloomPrecisionPatch.Install();

            // 他プラグインの編集状態に追従する口。CRC には連携先が無く、HostClients の実装は何もしない
            EditorStateClient.Subscribe(OnEditorEnabledChanged);

            _initialized = true;
        }

        private void OnGUI()
        {
            try
            {
                if (isEnable)
                {
                    windowManager.OnGUI();
                }
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        public void OnLoad()
        {
            MTEUtils.LogDebug("Plugin.OnLoad");
            managerRegistry.OnLoad();
        }

        private void OnPluginEnable()
        {
            MTEUtils.Log("プラグインが有効になりました");
            OnLoad();
            managerRegistry.OnPluginEnable();
        }

        private void OnPluginDisable()
        {
            MTEUtils.Log("プラグインが無効になりました");
            managerRegistry.OnPluginDisable();
        }

        private void OnEditorEnabledChanged(bool enabled)
        {
            try
            {
                isEnable = enabled;
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        private static void WriteMteLog(MTEUtils.LogLevel level, string message, Exception e)
        {
            switch (level)
            {
                case MTEUtils.LogLevel.Exception:
                    Log.LogError(e);
                    break;
                case MTEUtils.LogLevel.Error:
                    Log.LogError(message);
                    break;
                case MTEUtils.LogLevel.Warning:
                    Log.LogWarning(message);
                    break;
                default:
                    Log.LogInfo(message);
                    break;
            }
        }
    }
}
