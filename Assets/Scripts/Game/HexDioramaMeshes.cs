using System.Collections.Generic;
using UnityEngine;

namespace SanGuo.Game
{
    /// <summary>
    /// Style A「瓷玉微缩沙盘」高精度程序化 3D 网格构建器：
    /// 1. 带平滑 45° 釉面倒角与雕纹裙边的 3D 青瓷六边形砖（无锐利塑料直角）；
    /// 2. 带石质护栏的 3D 拱形跨江石桥；
    /// 3. 带 3 齿垛口（crenellations）的 3D 迷你长城石墙 + 拐角翘檐哨塔；
    /// 4. 柔和椭圆 Contact AO 阴影贴图与 2.5D 立面四方体。
    /// </summary>
    public static class HexDioramaMeshes
    {
        /// <summary>构建带柔和圆润釉面倒角与水下基座裙边的尖顶六边形 3D 网格（v1.0.5 紧致拼缝告别黑框笼感）。</summary>
        public static Mesh BuildBeveledHexMesh(float outerRadius = 0.992f, float topHeight = 0.22f, float skirtBottom = -0.45f)
        {
            float innerR = outerRadius * 0.915f;
            float bevelY = topHeight - 0.032f;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();

            Vector3[] innerPts = new Vector3[6];
            Vector3[] outerPts = new Vector3[6];
            for (int i = 0; i < 6; i++)
            {
                // 尖顶六边形顶点在 30°, 90°, 150°, 210°, 270°, 330°
                float ang = (60f * i + 30f) * Mathf.Deg2Rad;
                float cx = Mathf.Cos(ang);
                float sz = Mathf.Sin(ang);
                innerPts[i] = new Vector3(cx * innerR, topHeight, sz * innerR);
                outerPts[i] = new Vector3(cx * outerRadius, bevelY, sz * outerRadius);
            }

            // 1. 顶面中心与 6 扇形（平滑朝上法线，uv.y = 径向距离供 Shader 刻釉面云纹边框）
            int cIdx = verts.Count;
            verts.Add(new Vector3(0f, topHeight, 0f));
            norms.Add(Vector3.up);
            uvs.Add(new Vector2(0.5f, 0f));
            cols.Add(Color.white);

            for (int i = 0; i < 6; i++)
            {
                verts.Add(innerPts[i]);
                norms.Add(Vector3.up);
                uvs.Add(new Vector2(i / 6f, 0.78f));
                cols.Add(Color.white);
            }
            for (int i = 0; i < 6; i++)
            {
                int a = cIdx + 1 + i;
                int b = cIdx + 1 + ((i + 1) % 6);
                tris.Add(cIdx);
                tris.Add(b);
                tris.Add(a);
            }

            // 2. 6 条平滑 45° 陶瓷釉面倒角斜面
            for (int i = 0; i < 6; i++)
            {
                int next = (i + 1) % 6;
                Vector3 p0 = innerPts[i];
                Vector3 p1 = innerPts[next];
                Vector3 p2 = outerPts[next];
                Vector3 p3 = outerPts[i];
                Vector3 n = Vector3.Cross(p1 - p0, p3 - p0).normalized;
                if (n.y < 0f) n = -n;

                int idx = verts.Count;
                verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                uvs.Add(new Vector2(0f, 0.78f)); uvs.Add(new Vector2(1f, 0.78f));
                uvs.Add(new Vector2(1f, 0.90f)); uvs.Add(new Vector2(0f, 0.90f));
                cols.Add(Color.white); cols.Add(Color.white); cols.Add(Color.white); cols.Add(Color.white);
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
            }

            // 3. 6 面厚实雕塑裙边（稳稳扎入青瓷江水中）
            for (int i = 0; i < 6; i++)
            {
                int next = (i + 1) % 6;
                Vector3 t0 = outerPts[i];
                Vector3 t1 = outerPts[next];
                Vector3 b1 = new Vector3(t1.x, skirtBottom, t1.z);
                Vector3 b0 = new Vector3(t0.x, skirtBottom, t0.z);
                Vector3 n = Vector3.Cross(t1 - t0, b0 - t0).normalized;
                if (Vector3.Dot(n, (t0 + t1) * 0.5f) < 0f) n = -n;

                int idx = verts.Count;
                verts.Add(t0); verts.Add(t1); verts.Add(b1); verts.Add(b0);
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                uvs.Add(new Vector2(0f, 0.90f)); uvs.Add(new Vector2(1f, 0.90f));
                uvs.Add(new Vector2(1f, 1.00f)); uvs.Add(new Vector2(0f, 1.00f));
                var sideCol = new Color(0.86f, 0.87f, 0.88f, 1f);
                cols.Add(sideCol); cols.Add(sideCol); cols.Add(sideCol); cols.Add(sideCol);
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
            }

            var mesh = new Mesh { name = "BeveledCeladonHex" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>构建带石质护栏与微拱桥面的跨江石桥 3D 网格（对齐 style_A_battle.png 双石桥）。</summary>
        public static Mesh BuildStoneBridgeMesh()
        {
            var b = new MeshBuilder();
            // 桥面微拱三段石板
            b.AddBox(new Vector3(0f, 0.14f, -0.58f), new Vector3(1.16f, 0.24f, 0.62f), new Color(0.84f, 0.84f, 0.81f, 1f));
            b.AddBox(new Vector3(0f, 0.22f,  0.00f), new Vector3(1.18f, 0.28f, 0.66f), new Color(0.88f, 0.88f, 0.85f, 1f));
            b.AddBox(new Vector3(0f, 0.14f,  0.58f), new Vector3(1.16f, 0.24f, 0.62f), new Color(0.84f, 0.84f, 0.81f, 1f));
            // 两侧石桥墩入水
            b.AddBox(new Vector3(-0.48f, -0.18f, -0.45f), new Vector3(0.24f, 0.60f, 0.28f), new Color(0.68f, 0.69f, 0.67f, 1f));
            b.AddBox(new Vector3( 0.48f, -0.18f, -0.45f), new Vector3(0.24f, 0.60f, 0.28f), new Color(0.68f, 0.69f, 0.67f, 1f));
            b.AddBox(new Vector3(-0.48f, -0.18f,  0.45f), new Vector3(0.24f, 0.60f, 0.28f), new Color(0.68f, 0.69f, 0.67f, 1f));
            b.AddBox(new Vector3( 0.48f, -0.18f,  0.45f), new Vector3(0.24f, 0.60f, 0.28f), new Color(0.68f, 0.69f, 0.67f, 1f));
            // 左右石栏杆 + 4 根望柱
            var railCol = new Color(0.92f, 0.91f, 0.87f, 1f);
            b.AddBox(new Vector3(-0.54f, 0.38f, 0f), new Vector3(0.11f, 0.22f, 1.72f), railCol);
            b.AddBox(new Vector3( 0.54f, 0.38f, 0f), new Vector3(0.11f, 0.22f, 1.72f), railCol);
            for (int sz = -1; sz <= 1; sz++)
            {
                b.AddBox(new Vector3(-0.54f, 0.47f, sz * 0.72f), new Vector3(0.17f, 0.28f, 0.17f), railCol);
                b.AddBox(new Vector3( 0.54f, 0.47f, sz * 0.72f), new Vector3(0.17f, 0.28f, 0.17f), railCol);
            }
            return b.Build("CarvedStoneBridge");
        }

        /// <summary>构建精巧低矮、立体感强的 3D 迷你长城石墙（贴合《占城大师》矮垛比例，完整衬托建筑绝不拦腰遮挡）。</summary>
        public static Mesh BuildGreatWallSegmentMesh(float length = 1.03f)
        {
            var b = new MeshBuilder();
            var body = new Color(0.86f, 0.85f, 0.81f, 1f);
            var cap  = new Color(0.94f, 0.93f, 0.89f, 1f);
            // 紧凑墙基 + 低矮精雕墙体（总高仅 0.35，让城内建筑主体 100% 挺拔清晰）
            b.AddBox(new Vector3(0f, 0.055f, 0f), new Vector3(length, 0.11f, 0.23f), new Color(0.76f, 0.75f, 0.72f, 1f));
            b.AddBox(new Vector3(0f, 0.185f, 0f), new Vector3(length, 0.19f, 0.18f), body);
            // 顶部 3 齿精雕微缩垛口
            for (int k = -1; k <= 1; k++)
                b.AddBox(new Vector3(k * (length * 0.31f), 0.315f, 0f), new Vector3(length * 0.22f, 0.085f, 0.19f), cap);
            // 端点小石柱
            b.AddBox(new Vector3(-length * 0.485f, 0.19f, 0f), new Vector3(0.22f, 0.36f, 0.22f), cap);
            b.AddBox(new Vector3( length * 0.485f, 0.19f, 0f), new Vector3(0.22f, 0.36f, 0.22f), cap);
            return b.Build("MiniatureGreatWall");
        }

        /// <summary>构建 120° 城墙拐角精巧石砌矮角楼（填合六边形拐角并避免遮挡前方建筑与兵团）。</summary>
        public static Mesh BuildWallCornerTurretMesh()
        {
            var b = new MeshBuilder();
            var baseCol = new Color(0.78f, 0.77f, 0.74f, 1f);
            var bodyCol = new Color(0.90f, 0.89f, 0.85f, 1f);
            var capCol  = new Color(0.95f, 0.94f, 0.90f, 1f);
            // 紧凑方柱基座 + 中身 + 顶冠（总高 0.43）
            b.AddBox(new Vector3(0f, 0.09f, 0f), new Vector3(0.26f, 0.18f, 0.26f), baseCol);
            b.AddBox(new Vector3(0f, 0.24f, 0f), new Vector3(0.22f, 0.18f, 0.22f), bodyCol);
            b.AddBox(new Vector3(0f, 0.355f, 0f), new Vector3(0.27f, 0.065f, 0.27f), capCol);
            // 4 个微缩垛齿
            b.AddBox(new Vector3(-0.085f, 0.41f, -0.085f), new Vector3(0.07f, 0.065f, 0.07f), capCol);
            b.AddBox(new Vector3( 0.085f, 0.41f, -0.085f), new Vector3(0.07f, 0.065f, 0.07f), capCol);
            b.AddBox(new Vector3(-0.085f, 0.41f,  0.085f), new Vector3(0.07f, 0.065f, 0.07f), capCol);
            b.AddBox(new Vector3( 0.085f, 0.41f,  0.085f), new Vector3(0.07f, 0.065f, 0.07f), capCol);
            return b.Build("WallCornerTurret");
        }

        /// <summary>构建建筑底座 3D 六边形石砌庭院台基（直接咬合在六边形地砖顶面 y=0，彻底根治「建筑悬浮不粘地」感！）。</summary>
        public static Mesh BuildHexPlinthMesh(float outerRadius = 0.80f, float height = 0.075f)
        {
            float innerR = outerRadius * 0.89f;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();

            Vector3[] topPts = new Vector3[6];
            Vector3[] botPts = new Vector3[6];
            for (int i = 0; i < 6; i++)
            {
                float ang = (60f * i + 30f) * Mathf.Deg2Rad;
                float cx = Mathf.Cos(ang);
                float sz = Mathf.Sin(ang);
                topPts[i] = new Vector3(cx * innerR, height, sz * innerR);
                botPts[i] = new Vector3(cx * outerRadius, 0f, sz * outerRadius);
            }

            // 顶面石砌地坪
            int cIdx = verts.Count;
            verts.Add(new Vector3(0f, height, 0f));
            norms.Add(Vector3.up);
            cols.Add(new Color(0.95f, 0.94f, 0.90f, 1f));
            for (int i = 0; i < 6; i++)
            {
                verts.Add(topPts[i]);
                norms.Add(Vector3.up);
                cols.Add(new Color(0.88f, 0.87f, 0.84f, 1f));
            }
            for (int i = 0; i < 6; i++)
            {
                tris.Add(cIdx);
                tris.Add(cIdx + 1 + ((i + 1) % 6));
                tris.Add(cIdx + 1 + i);
            }

            // 6 面斜面石台裙边（直接锚定地砖零缝隙！）
            for (int i = 0; i < 6; i++)
            {
                int next = (i + 1) % 6;
                Vector3 p0 = topPts[i], p1 = topPts[next], p2 = botPts[next], p3 = botPts[i];
                Vector3 n = Vector3.Cross(p1 - p0, p3 - p0).normalized;
                if (n.y < 0f) n = -n;
                int idx = verts.Count;
                verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                var topC = new Color(0.86f, 0.84f, 0.80f, 1f);
                var botC = new Color(0.42f, 0.41f, 0.40f, 1f);
                cols.Add(topC); cols.Add(topC); cols.Add(botC); cols.Add(botC);
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
            }

            var mesh = new Mesh { name = "GroundedHexPlinth" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>构建 2★ / 3★ 升阶建筑侧翼 3D 鎏金战旗杆（一眼区分建筑星级，零 2D 悬浮贴纸感！）。</summary>
        public static Mesh BuildUpgradeBannerMesh()
        {
            var b = new MeshBuilder();
            var pole = new Color(0.76f, 0.58f, 0.24f, 1f);
            var gold = new Color(1.00f, 0.86f, 0.28f, 1f);
            var flag = new Color(0.96f, 0.28f, 0.18f, 1f);
            // 底座与旗杆
            b.AddBox(new Vector3(0f, 0.04f, 0f), new Vector3(0.14f, 0.08f, 0.14f), pole);
            b.AddBox(new Vector3(0f, 0.36f, 0f), new Vector3(0.055f, 0.62f, 0.055f), pole);
            // 顶部鎏金枪尖
            b.AddBox(new Vector3(0f, 0.71f, 0f), new Vector3(0.10f, 0.11f, 0.10f), gold);
            // 飘扬赤金军旗面
            b.AddBox(new Vector3(0.14f, 0.50f, 0f), new Vector3(0.24f, 0.26f, 0.045f), flag);
            b.AddBox(new Vector3(0.14f, 0.63f, 0f), new Vector3(0.26f, 0.05f, 0.055f), gold);
            return b.Build("UpgradeWarBanner");
        }

        /// <summary>构建带垂直锚点（底部居中 y=0）的 2.5D 立面精灵网格，确保所有手办与建筑脚底零悬浮。</summary>
        public static Mesh BuildBottomAnchoredQuad(float width = 1f, float height = 1f)
        {
            var m = new Mesh { name = "DioramaQuad" };
            float hw = width * 0.5f;
            m.vertices = new[]
            {
                new Vector3(-hw, 0f, 0f),
                new Vector3( hw, 0f, 0f),
                new Vector3( hw, height, 0f),
                new Vector3(-hw, height, 0f),
            };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.normals = new[] { -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        /// <summary>生成柔和径向高斯 Contact AO 接地阴影贴图（零悬浮塑料感）。</summary>
        public static Texture2D BuildSoftShadowTexture(int size = 64)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r2 = nx * nx + ny * ny;
                    // 扎实凝实的接地 Contact AO 阴影（边缘柔和、中心紧实，令建筑与令牌真正“粘在地上”！）
                    float a = Mathf.Clamp01(Mathf.Exp(-r2 * 3.1f) - 0.025f) * 0.72f;
                    px[y * size + x] = new Color(0.06f, 0.10f, 0.10f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>生成暖金纸灯笼柔和径向光晕贴图（挂在长城垛口，1:1 复刻 style_A_battle.png 暖灯笼）。</summary>
        public static Texture2D BuildLanternGlowTexture(int size = 64)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float core = Mathf.Clamp01(1f - r * 2.2f);
                    float halo = Mathf.Exp(-r * r * 4.5f) * 0.72f;
                    float a = Mathf.Clamp01(core + halo);
                    Color c = Color.Lerp(new Color(1.0f, 0.66f, 0.18f, a), new Color(1.0f, 0.96f, 0.76f, a), core);
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        sealed class MeshBuilder
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Vector3> _n = new List<Vector3>();
            readonly List<Color> _c = new List<Color>();
            readonly List<int> _t = new List<int>();

            public void AddBox(Vector3 center, Vector3 size, Color col)
            {
                Vector3 h = size * 0.5f;
                // +Y, -Y, +X, -X, +Z, -Z
                AddFace(center, new Vector3(-h.x,  h.y, -h.z), new Vector3(-h.x,  h.y,  h.z), new Vector3( h.x,  h.y,  h.z), new Vector3( h.x,  h.y, -h.z), Vector3.up, col);
                AddFace(center, new Vector3(-h.x, -h.y,  h.z), new Vector3(-h.x, -h.y, -h.z), new Vector3( h.x, -h.y, -h.z), new Vector3( h.x, -h.y,  h.z), Vector3.down, col);
                AddFace(center, new Vector3( h.x, -h.y, -h.z), new Vector3( h.x,  h.y, -h.z), new Vector3( h.x,  h.y,  h.z), new Vector3( h.x, -h.y,  h.z), Vector3.right, col);
                AddFace(center, new Vector3(-h.x, -h.y,  h.z), new Vector3(-h.x,  h.y,  h.z), new Vector3(-h.x,  h.y, -h.z), new Vector3(-h.x, -h.y, -h.z), Vector3.left, col);
                AddFace(center, new Vector3(-h.x, -h.y,  h.z), new Vector3( h.x, -h.y,  h.z), new Vector3( h.x,  h.y,  h.z), new Vector3(-h.x,  h.y,  h.z), Vector3.forward, col);
                AddFace(center, new Vector3( h.x, -h.y, -h.z), new Vector3(-h.x, -h.y, -h.z), new Vector3(-h.x,  h.y, -h.z), new Vector3( h.x,  h.y, -h.z), Vector3.back, col);
            }

            void AddFace(Vector3 c, Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 n, Color col)
            {
                int i = _v.Count;
                _v.Add(c + a); _v.Add(c + b); _v.Add(c + d); _v.Add(c + e);
                _n.Add(n); _n.Add(n); _n.Add(n); _n.Add(n);
                _c.Add(col); _c.Add(col); _c.Add(col); _c.Add(col);
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
                _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(_v);
                m.SetNormals(_n);
                m.SetColors(_c);
                m.SetTriangles(_t, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
