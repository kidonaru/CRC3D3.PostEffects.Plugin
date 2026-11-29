using System;
using System.IO;
using System.Text;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>設定・プリセットのファイルを、書き込みに失敗しても以前の内容を失わない形で書く</summary>
    public static class SafeFile
    {
        /// <summary>
        /// write で書いた内容 (BOM 無しの UTF-8) で path を置き換える。
        /// write や書き込みが例外を投げたときは path を元のまま残し、一時ファイルを消してから例外をそのまま投げる
        /// </summary>
        public static void WriteText(string path, Action<TextWriter> write)
        {
            var tempPath = path + ".tmp";
            try
            {
                using (var writer = new StreamWriter(tempPath, false, new UTF8Encoding(false)))
                {
                    write(writer);
                }

                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(tempPath, path);
            }
            catch
            {
                TryDelete(tempPath);
                throw;
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (IOException)
            {
                // 消せなくても元の例外を優先して伝える。次回の書き込みで上書きされる
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
