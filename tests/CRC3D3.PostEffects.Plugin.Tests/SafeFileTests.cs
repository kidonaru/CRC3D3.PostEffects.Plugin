using System;
using System.IO;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class SafeFileTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "SafeFileTests_" + Guid.NewGuid().ToString("N"));

        public SafeFileTests()
        {
            Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            Directory.Delete(_dir, true);
        }

        [Fact]
        public void WriteText_NewFile_WritesContent()
        {
            var path = Path.Combine(_dir, "a.xml");
            SafeFile.WriteText(path, w => w.Write("new"));
            Assert.Equal("new", File.ReadAllText(path));
        }

        [Fact]
        public void WriteText_ExistingFile_ReplacesContent()
        {
            var path = Path.Combine(_dir, "a.xml");
            File.WriteAllText(path, "old");
            SafeFile.WriteText(path, w => w.Write("new"));
            Assert.Equal("new", File.ReadAllText(path));
        }

        [Fact]
        public void WriteText_WriterThrows_KeepsOldContentAndLeavesNoTempFile()
        {
            var path = Path.Combine(_dir, "a.xml");
            File.WriteAllText(path, "old");
            Assert.Throws<InvalidOperationException>(() => SafeFile.WriteText(path, w =>
            {
                w.Write("partial");
                throw new InvalidOperationException("test");
            }));
            Assert.Equal("old", File.ReadAllText(path));
            Assert.Single(Directory.GetFiles(_dir));
        }
    }
}
