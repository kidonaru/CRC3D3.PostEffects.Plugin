using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class FieldCursorRuleTests
    {
        [Fact]
        public void フィールドの移動中にウィンドウを出すとロックを外す()
        {
            Assert.Equal(FieldCursorRule.Action.Unlock,
                FieldCursorRule.Decide(
                    isWindowShown: true, isCursorLocked: true,
                    isFieldMoveMode: true, isUnlockedByPlugin: false));
        }

        [Fact]
        public void 表示中にゲームがロックを掛け直したらまた外す()
        {
            Assert.Equal(FieldCursorRule.Action.Unlock,
                FieldCursorRule.Decide(
                    isWindowShown: true, isCursorLocked: true,
                    isFieldMoveMode: true, isUnlockedByPlugin: true));
        }

        [Fact]
        public void フィールドの移動中でなければ表示中でもロックに触らない()
        {
            Assert.Equal(FieldCursorRule.Action.None,
                FieldCursorRule.Decide(
                    isWindowShown: true, isCursorLocked: true,
                    isFieldMoveMode: false, isUnlockedByPlugin: false));
        }

        [Fact]
        public void ロックされていなければ表示中でも何もしない()
        {
            Assert.Equal(FieldCursorRule.Action.None,
                FieldCursorRule.Decide(
                    isWindowShown: true, isCursorLocked: false,
                    isFieldMoveMode: true, isUnlockedByPlugin: false));
        }

        [Fact]
        public void 自分で外したロックはウィンドウを閉じたら掛け直す()
        {
            Assert.Equal(FieldCursorRule.Action.Relock,
                FieldCursorRule.Decide(
                    isWindowShown: false, isCursorLocked: false,
                    isFieldMoveMode: true, isUnlockedByPlugin: true));
        }

        [Fact]
        public void 自分で外していなければ閉じてもロックを掛けない()
        {
            Assert.Equal(FieldCursorRule.Action.None,
                FieldCursorRule.Decide(
                    isWindowShown: false, isCursorLocked: false,
                    isFieldMoveMode: true, isUnlockedByPlugin: false));
        }

        [Fact]
        public void 表示中にゲームが移動を止めていたら閉じてもロックを掛けない()
        {
            Assert.Equal(FieldCursorRule.Action.None,
                FieldCursorRule.Decide(
                    isWindowShown: false, isCursorLocked: false,
                    isFieldMoveMode: false, isUnlockedByPlugin: true));
        }

        [Fact]
        public void 閉じたときに既にロックされていれば何もしない()
        {
            Assert.Equal(FieldCursorRule.Action.None,
                FieldCursorRule.Decide(
                    isWindowShown: false, isCursorLocked: true,
                    isFieldMoveMode: true, isUnlockedByPlugin: true));
        }
    }
}
