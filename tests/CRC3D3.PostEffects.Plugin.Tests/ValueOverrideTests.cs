using System;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class ValueOverrideTests
    {
        private float _value;

        private void Apply(ValueOverride<float> o, float value) => o.Apply(() => _value, v => _value = v, value);
        private void Release(ValueOverride<float> o) => o.Release(() => _value, v => _value = v);

        [Fact]
        public void 要求値を変えても元の値は最初の値のまま()
        {
            var o = new ValueOverride<float>();
            _value = 0.3f;

            Apply(o, 0.5f);
            Apply(o, 0.7f);
            Apply(o, 0.9f);
            Assert.Equal(0.9f, _value);

            Release(o);
            Assert.Equal(0.3f, _value);
            Assert.False(o.isOwned);
        }

        [Fact]
        public void 所有中に外が書いた値を元の値にする()
        {
            var o = new ValueOverride<float>();
            _value = 0.3f;
            Apply(o, 0.5f);

            _value = 0.1f;
            Apply(o, 0.5f);
            Assert.Equal(0.5f, _value);

            Release(o);
            Assert.Equal(0.1f, _value);
        }

        [Fact]
        public void Releaseの直前に外が書いた値は残す()
        {
            var o = new ValueOverride<float>();
            _value = 0.3f;
            Apply(o, 0.5f);

            _value = 0.1f;
            Release(o);
            Assert.Equal(0.1f, _value);
            Assert.False(o.isOwned);
        }

        [Fact]
        public void 二重のReleaseは2回目に何も書かない()
        {
            var o = new ValueOverride<float>();
            _value = 0.3f;
            Apply(o, 0.5f);
            Release(o);

            _value = 0.8f;
            Release(o);
            Assert.Equal(0.8f, _value);
        }

        [Fact]
        public void Forgetは書かずに未所有にし次のApplyで今の値を覚え直す()
        {
            var o = new ValueOverride<float>();
            _value = 0.3f;
            Apply(o, 0.5f);

            o.Forget();
            Assert.False(o.isOwned);
            Assert.Equal(0.5f, _value);

            _value = 0.2f;
            Apply(o, 0.6f);
            Release(o);
            Assert.Equal(0.2f, _value);
        }

        [Fact]
        public void 書き込み側が値を丸めても外の書き込みと取り違えない()
        {
            var o = new ValueOverride<float>();
            _value = 0.3f;
            Action<float> clamping = v => _value = Math.Min(v, 1f);

            o.Apply(() => _value, clamping, 5f);
            o.Apply(() => _value, clamping, 5f);
            Assert.Equal(1f, _value);

            o.Release(() => _value, clamping);
            Assert.Equal(0.3f, _value);
        }

        [Fact]
        public void 書き込みが例外を投げてもReleaseで元の値を書く()
        {
            var o = new ValueOverride<float>();
            _value = 0.3f;
            var written = 0;

            Assert.Throws<InvalidOperationException>(() =>
                o.Apply(() => _value, _ => throw new InvalidOperationException(), 0.5f));
            Assert.True(o.isOwned);

            o.Release(() => _value, v => { _value = v; written++; });
            Assert.Equal(0.3f, _value);
            Assert.Equal(1, written);
        }

        [Fact]
        public void 値を変えてから例外を投げる書き込みでもReleaseで元の値を書く()
        {
            var o = new ValueOverride<float>();
            _value = 0.3f;

            Assert.Throws<InvalidOperationException>(() => o.Apply(() => _value, v =>
            {
                _value = v;
                throw new InvalidOperationException();
            }, 0.5f));
            Assert.Equal(0.5f, _value);

            Release(o);
            Assert.Equal(0.3f, _value);
            Assert.False(o.isOwned);
        }

        [Fact]
        public void Releaseの読み取りが例外を投げたら所有したままで次のReleaseで戻す()
        {
            var o = new ValueOverride<float>();
            _value = 0.3f;
            Apply(o, 0.5f);

            Assert.Throws<InvalidOperationException>(() =>
                o.Release(() => throw new InvalidOperationException(), v => _value = v));
            Assert.True(o.isOwned);
            Assert.Equal(0.5f, _value);

            Release(o);
            Assert.Equal(0.3f, _value);
            Assert.False(o.isOwned);
        }

        [Fact]
        public void Releaseの書き込みが例外を投げたら所有したままで次のReleaseで戻す()
        {
            var o = new ValueOverride<float>();
            _value = 0.3f;
            Apply(o, 0.5f);

            Assert.Throws<InvalidOperationException>(() =>
                o.Release(() => _value, v => throw new InvalidOperationException()));
            Assert.True(o.isOwned);

            Release(o);
            Assert.Equal(0.3f, _value);
            Assert.False(o.isOwned);
        }

        [Fact]
        public void 今の値が要求値と同じなら書かない()
        {
            var o = new ValueOverride<float>();
            _value = 0.5f;
            var written = 0;

            o.Apply(() => _value, v => { _value = v; written++; }, 0.5f);
            Assert.Equal(0, written);
            Assert.True(o.isOwned);
        }
    }
}
