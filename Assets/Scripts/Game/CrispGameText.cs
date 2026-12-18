using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SanGuo.Game
{
    /// <summary>
    /// 工作室顶级商业文字特效组件（100% 对齐 minigame-ui-ux/references/handcrafted-ui-and-display-typography.md §5.3）：
    /// - 单组件零 GC 替代 Unity 原生 Outline + Shadow 双挂造成的 10 倍错位糊字重影；
    /// - 12 方向圆周顺滑同色系深描边 + 紧贴 3D 立体底沿（BottomLip）+ 柔和投影 + 主字面纵向奶白高光渐变；
    /// - 静态复用顶点池，每帧 0 B GC，iPhone 3× Retina 与微信真机下边缘如矢量印刷般锐利！
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CrispGameText : Outline
    {
        public Color OutlineColor = new Color(0.14f, 0.08f, 0.04f, 0.96f);
        public float OutlineRadius = 2.6f;
        public float BottomLipOffset = 1.8f;
        public bool EnableShadow = true;
        public Color ShadowColor = new Color(0.04f, 0.03f, 0.02f, 0.48f);
        public Vector2 ShadowOffset = new Vector2(0f, -3.2f);
        public bool EnableVerticalGradient = true;
        public Color TopTint = Color.white;
        public Color BottomTint = new Color(0.99f, 0.93f, 0.78f, 1f);

        static readonly List<UIVertex> SrcVerts = new List<UIVertex>(512);
        static readonly List<UIVertex> OutVerts = new List<UIVertex>(4096);

        // 12 向 30° 圆周单位偏移表（短/中文本）与 8 向回退表（长文本控顶点）
        static readonly Vector2[] Dir12 = BuildCircleDirs(12);
        static readonly Vector2[] Dir8  = BuildCircleDirs(8);

        static Vector2[] BuildCircleDirs(int n)
        {
            var arr = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float rad = i * (Mathf.PI * 2f / n);
                arr[i] = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            }
            return arr;
        }

        public static CrispGameText Apply(GameObject go, Color outlineColor, float radius = 2.6f, float lip = 1.8f, bool gradient = true, Color? bottomTint = null)
        {
            if (go == null) return null;
            // 移除任何旧版 Unity Outline / Shadow（Outline 派生自 Shadow），保留自身，彻底杜绝 10 倍错位重影
            var oldShadows = go.GetComponents<Shadow>();
            for (int i = 0; i < oldShadows.Length; i++)
            {
                if (oldShadows[i] != null && !(oldShadows[i] is CrispGameText))
                    Destroy(oldShadows[i]);
            }

            var fx = go.GetComponent<CrispGameText>();
            if (fx == null) fx = go.AddComponent<CrispGameText>();
            fx.OutlineColor = outlineColor;
            fx.OutlineRadius = radius;
            fx.BottomLipOffset = lip;
            fx.EnableVerticalGradient = gradient;
            if (bottomTint.HasValue) fx.BottomTint = bottomTint.Value;
            // 同步基类 Outline 属性，供运行时工具与视觉审计精确读取真实描边色与宽度（ModifyMesh 不调用 base，绝无双描边）
            fx.effectColor = outlineColor;
            fx.effectDistance = new Vector2(radius, -radius);
            fx.enabled = true;
            return fx;
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;

            SrcVerts.Clear();
            vh.GetUIVertexStream(SrcVerts);
            int srcCount = SrcVerts.Count;
            if (srcCount == 0) return;

            // uGUI 单网格顶点上限 65000，按字符数动态选用 12 向或 8 向保稳零溢出
            Vector2[] dirs = srcCount <= 600 ? Dir12 : Dir8;
            int needed = srcCount * (dirs.Length + (BottomLipOffset > 0.05f ? 1 : 0) + (EnableShadow ? 1 : 0) + 1);
            if (needed > 62000) return;

            OutVerts.Clear();
            if (OutVerts.Capacity < needed) OutVerts.Capacity = needed;

            // 1. 底部轻投影
            if (EnableShadow && ShadowColor.a > 0.01f)
            {
                AppendOffsetPass(SrcVerts, srcCount, ShadowOffset.x, ShadowOffset.y, ShadowColor);
            }

            // 2. 紧贴 3D 立体底沿（BottomLip，令文字扎实坐落按钮表面）
            if (BottomLipOffset > 0.05f && OutlineColor.a > 0.01f)
            {
                AppendOffsetPass(SrcVerts, srcCount, 0f, -(OutlineRadius + BottomLipOffset), OutlineColor);
            }

            // 3. 12 向（或 8 向）圆周顺滑描边
            if (OutlineRadius > 0.05f && OutlineColor.a > 0.01f)
            {
                for (int d = 0; d < dirs.Length; d++)
                {
                    AppendOffsetPass(SrcVerts, srcCount, dirs[d].x * OutlineRadius, dirs[d].y * OutlineRadius, OutlineColor);
                }
            }

            // 4. 主字面（逐字符局部垂直高光渐变）
            if (EnableVerticalGradient)
            {
                // 每 6 个顶点构成 1 个字符 Quad（TL, TR, BR / BR, BL, TL）
                for (int i = 0; i < srcCount; i += 6)
                {
                    int end = Mathf.Min(i + 6, srcCount);
                    float minY = float.MaxValue, maxY = float.MinValue;
                    for (int k = i; k < end; k++)
                    {
                        float py = SrcVerts[k].position.y;
                        if (py < minY) minY = py;
                        if (py > maxY) maxY = py;
                    }
                    float span = Mathf.Max(0.001f, maxY - minY);
                    for (int k = i; k < end; k++)
                    {
                        var v = SrcVerts[k];
                        float t = Mathf.Clamp01((v.position.y - minY) / span);
                        Color gCol = Color.Lerp(BottomTint, TopTint, t);
                        Color baseCol = v.color;
                        v.color = new Color(baseCol.r * gCol.r, baseCol.g * gCol.g, baseCol.b * gCol.b, baseCol.a);
                        OutVerts.Add(v);
                    }
                }
            }
            else
            {
                for (int i = 0; i < srcCount; i++) OutVerts.Add(SrcVerts[i]);
            }

            vh.Clear();
            vh.AddUIVertexTriangleStream(OutVerts);
        }

        static void AppendOffsetPass(List<UIVertex> src, int count, float dx, float dy, Color col)
        {
            for (int i = 0; i < count; i++)
            {
                var v = src[i];
                var p = v.position;
                p.x += dx;
                p.y += dy;
                v.position = p;
                Color32 baseC = v.color;
                Color c = col;
                c.a *= (baseC.a / 255f);
                v.color = c;
                OutVerts.Add(v);
            }
        }
    }
}
