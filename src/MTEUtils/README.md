# MTEUtils（複製）

COM3D2 版 `COM3D2.PostEffects.Plugin` のサブモジュール MTEUtils から、GUI 基盤として必要なファイルだけを複製したもの。
参照元との差分を小さく保つため、名前空間は `COM3D2.MotionTimelineEditor` のまま変えていない。ライセンスは同じフォルダの `LICENSE`。

## 複製元

- リポジトリ: `W:\COM3D2_5\work\COM3D2.PostEffects.Plugin\source\COM3D25.PostEffects.Plugin\MTEUtils`
- コミット: `c168095730a2605b30003ee29b3aa0f89a5df2b0`

## 持ち込んだファイル（無改変）

- GUI: `GUIView.cs`、`GUIComboBox.cs`、`GUICache.cs`、`GUIScale.cs`、`TooltipDrawer.cs`、`UIScaleSliderRow.cs`
- ウィンドウ: `IGUIWindow.cs`、`IScreenScalableWindow.cs`、`ITabVisibleWindow.cs`、`WindowManagerBase.cs`、`DockableWindowBase.cs`、
  `WindowResizeController.cs`、`ResizeCursor.cs`、`TabBarDrawer.cs`、`TabBarLayout.cs`
- ポップアップ: `ColorPickerWindow.cs`、`ComboBoxPopupWindow.cs`、`DialogPopupWindow.cs`、`CurveEditorWindow.cs`、`TexturePickerWindow.cs`
- その他: `CurveData.cs`、`KeyBind.cs`、`ManagerRegistry.cs`、`NaturalStringComparer.cs`、`ReflectionFieldCopier.cs`、
  `ColorExtensions.cs`、`TransformCache.cs`

## 変えた点

- `MTEUtils.cs`
  - ログの出力先 `logOutput` の既定を「何もしない」にした（参照元は Unity のコンソールへ出し、別スレッドからは `MainThreadDispatcher` を経由していた）。
    プラグイン本体が `Plugin.Awake` で BepInEx のロガーへ差し替える。単体テストへ直リンクしたときに BepInEx・`MainThreadDispatcher` への依存を持ち込まないため
  - `PluginName` が取り除く接頭辞を `COM3D2.` から `CRC3D3.` にした
  - クラスを `partial` にし、ゲーム本体の型に触る `IsBodyReady`・`GetReadyMaidList` を `MTEUtils.Game.cs` へ分けた。`MTEUtils.cs` を単体テストへ直リンクできるようにするため
  - `GetReadyMaidList` を CRC の `GameMain.CharacterManager.allCharaList` から作るようにした。男性を含む一覧なので `boMAN` を除き、参照元と同じくメイドだけを返す
  - プラグイン本体と複製したファイルのどちらからも使われていないメンバーを削除した:
    `ModDirPath`、`CharacterMgr`、`PresetDirPath`、`AssertNull`、`showMemoryUsage`、`LogMemoryUsage`、`ShowDialog`、`ShowConfirmDialog`、
    `UIHide`、`UIResume`、`OpenDirectory`、`AdjustWindowPosition`、`ExecuteNextFrame`、`ExecuteAfterProcProp`、`ExecuteAfterMenuDataBaseReady`、
    `IsExistentFile`、`IsReady`、`EnqueueAction`、`GetPresetTypeName`、`GetNormalizedEulerAngles`、`FormatWithNamedParameters`
- `HostClients.cs`（新規）: 参照元の `*Client.cs`（SceneEditor などの他プラグインへのリフレクション連携）の代わり。
  同じ公開シグネチャで、他プラグインを探さず、「相手が居ない」ときに参照元が返す値を返す。
  対象は `DockingClient`、`InputRemapperClient`、`AutoEditModeClient`、`EditorStateClient`、`HistoryClient`、`TimelineLayerGateClient`、`UIScaleClient`

## 持ち込まなかったもの

- すべての `*Client.cs`（`HostClients.cs` で置き換え）
- COM3D2 のゲーム API に依存する、またはこのプラグインで使わないもの:
  `Extensions.cs`、`BinaryExtensions.cs`、`GearMenu.cs`、`BoneUtils.cs`、`MaidPart*.cs`、`MPNUtils.cs`、`ModMenuLoader.cs`、`PresetLoader.cs`、
  `TransformGizmo.cs`、`Gizmo*.cs`、`BinaryLoader.cs`、`AnimationLayerInfo.cs`、`PostEffectData.cs`、`MainThreadDispatcher.cs`、`ParallelHelper.cs`、
  `TextureLoader.cs`、`TextureUtils.cs`、`GUITreeView.cs`、`CustomFieldBase.cs`
- 後の計画でプラグイン本体を移植して足りなくなったものは、その時点で追加で複製し、ここへ書き足す
