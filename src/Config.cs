using System.Collections.Generic;
using System.Xml.Serialization;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public enum KeyBindType
    {
        PluginToggle,
    }

    /// <summary>深度法線 (_CameraDepthNormalsTexture) の法線の作り方</summary>
    [XmlType("NormalSource")]
    public enum NormalSource
    {
        /// <summary>URP の法線プリパスを使い、法線の無い画素だけ深度から復元する</summary>
        Urp,
        /// <summary>全画素を深度から復元する</summary>
        Depth,
    }

    public class Config
    {
        public static readonly int CurrentVersion = 1;

        [XmlAttribute]
        public int version = 0;

        // 動作設定
        public bool pluginEnabled = true;
        public float keyRepeatTimeFirst = 0.15f;
        public float keyRepeatTime = 1f / 30f;
        public bool useHSVColor = false;

        // UI 倍率 (1 = 100%)
        public float uiScale = 1f;

        // 表示設定
        public int mainWindowPosX = -1;
        public int mainWindowPosY = -1;
        public int mainWindowWidth = 400;
        public int mainWindowHeight = 600;

        // 色1/色2 を持つエフェクトの簡易表示。色2 は色1 の RGB を流用し、不透明度だけを編集する
        public bool simpleGradientColor = false;

        /// <summary>URP の色バッファを 64bit (ARGBHalf) にして、空のグラデーションに出る階調の段差を抑える</summary>
        public bool reduceBanding = true;

        /// <summary>深度法線 (_CameraDepthNormalsTexture) の作り方。法線を使うエフェクトが有効な間だけ効く</summary>
        public NormalSource normalSource = NormalSource.Depth;

        /// <summary>固定プリセットの名前。PresetManager.DefaultPresetName はこの値を返す</summary>
        public const string DefaultPresetName = "デフォルト";

        /// <summary>起動時プリセットの初期値。同梱のサンプルプリセットを指す</summary>
        public const string DefaultStartupPresetName = "サンプルCRC";

        // 起動時に読み込むプリセット名
        public string startupPresetName = DefaultStartupPresetName;

        // 色設定
        public Color windowHoverColor = new Color(48 / 255f, 48 / 255f, 48 / 255f, 224 / 255f);

        // エフェクト設定は config.xml に永続化しない (EffectSettings が保持し、プリセットが永続化を担う)

        [XmlIgnore]
        public Dictionary<KeyBindType, KeyBind> keyBinds = new Dictionary<KeyBindType, KeyBind>
        {
            { KeyBindType.PluginToggle, new KeyBind("Alt+P") },
        };

        public struct KeyBindPair
        {
            public KeyBindType key;
            public string value;
        }

        [XmlElement("keyBind")]
        public KeyBindPair[] keyBindsXml
        {
            get
            {
                var result = new List<KeyBindPair>(keyBinds.Count);
                foreach (var pair in keyBinds)
                {
                    result.Add(new KeyBindPair { key = pair.Key, value = pair.Value.ToString() });
                }
                return result.ToArray();
            }
            set
            {
                if (value == null)
                {
                    return;
                }

                foreach (var pair in value)
                {
                    // 欠けた値・読めない値で上書きは採らない。キーが外れるとウィンドウを開く手段が無くなる
                    if (pair.value == null)
                    {
                        continue;
                    }
                    var keyBind = new KeyBind(pair.value);
                    if (pair.value.Length > 0 && keyBind.ToString().Length == 0)
                    {
                        continue;
                    }
                    keyBinds[pair.key] = keyBind;
                }
            }
        }

        [XmlIgnore]
        public bool dirty = false;

        public void ConvertVersion()
        {
            version = CurrentVersion;
        }

        public bool GetKey(KeyBindType keyBindType)
        {
            return keyBinds[keyBindType].GetKey();
        }

        public bool GetKeyDown(KeyBindType keyBindType)
        {
            return keyBinds[keyBindType].GetKeyDown();
        }

        public bool GetKeyUp(KeyBindType keyBindType)
        {
            return keyBinds[keyBindType].GetKeyUp();
        }

        public string GetKeyName(KeyBindType keyBindType)
        {
            return keyBinds[keyBindType].ToString();
        }
    }
}
