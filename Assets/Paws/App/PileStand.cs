using UnityEngine;
using Paws.Shared;
using Paws.World;

namespace Paws.App
{
    /// <summary>
    /// 打出的牌放在哪里：桌上一个斜着立起来的木架子，摆在本人右前方，牌放大、正面朝着本人，一眼看清最上面是哪张。
    /// 每个人的电脑上都只摆给自己看的这一份，所以不管坐哪个座位都看得一样清楚。
    /// </summary>
    public static class PileStand
    {
        // ---- 可调 ----
        /// <summary>架子在本人面前的哪里（座位坐标，米：右、前），牌放大几倍，板子朝后躺多少度（0 是竖直）。</summary>
        public const float Right = .350f, Ahead = .665f, Size = 1.9f, Lean = 44f;
        /// <summary>牌架比牌大出一圈多少，木板多厚，下面托牌的木条多深。</summary>
        const float Rim = .014f, Thick = .010f, Ledge = .026f;

        public static Transform Create(ITableView table, int seat)
        {
            float w = SeatMetrics.CardWidth * Size + Rim * 2, h = SeatMetrics.CardHeight * Size + Rim * 2, rise = h / 2 * Mathf.Cos(Lean * Mathf.Deg2Rad); var chair = table.SeatRoot(seat); var at = new Vector3(Right, SeatMetrics.TableTop + .012f + rise, Ahead); var look = SeatMetrics.Eye - at; look.y = 0;
            // 牌面朝着本人的眼睛转过来，再往后躺
            var turn = Quaternion.LookRotation(-look.normalized, Vector3.up); var up = turn * (Quaternion.Euler(Lean, 0, 0) * Vector3.up); var face = turn * (Quaternion.Euler(Lean, 0, 0) * Vector3.back);
            var pile = table.PlayPile; pile.SetPositionAndRotation(chair.TransformPoint(at), chair.rotation * Quaternion.LookRotation(up, face)); pile.localScale = Vector3.one * Size;

            // 架子自己的坐标和牌一样：Y 是牌面朝的方向，Z 是牌的上边
            var root = Prim.Node("PileStand", table.Root); root.SetPositionAndRotation(pile.position, pile.rotation); Material wood = PawsMat.Lit("#5A3324", .3f), dark = PawsMat.Lit("#33202A", .25f), brass = PawsMat.Lit("#C9963F", .5f), felt = PawsMat.Lit("#2C4A41", .05f);
            Shapes.Put("Board", root, Shapes.Block(w, Thick, h, .016f, .003f), wood, new Vector3(0, -Thick - .0022f, 0)); Shapes.Put("Felt", root, Shapes.Block(w - .012f, .0016f, h - .012f, .012f, .0006f), felt, new Vector3(0, -.0020f, 0), shadow: false);
            Shapes.Put("Ledge", root, Shapes.Block(w, Thick, Ledge + Thick, .005f, .002f), wood, new Vector3(0, Ledge / 2 - Thick / 2 - .001f, -h / 2 - .001f), Quaternion.Euler(-90, 0, 0)); Shapes.Put("Trim", root, Shapes.Block(w * .5f, .0016f, .006f, .002f, .0005f), brass, new Vector3(0, Ledge - .0005f, -h / 2 - Thick / 2 - .001f), shadow: false);
            // 后面一条腿撑到桌面
            var top = root.TransformPoint(new Vector3(0, -Thick, h * .30f)); var foot = top; foot.y = table.Root.TransformPoint(new Vector3(0, SeatMetrics.TableTop, 0)).y; foot += Vector3.ProjectOnPlane(top - root.position, Vector3.up) * .35f; for (int i = -1; i <= 1; i += 2) { var off = root.right * (w * .28f * i); Prim.Limb("Leg", root, root.InverseTransformPoint(top + off), root.InverseTransformPoint(foot + off * 1.15f), .0045f, dark); }
            return root;
        }
    }
}
