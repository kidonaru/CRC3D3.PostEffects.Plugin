namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 描画パスを積んだときのカメラとフレームを覚え、その描画で 1 回だけ実行を許す。描画には依存しない
    /// </summary>
    public sealed class EnqueueTicket
    {
        private bool _issued;
        private int _cameraId;
        private int _frame;

        /// <summary>cameraId のカメラの frame の描画に積んだことを記録する。前の記録は上書きする</summary>
        public void Issue(int cameraId, int frame)
        {
            _issued = true;
            _cameraId = cameraId;
            _frame = frame;
        }

        /// <summary>記録と同じカメラ・同じフレームなら記録を消して true を返す。それ以外は記録を残して false を返す</summary>
        public bool TryConsume(int cameraId, int frame)
        {
            if (!_issued || _frame != frame || _cameraId != cameraId)
            {
                return false;
            }
            _issued = false;
            return true;
        }
    }
}
