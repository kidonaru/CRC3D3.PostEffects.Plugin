using System.ComponentModel;
using COM3D2.MotionTimelineEditor;

namespace CRC3D3.PostEffects.Plugin
{
    public class WhiteBalanceSetting
    {
        public bool enabled = false;
        public float temperature = 0f;
        public float tint = 0f;
        [DefaultValue(false)] public bool timeOfDayEnabled = false;
        [DefaultValue(0f)] public float twilightTemperature = 0f;
        [DefaultValue(0f)] public float nightTemperature = 0f;
    }
}
