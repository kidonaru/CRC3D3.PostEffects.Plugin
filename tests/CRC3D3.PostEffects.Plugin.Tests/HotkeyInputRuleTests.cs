using COM3D2.MotionTimelineEditor;
using UnityEngine;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class HotkeyInputRuleTests
    {
        private static readonly KeyBind AltP = new KeyBind("Alt+P");

        [Fact]
        public void プラグインのキーと同じ組み合わせならゲームのキーを止める()
        {
            Assert.True(HotkeyInputRule.IsReserved(AltP, KeyCode.P, ctrl: false, shift: false, alt: true));
        }

        [Fact]
        public void 修飾キーが無ければゲームのキーを止めない()
        {
            Assert.False(HotkeyInputRule.IsReserved(AltP, KeyCode.P, ctrl: false, shift: false, alt: false));
        }

        [Fact]
        public void 修飾キーが余分に押されていればゲームのキーを止めない()
        {
            Assert.False(HotkeyInputRule.IsReserved(AltP, KeyCode.P, ctrl: true, shift: false, alt: true));
        }

        [Fact]
        public void 別のキーならゲームのキーを止めない()
        {
            Assert.False(HotkeyInputRule.IsReserved(AltP, KeyCode.M, ctrl: false, shift: false, alt: true));
        }

        [Fact]
        public void 修飾キーだけのキー設定ではゲームのキーを止めない()
        {
            Assert.False(HotkeyInputRule.IsReserved(new KeyBind("Alt"), KeyCode.P, ctrl: false, shift: false, alt: true));
        }

        [Fact]
        public void キー設定が無ければゲームのキーを止めない()
        {
            Assert.False(HotkeyInputRule.IsReserved(null, KeyCode.P, ctrl: false, shift: false, alt: true));
        }
    }
}
