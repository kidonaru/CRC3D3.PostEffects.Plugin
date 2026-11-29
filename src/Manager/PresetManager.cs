using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using COM3D2.MotionTimelineEditor;

namespace CRC3D3.PostEffects.Plugin
{
    public class PresetManager : ManagerBase
    {
        // XML 宣言の encoding を UTF-8 にするための StringWriter。
        // 既定の StringWriter は UTF-16 を名乗るため、UTF-8 で書き出すプリセットファイルと食い違ってしまう
        private class Utf8StringWriter : StringWriter
        {
            public override Encoding Encoding
            {
                get { return Encoding.UTF8; }
            }
        }

        public static readonly string PresetDirPath =
            MTEUtils.CombinePaths(PluginUtils.UserDataPath, "PostEffects", "Presets");

        // ファイルを持たない固定プリセット。全エフェクト無効＋プラグイン既定値を表す。
        // 上書き・削除はできず、起動時プリセットが読めないときの戻り先になる
        public const string DefaultPresetName = Config.DefaultPresetName;

        public static bool IsDefaultPreset(string name)
        {
            return name == DefaultPresetName;
        }

        private static PresetManager _instance = null;
        public static PresetManager instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new PresetManager();
                }
                return _instance;
            }
        }

        // 拡張子なしのプリセット名一覧 (先頭が固定プリセット、以降は自然順ソート)
        public List<string> presetNames = new List<string>();

        private PresetManager()
        {
        }

        public override void Init()
        {
            UpdatePresetNames();

            // 起動時は指定プリセットから始める (前回終了時の編集内容は引き継がない)
            LoadStartupPreset();
        }

        /// <summary>
        /// 「既定」に指定されたプリセット (起動時プリセット) を読み込む。
        /// 読めなかったときは固定プリセット (全エフェクト無効) で始める
        /// </summary>
        public bool LoadStartupPreset()
        {
            if (LoadPreset(config.startupPresetName))
            {
                return true;
            }
            return LoadPreset(DefaultPresetName);
        }

        private static string GetPresetPath(string name)
        {
            return MTEUtils.CombinePaths(PresetDirPath, name + ".xml");
        }

        public void UpdatePresetNames()
        {
            presetNames.Clear();
            try
            {
                if (Directory.Exists(PresetDirPath))
                {
                    foreach (var path in Directory.GetFiles(PresetDirPath, "*.xml"))
                    {
                        var name = Path.GetFileNameWithoutExtension(path);
                        if (IsDefaultPreset(name))
                        {
                            // 固定プリセットと同名のファイル (旧バージョンで保存されたもの等) は
                            // 一覧を二重にしないため除外する。存在に気付けるよう警告を出す
                            MTEUtils.LogWarning(
                                "固定プリセットと同名のため一覧に出せません。改名してください: {0}", path);
                            continue;
                        }
                        presetNames.Add(name);
                    }
                    presetNames.Sort(new NaturalStringComparer());
                }
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }

            presetNames.Insert(0, DefaultPresetName);
        }

        public bool SavePreset(string name)
        {
            if (string.IsNullOrEmpty(name) ||
                name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                MTEUtils.LogWarning("プリセット名が不正です: {0}", name);
                return false;
            }

            if (IsDefaultPreset(name))
            {
                MTEUtils.LogWarning("固定プリセットは上書きできません: {0}", name);
                return false;
            }

            try
            {
                Directory.CreateDirectory(PresetDirPath);

                var preset = new PostEffectsPreset();
                preset.CaptureFrom(EffectSettings.instance);

                SafeFile.WriteText(GetPresetPath(name), writer => PresetXml.Save(preset, writer));

                UpdatePresetNames();
                EffectSettings.instance.dirty = false;
                return true;
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
                MTEUtils.LogError("プリセットの保存に失敗しました: {0}", name);
                return false;
            }
        }

        /// <summary>
        /// プリセットを読み込んで現在のエフェクト設定へ反映する。
        /// ファイルが無い・文法が壊れているなど読めなかったときは、現在の設定を変えずにログを出して false を返す
        /// </summary>
        public bool LoadPreset(string name)
        {
            try
            {
                PostEffectsPreset preset;

                if (IsDefaultPreset(name))
                {
                    // 固定プリセットはファイルを持たず、初期値そのものを表す
                    preset = new PostEffectsPreset();
                }
                else
                {
                    var path = GetPresetPath(name);
                    if (File.Exists(path))
                    {
                        using (var reader = new StreamReader(path, Encoding.UTF8))
                        {
                            preset = PresetXml.Load(reader, out var error);
                            if (preset == null)
                            {
                                MTEUtils.LogError("プリセットを読めなかったため、現在の設定のままにします: {0} ({1})", path, error);
                                return false;
                            }
                        }
                    }
                    else
                    {
                        // 固定プリセットへ落とす形は採らない。一覧の表示後に消えたファイルを選んだだけで、未保存の編集が既定値に変わる
                        MTEUtils.LogWarning("プリセットが見つかりません: {0}", name);
                        return false;
                    }
                }

                preset.ApplyTo(EffectSettings.instance);
                EffectSettings.instance.dirty = false;
                return true;
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
                MTEUtils.LogError("プリセットの読み込みに失敗しました: {0}", name);
                return false;
            }
        }

        /// <summary>
        /// 現在のエフェクト設定をプリセットと同じ形式の XML 文字列で返す (失敗時は null)
        /// </summary>
        public string CapturePresetXml()
        {
            try
            {
                var preset = new PostEffectsPreset();
                preset.CaptureFrom(EffectSettings.instance);

                using (var writer = new Utf8StringWriter())
                {
                    PresetXml.Save(preset, writer);
                    return writer.ToString();
                }
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
                MTEUtils.LogError("プリセットXMLの生成に失敗しました");
                return null;
            }
        }

        /// <summary>
        /// プリセット形式の XML 文字列を現在のエフェクト設定へ反映する。
        /// 読めなかったときは現在の設定を変えずに false を返す
        /// </summary>
        public bool ApplyPresetXml(string xml)
        {
            if (string.IsNullOrEmpty(xml))
            {
                return false;
            }

            try
            {
                using (var reader = new StringReader(xml))
                {
                    var preset = PresetXml.Load(reader, out var error);
                    if (preset == null)
                    {
                        MTEUtils.LogError("プリセットXMLの適用に失敗しました: {0}", error);
                        return false;
                    }

                    // 選択中のプリセットとは別経路で設定が変わるため、未保存扱いにする
                    EffectSettings.instance.dirty = true;
                    preset.ApplyTo(EffectSettings.instance);
                }
                return true;
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
                MTEUtils.LogError("プリセットXMLの適用に失敗しました");
                return false;
            }
        }

        /// <summary>
        /// SceneCapture プリセット XML のエフェクト設定を現在の設定へ反映する。
        /// 読めない XML は設定を変えずに false。Effects セクションが無い・空なら何もせず true (未保存扱いにもしない)
        /// </summary>
        public bool ApplySceneCaptureXml(string xml)
        {
            if (string.IsNullOrEmpty(xml))
            {
                return false;
            }

            try
            {
                List<string> unresolved;
                var preset = SceneCaptureImporter.Parse(xml, out unresolved);

                if (unresolved.Count > 0)
                {
                    // 項目ごとに出す形は採らない。1 回の取り込みでログが埋まる
                    MTEUtils.LogWarning(
                        "SceneCapture プリセットに未対応の項目があります: {0}",
                        string.Join(", ", unresolved.ToArray()));
                }

                if (preset == null)
                {
                    return true;
                }

                // 未保存扱いにしない形は採らない。選択中のプリセットとは別の経路で設定が変わる
                EffectSettings.instance.dirty = true;
                preset.ApplyTo(EffectSettings.instance);
                return true;
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
                MTEUtils.LogError("SceneCapture プリセットの適用に失敗しました");
                return false;
            }
        }

        /// <summary>SceneCapture のプリセットを取り込むときに読むフォルダ</summary>
        public static readonly string SceneCaptureDirPath =
            MTEUtils.CombinePaths(PluginUtils.UserDataPath, "PostEffects", "SceneCapture");

        /// <summary>
        /// 取り込み用フォルダにある XML の名前 (拡張子なし、自然順) を返す。フォルダが無ければ作って空を返す
        /// </summary>
        public List<string> GetSceneCaptureFileNames()
        {
            var names = new List<string>();
            try
            {
                Directory.CreateDirectory(SceneCaptureDirPath);
                foreach (var path in Directory.GetFiles(SceneCaptureDirPath, "*.xml"))
                {
                    names.Add(Path.GetFileNameWithoutExtension(path));
                }
                names.Sort(new NaturalStringComparer());
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
            return names;
        }

        /// <summary>
        /// 取り込み用フォルダの XML を読んで ApplySceneCaptureXml へ渡す。ファイルが無い・読めないときは設定を変えずに false
        /// </summary>
        public bool ImportSceneCaptureFile(string name)
        {
            var path = MTEUtils.CombinePaths(SceneCaptureDirPath, name + ".xml");
            string xml;
            try
            {
                if (!File.Exists(path))
                {
                    MTEUtils.LogWarning("SceneCapture プリセットが見つかりません: {0}", name);
                    return false;
                }
                xml = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
                MTEUtils.LogError("SceneCapture プリセットを読めませんでした: {0}", name);
                return false;
            }
            return ApplySceneCaptureXml(xml);
        }

        public void DeletePreset(string name)
        {
            if (IsDefaultPreset(name))
            {
                MTEUtils.LogWarning("固定プリセットは削除できません: {0}", name);
                return;
            }

            try
            {
                var path = GetPresetPath(name);
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                UpdatePresetNames();

                // 起動時プリセットが消えたまま残らないよう固定プリセットへ戻す
                if (config.startupPresetName == name)
                {
                    config.startupPresetName = DefaultPresetName;
                    config.dirty = true;
                }
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
                MTEUtils.LogError("プリセットの削除に失敗しました: {0}", name);
            }
        }
    }
}
