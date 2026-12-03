using System;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class OverrideTargetTests
    {
        private sealed class FakeCamera
        {
            public bool alive = true;
            public int mode;
            public float blend;
            public bool throwOnWriteBlend;
        }

        private readonly OverrideTarget<FakeCamera> _target = new OverrideTarget<FakeCamera>(c => c.alive);
        private readonly OverrideTarget<FakeCamera>.Item<int> _mode;
        private readonly OverrideTarget<FakeCamera>.Item<float> _blend;

        public OverrideTargetTests()
        {
            _mode = _target.Add(c => c.mode, (c, v) => c.mode = v);
            _blend = _target.Add(c => c.blend, (c, v) =>
            {
                if (c.throwOnWriteBlend)
                {
                    throw new InvalidOperationException();
                }
                c.blend = v;
            });
        }

        private void ApplyAll(FakeCamera camera, int mode, float blend)
        {
            if (_target.Use(camera))
            {
                _mode.Apply(mode);
                _blend.Apply(blend);
            }
        }

        [Fact]
        public void 外が1項目だけ書いたときはその項目だけ元の値が更新される()
        {
            var camera = new FakeCamera { mode = 1, blend = 0.5f };
            ApplyAll(camera, 3, 0.9f);

            camera.mode = 2;
            ApplyAll(camera, 3, 0.9f);

            _target.ReleaseAll();
            Assert.Equal(2, camera.mode);
            Assert.Equal(0.5f, camera.blend);
        }

        [Fact]
        public void 生きている古い対象は戻してから新しい対象へ書く()
        {
            var a = new FakeCamera { mode = 1, blend = 0.5f };
            var b = new FakeCamera { mode = 2, blend = 0.6f };
            ApplyAll(a, 3, 0.9f);

            ApplyAll(b, 3, 0.9f);
            Assert.Equal(1, a.mode);
            Assert.Equal(0.5f, a.blend);
            Assert.Equal(3, b.mode);

            _target.ReleaseAll();
            Assert.Equal(2, b.mode);
            Assert.Equal(0.6f, b.blend);
        }

        [Fact]
        public void 破棄済みの古い対象には書かない()
        {
            var a = new FakeCamera { mode = 1, blend = 0.5f };
            var b = new FakeCamera { mode = 2, blend = 0.6f };
            ApplyAll(a, 3, 0.9f);

            a.alive = false;
            ApplyAll(b, 3, 0.9f);
            Assert.Equal(3, a.mode);
            Assert.Equal(0.9f, a.blend);

            _target.ReleaseAll();
            Assert.Equal(2, b.mode);
        }

        [Fact]
        public void 対象がnullのフレームは古い対象を戻しApplyしない()
        {
            var a = new FakeCamera { mode = 1, blend = 0.5f };
            ApplyAll(a, 3, 0.9f);

            Assert.False(_target.Use(null));
            _mode.Apply(3);
            Assert.Equal(1, a.mode);
            Assert.Equal(0.5f, a.blend);
            Assert.Null(_target.current);
        }

        [Fact]
        public void AからBからAへ戻ると今のAの値を元の値として覚え直す()
        {
            var a = new FakeCamera { mode = 1, blend = 0.5f };
            var b = new FakeCamera { mode = 2, blend = 0.6f };
            ApplyAll(a, 3, 0.9f);
            ApplyAll(b, 3, 0.9f);

            a.mode = 4;
            ApplyAll(a, 3, 0.9f);
            Assert.Equal(2, b.mode);
            Assert.Equal(3, a.mode);

            _target.ReleaseAll();
            Assert.Equal(4, a.mode);
            Assert.Equal(0.5f, a.blend);
        }

        [Fact]
        public void Applyの途中の例外の後でも所有済みの項目はReleaseで戻る()
        {
            var a = new FakeCamera { mode = 1, blend = 0.5f, throwOnWriteBlend = true };
            Assert.Throws<InvalidOperationException>(() => ApplyAll(a, 3, 0.9f));
            Assert.Equal(3, a.mode);

            a.throwOnWriteBlend = false;
            _target.ReleaseAll();
            Assert.Equal(1, a.mode);
            Assert.Equal(0.5f, a.blend);
        }

        [Fact]
        public void 書き戻しの例外があっても残りの項目を戻してから投げ直し失敗した項目は次に戻せる()
        {
            var a = new FakeCamera { mode = 1, blend = 0.5f };
            ApplyAll(a, 3, 0.9f);

            a.throwOnWriteBlend = true;
            Assert.Throws<InvalidOperationException>(() => _target.ReleaseAll());
            Assert.Equal(1, a.mode);
            Assert.True(_blend.isOwned);

            a.throwOnWriteBlend = false;
            _target.ReleaseAll();
            Assert.Equal(0.5f, a.blend);
            Assert.False(_blend.isOwned);
        }

        [Fact]
        public void 所有しなくなった項目だけを戻せる()
        {
            var a = new FakeCamera { mode = 1, blend = 0.5f };
            ApplyAll(a, 3, 0.9f);

            _target.Use(a);
            _mode.Apply(2);
            _blend.Release();
            Assert.Equal(2, a.mode);
            Assert.Equal(0.5f, a.blend);
            Assert.False(_blend.isOwned);

            _target.ReleaseAll();
            Assert.Equal(1, a.mode);
        }
    }
}
