using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Paws.Core
{
    /// <summary>
    /// 房间的一扇门：从哪个网络进来。同一个 Wi-Fi 是一扇，虚拟局域网又是一扇，各有各的房间码。
    /// 没有服务器帮忙找人，所以房间码里直接写着房主电脑的地址，6 位正好放得下。
    /// </summary>
    public sealed class RoomDoor
    {
        /// <summary>true：虚拟局域网，不在一起的朋友走这扇。</summary>
        public bool Far; public string Code = "", Address = "";
        public string Label => Far ? Lang.T("不在一起") : Lang.T("同一个 Wi-Fi");

        // ================= 地址和房间码互换 =================
        /// <summary>端口从这里数起，被占了就用下一个，一共 8 个。</summary>
        public const int BasePort = 47620, Ports = 8;
        const uint Mask = (1u << 30) - 1, M1 = 0x2545F491, M2 = 0x1B873593, Salt = 0x15A4E35;

        // 打散：地址只差一点，房间码也完全不一样，好分辨、不容易抄错。每一步都能倒着算回来
        static uint Mix(uint v) { v ^= Salt; v = v * M1 & Mask; v ^= v >> 15; v = v * M2 & Mask; return v ^ v >> 15; }
        static uint Unmix(uint v) { v ^= v >> 15; v = v * Inverse(M2) & Mask; v ^= v >> 15; v = v * Inverse(M1) & Mask; return v ^ Salt; }
        static uint Inverse(uint a) { uint x = a; for (int i = 0; i < 5; i++) x *= 2 - a * x; return x; }

        /// <summary>写成 6 位房间码。只认家里和虚拟局域网常用的地址段，别的返回 null，要直接告诉朋友地址。</summary>
        public static string Encode(IPAddress ip, int port)
        {
            int p = port - BasePort; if (ip == null || ip.AddressFamily != AddressFamily.InterNetwork || p < 0 || p >= Ports) return null; var b = ip.GetAddressBytes(); int kind; uint low = (uint)(b[1] << 16 | b[2] << 8 | b[3]);
            if (b[0] == 192 && b[1] == 168) { kind = 0; low &= 0xFFFF; }
            else if (b[0] == 10) kind = 1; else if (b[0] == 172 && b[1] >= 16 && b[1] < 32) { kind = 2; low &= 0xFFFFF; }
            else if (b[0] == 100 && b[1] >= 64 && b[1] < 128) { kind = 3; low &= 0x3FFFFF; }
            else if (b[0] == 26) kind = 4; else if (b[0] == 25) kind = 5; else if (b[0] == 169 && b[1] == 254) { kind = 6; low &= 0xFFFF; } else if (b[0] == 127) kind = 7; else return null;
            uint v = Mix((uint)kind << 27 | low << 3 | (uint)p); var s = new char[RoomCode.Length]; for (int i = s.Length - 1; i >= 0; i--) { s[i] = RoomCode.Alphabet[(int)(v & 31)]; v >>= 5; } return new string(s);
        }
        /// <summary>把房间码变回地址。抄错一位，多半会变成不存在的地址段，当场就认得出来。</summary>
        public static bool Decode(string code, out IPAddress ip, out int port)
        {
            ip = null; port = 0; if (RoomCode.Check(code) != RoomError.None) return false; uint v = 0; foreach (char c in code) v = v << 5 | (uint)RoomCode.Alphabet.IndexOf(c); v = Unmix(v);
            int kind = (int)(v >> 27); uint low = v >> 3 & 0xFFFFFF; port = BasePort + (int)(v & 7); byte a = (byte)(low >> 16), b = (byte)(low >> 8), c2 = (byte)low; byte first;
            switch (kind)
            {
                case 0: if (a != 0) return false; first = 192; a = 168; break; case 1: first = 10; break;
                case 2: if (a >> 4 != 0) return false; first = 172; a += 16; break; case 3: if (a >> 6 != 0) return false; first = 100; a += 64; break;
                case 4: first = 26; break; case 5: first = 25; break; case 6: if (a != 0) return false; first = 169; a = 254; break; default: if (low == 0) return false; first = 127; break;
            }
            ip = new IPAddress(new[] { first, a, b, c2 }); return true;
        }

        /// <summary>直接输地址也行，例如 26.12.34.56 或 192.168.1.5:47621。全角的点和冒号也认。</summary>
        public static bool Parse(string raw, out IPAddress ip, out int port)
        {
            ip = null; port = BasePort; raw = (raw ?? "").Trim().Replace('。', '.').Replace('．', '.').Replace('：', ':'); int colon = raw.IndexOf(':'); if (colon >= 0) { if (!int.TryParse(raw.Substring(colon + 1), out port) || port < 1 || port > 65535) return false; raw = raw.Substring(0, colon); }
            var part = raw.Split('.'); if (part.Length != 4 || part.Any(x => x.Length == 0 || x.Length > 3 || !x.All(ch => ch >= '0' && ch <= '9') || int.Parse(x) > 255)) return false; ip = new IPAddress(part.Select(x => (byte)int.Parse(x)).ToArray()); return true;
        }

        // ================= 这台电脑有哪些门 =================
        static readonly string[] far = { "radmin", "zerotier", "tailscale", "hamachi", "easytier", "softether", "n2n", "蒲公英", "oray" }, skip = { "virtualbox", "vmware", "hyper-v", "vethernet", "wsl", "docker", "bluetooth", "蓝牙", "loopback", "vpn", "wireguard", "wintun", "tap-", "tunnel", "quickfox", "clash" };

        /// <summary>一块网卡算哪扇门：0 不算，1 同一个 Wi-Fi，2 虚拟局域网。hasGateway 是有没有连着路由器。</summary>
        public static int Judge(string name, IPAddress ip, bool hasGateway)
        {
            if (ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip)) return 0; name = (name ?? "").ToLowerInvariant(); var b = ip.GetAddressBytes(); if (b[0] == 169 && b[1] == 254) return 0;
            if (far.Any(name.Contains) || b[0] == 26 || b[0] == 25 || (b[0] == 100 && b[1] >= 64 && b[1] < 128)) return 2;
            if (skip.Any(name.Contains)) return 0; return hasGateway || (b[0] == 192 && b[1] == 168 && b[2] == 137) ? 1 : 0;   // 192.168.137 是这台电脑自己开的热点
        }

        public static List<RoomDoor> Here(int port)
        {
            var doors = new List<RoomDoor>();
            try
            {
                foreach (var card in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (card.OperationalStatus != OperationalStatus.Up || card.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue; var p = card.GetIPProperties(); bool gate = p.GatewayAddresses.Any(g => g.Address != null && g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));
                    foreach (var u in p.UnicastAddresses) { int kind = Judge(card.Name + " " + card.Description, u.Address, gate); if (kind == 0) continue; string code = Encode(u.Address, port); doors.Add(new RoomDoor { Far = kind == 2, Address = u.Address + (port == BasePort ? "" : ":" + port), Code = code ?? "" }); }
                }
            }
            catch (Exception) { }   // 读不到网卡就当没有，朋友还可以直接输地址
            return doors.OrderBy(d => d.Far).GroupBy(d => d.Address).Select(g => g.First()).Take(3).ToList();
        }
    }
}
