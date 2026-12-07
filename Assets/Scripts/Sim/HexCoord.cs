using System;

namespace SanGuo.Sim
{
    /// <summary>
    /// 尖顶六边形轴坐标 (Pointy-Top Axial Coordinates: q, r)。
    /// 世界坐标映射到 XZ 平面（玩家在 -Z 下方，敌军在 +Z 上方），严格对齐 Style A 俯视微缩沙盘布局。
    /// </summary>
    public readonly struct HexCoord : IEquatable<HexCoord>
    {
        public readonly int Q;
        public readonly int R;

        public const float Sqrt3 = 1.7320508075688772f;
        public const float HexRadius = 1.0f;

        // 6 个相邻方向（逆时针，从右 E 开始）
        public static readonly HexCoord[] Dirs =
        {
            new HexCoord( 1,  0), // 0: E
            new HexCoord( 0,  1), // 1: NE
            new HexCoord(-1,  1), // 2: NW
            new HexCoord(-1,  0), // 3: W
            new HexCoord( 0, -1), // 4: SW
            new HexCoord( 1, -1), // 5: SE
        };

        public HexCoord(int q, int r)
        {
            Q = q;
            R = r;
        }

        public HexCoord Neighbor(int dir)
        {
            var d = Dirs[((dir % 6) + 6) % 6];
            return new HexCoord(Q + d.Q, R + d.R);
        }

        public int DistanceTo(HexCoord other)
        {
            int dq = Q - other.Q;
            int dr = R - other.R;
            int ds = (-Q - R) - (-other.Q - other.R);
            return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(ds)) / 2;
        }

        /// <summary>轴坐标转 3D XZ 平面坐标（单位：HexRadius）。</summary>
        public void ToWorldXZ(out float x, out float z, float radius = HexRadius)
        {
            x = radius * Sqrt3 * (Q + R * 0.5f);
            z = radius * 1.5f * R;
        }

        /// <summary>3D XZ 平面坐标反算最近的六边形轴坐标。</summary>
        public static HexCoord FromWorldXZ(float x, float z, float radius = HexRadius)
        {
            float qf = (Sqrt3 / 3f * x - 1f / 3f * z) / radius;
            float rf = (2f / 3f * z) / radius;
            return CubeRound(qf, rf);
        }

        static HexCoord CubeRound(float qf, float rf)
        {
            float sf = -qf - rf;
            int rq = (int)Math.Round(qf);
            int rr = (int)Math.Round(rf);
            int rs = (int)Math.Round(sf);

            float dq = Math.Abs(rq - qf);
            float dr = Math.Abs(rr - rf);
            float ds = Math.Abs(rs - sf);

            if (dq > dr && dq > ds) rq = -rr - rs;
            else if (dr > ds) rr = -rq - rs;
            return new HexCoord(rq, rr);
        }

        /// <summary>
        /// 沿边 dir 的中点与方向角（弧度），用于自动合围 3D 迷你长城城墙拼接。
        /// 尖顶六边形第 k 条边朝向 Neighbor(k)，中点恰为两格中心连线中点。
        /// </summary>
        public static void EdgeTransform(HexCoord cell, int dir, out float mx, out float mz, out float angleRad, float radius = HexRadius)
        {
            cell.ToWorldXZ(out float ax, out float az, radius);
            cell.Neighbor(dir).ToWorldXZ(out float bx, out float bz, radius);
            mx = (ax + bx) * 0.5f;
            mz = (az + bz) * 0.5f;
            // 城墙沿切线方向延伸（垂直于中心连线）
            float nx = bx - ax;
            float nz = bz - az;
            angleRad = (float)Math.Atan2(-nx, nz);
        }

        public bool Equals(HexCoord other) => Q == other.Q && R == other.R;
        public override bool Equals(object obj) => obj is HexCoord other && Equals(other);
        public override int GetHashCode() => unchecked((Q * 397) ^ R);
        public static bool operator ==(HexCoord a, HexCoord b) => a.Q == b.Q && a.R == b.R;
        public static bool operator !=(HexCoord a, HexCoord b) => !a.Equals(b);
        public override string ToString() => $"({Q},{R})";
    }
}
