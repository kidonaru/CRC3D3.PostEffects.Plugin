namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>キャラマスクの要求を、カメラとフレームごとに集める。描画には依存しない</summary>
    public sealed class CharacterMaskRequest
    {
        private const int NoFrame = int.MinValue;

        private int _cameraId;
        private int _frame = NoFrame;
        private bool _includeOccluders;

        /// <summary>
        /// cameraId のカメラで frame にマスクが要ることを登録する。同じカメラ・同じフレームの要求は
        /// includeOccluders を OR し、別のカメラか別のフレームの要求は前の要求を上書きする
        /// </summary>
        public void Request(int cameraId, int frame, bool includeOccluders)
        {
            if (_frame == frame && _cameraId == cameraId)
            {
                _includeOccluders |= includeOccluders;
                return;
            }
            _cameraId = cameraId;
            _frame = frame;
            _includeOccluders = includeOccluders;
        }

        public bool IsRequested(int cameraId, int frame)
        {
            return _frame == frame && _cameraId == cameraId;
        }

        public bool IncludeOccluders(int cameraId, int frame)
        {
            return IsRequested(cameraId, frame) && _includeOccluders;
        }

        /// <summary>最後の要求から 2 フレーム以上たったか (要求が一度も無ければ true)</summary>
        public bool ShouldRelease(int frame)
        {
            return _frame == NoFrame || frame - _frame >= 2;
        }
    }
}
