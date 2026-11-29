using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>旧 Standard Assets 相当のエフェクトが共有する、マテリアルの用意と後始末</summary>
    public static class ImageEffectMaterials
    {
        /// <summary>
        /// shader 用のマテリアルを material に用意して返す。shader が null か未対応なら null を返す
        /// (呼び出し側は素通しにする)。シェーダーが差し替わったら作り直す
        /// </summary>
        public static Material Ensure(ref Material material, Shader shader)
        {
            if (shader == null || !shader.isSupported)
            {
                return null;
            }
            if (material != null && material.shader != shader)
            {
                Release(ref material);
            }
            if (material == null)
            {
                material = new Material(shader);
                material.hideFlags = HideFlags.DontSave;
            }
            return material;
        }

        /// <summary>material を破棄して null にする。null なら何もしない</summary>
        public static void Release(ref Material material)
        {
            if (material != null)
            {
                Object.DestroyImmediate(material);
                material = null;
            }
        }

        /// <summary>幅・高さを 1 以上に保って一時 RT を取る</summary>
        public static RenderTexture GetTemporary(int width, int height, RenderTextureFormat format)
        {
            return RenderTexture.GetTemporary(Mathf.Max(1, width), Mathf.Max(1, height), 0, format);
        }
    }
}
