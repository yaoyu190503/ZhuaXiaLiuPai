using System;
using System.Collections.Generic;
using System.Text;

namespace Paws.Core
{
    /// <summary>收到的数据不对：太短、太长、超出范围。对方的版本不一样，或者不是我们的游戏。</summary>
    public sealed class WireException : Exception { public WireException(string why) : base(why) { } }

    /// <summary>把要发的东西一样一样写成字节。</summary>
    public sealed class WireWriter
    {
        byte[] data = new byte[128];
        public int Count { get; private set; }
        public byte[] Data => data;
        public WireWriter Clear() { Count = 0; return this; }
        void Room(int n) { if (Count + n > data.Length) Array.Resize(ref data, Math.Max(data.Length * 2, Count + n)); }
        public WireWriter Byte(int v) { Room(1); data[Count++] = (byte)v; return this; }
        /// <summary>-1 到 254 的小数目，座位号用它。</summary>
        public WireWriter Seat(int v) => Byte(v + 1);
        public WireWriter Bool(bool v) => Byte(v ? 1 : 0);
        public WireWriter Short(int v) { Room(2); data[Count++] = (byte)v; data[Count++] = (byte)(v >> 8); return this; }
        public WireWriter Int(int v) { Short(v); return Short(v >> 16); }
        public WireWriter Long(long v) { Int((int)v); return Int((int)(v >> 32)); }
        public WireWriter Float(float v) => Int(BitConverter.ToInt32(BitConverter.GetBytes(v), 0));
        public WireWriter Double(double v) => Long(BitConverter.DoubleToInt64Bits(v));
        public WireWriter Text(string s) { var b = Encoding.UTF8.GetBytes(s ?? ""); int n = Math.Min(b.Length, 255); Byte(n); return Bytes(b, 0, n); }
        public WireWriter Bytes(byte[] b, int from, int n) { Room(n); Array.Copy(b, from, data, Count, n); Count += n; return this; }
        public byte[] ToArray() { var b = new byte[Count]; Array.Copy(data, b, Count); return b; }
        public bool Same(byte[] other) { if (other == null || other.Length != Count) return false; for (int i = 0; i < Count; i++) if (other[i] != data[i]) return false; return true; }
    }

    /// <summary>按写的顺序读回来。读过头就报 WireException，不会读到别人的内存。</summary>
    public sealed class WireReader
    {
        readonly byte[] data; int at; readonly int end;
        public WireReader(byte[] d, int from, int count) { data = d; at = from; end = from + count; }
        public WireReader(byte[] d) : this(d, 0, d.Length) { }
        public int Left => end - at;
        void Need(int n) { if (n < 0 || at + n > end) throw new WireException("数据不完整"); }
        public int Byte() { Need(1); return data[at++]; }
        public int Seat() => Byte() - 1;
        public bool Bool() => Byte() != 0;
        public int Short() { Need(2); int v = data[at] | data[at + 1] << 8; at += 2; return v; }
        public int Int() { int lo = Short(); return lo | Short() << 16; }
        public long Long() { long lo = (uint)Int(); return lo | (long)Int() << 32; }
        public float Float() { float v = BitConverter.ToSingle(BitConverter.GetBytes(Int()), 0); if (float.IsNaN(v) || float.IsInfinity(v)) throw new WireException("数字不对"); return v; }
        public double Double() { double v = BitConverter.Int64BitsToDouble(Long()); if (double.IsNaN(v) || double.IsInfinity(v)) throw new WireException("数字不对"); return v; }
        public string Text() { int n = Byte(); Need(n); string s = Encoding.UTF8.GetString(data, at, n); at += n; return s; }
        public byte[] Bytes(int n) { Need(n); var b = new byte[n]; Array.Copy(data, at, b, 0, n); at += n; return b; }
        /// <summary>枚举：不在 0 到 most 之间就不认。</summary>
        public int Pick(int most) { int v = Byte(); if (v > most) throw new WireException("没有这个选项：" + v); return v; }
    }

    /// <summary>几样常用东西怎么写成字节。</summary>
    public static class WireThings
    {
        /// <summary>牌面压成一个字节。0 是不告诉你。</summary>
        public static int FaceByte(CardFace f) => (int)f.Kind << 4 | f.Number << 1 | (f.Art == 'B' ? 1 : 0);
        public static CardFace FaceFrom(int b)
        {
            int kind = b >> 4, n = b >> 1 & 7; if (kind > (int)CardKind.Stick || n < 1 || n > 5) throw new WireException("没有这张牌"); return new CardFace((CardKind)kind, n, (b & 1) != 0 ? 'B' : 'A');
        }

        public static WireWriter Look(this WireWriter w, AnimalLook l)
        {
            l = AnimalLook.Clean(l); w.Float(l.Eyes).Float(l.Nose).Float(l.Ears); foreach (string s in new[] { l.Fur, l.Light, l.Cloth, l.Trim, l.Hat, l.Earring, l.Glasses, l.Neck, l.Outfit }) w.Text(s); return w;
        }
        public static AnimalLook Look(this WireReader r)
        {
            var l = new AnimalLook { Eyes = r.Float(), Nose = r.Float(), Ears = r.Float(), Fur = r.Text(), Light = r.Text(), Cloth = r.Text(), Trim = r.Text(), Hat = r.Text(), Earring = r.Text(), Glasses = r.Text(), Neck = r.Text(), Outfit = r.Text() }; return AnimalLook.Clean(l);   // 别人发来的不认识就拉回认识的范围
        }

        public static WireWriter Spot(this WireWriter w, WalkSpot s) { int Cm(float v, float most) => (int)Math.Round(Math.Max(-most, Math.Min(most, v)) * 100); return w.Short(Cm(s.X, 300)).Short(Cm(s.Z, 300)).Short(Cm(WalkSpot.Turn(s.Yaw), 180)).Byte((int)Math.Round(Math.Max(-90, Math.Min(90, s.Pitch))) + 90).Byte(s.Seat).Byte(Math.Max(0, Math.Min(127, (int)Math.Round(s.High * 100))) | (s.Smoke ? 128 : 0)); }
        public static WalkSpot Spot(this WireReader r) { float M() => (short)r.Short() / 100f; float x = M(), z = M(), yaw = M(); float pitch = Math.Min(180, r.Byte()) - 90; int seat = r.Byte(), more = r.Byte(); return new WalkSpot(x, z, yaw, pitch, seat, (more & 127) / 100f, (more & 128) != 0); }

        /// <summary>名字：别人发来的也按自己起名的规矩收拾一遍。</summary>
        public static string Name(this WireReader r) { var c = Nickname.Check(r.Text()); return c.Ok ? c.Name : Nickname.Default; }
        public static string Animal(this WireReader r) => AnimalCatalog.Playable(r.Text());

        public static WireWriter Player(this WireWriter w, SeatPlayer p) => w.Byte(p.Seat).Text(p.Name).Text(p.AnimalId).Byte((p.IsHost ? 1 : 0) | (p.Bot ? 4 : 0)).Short(p.Peer).Look(p.Look).Int(p.Chips).Int(p.Debt);
        public static SeatPlayer Player(this WireReader r)
        {
            var p = new SeatPlayer { Seat = r.Byte(), Name = r.Text(), AnimalId = r.Animal() }; int b = r.Byte(); p.IsHost = (b & 1) != 0; p.Bot = (b & 4) != 0; p.Peer = r.Short(); p.Look = r.Look(); p.Chips = r.Int(); p.Debt = r.Int(); if (p.Seat >= RoomState.MaxPlayers) throw new WireException("没有这个座位"); return p;
        }

        public static WireWriter Ids(this WireWriter w, IReadOnlyList<CardItem> cards, bool faces)
        {
            w.Byte(cards.Count); foreach (var c in cards) { w.Byte(c.Id); if (faces) w.Byte(FaceByte(c.Face) | (c.Stamped ? 128 : 0)); } return w;
        }
    }

    /// <summary>
    /// 客人那台电脑上的牌：编号对应哪一张。别人手里的牌只知道编号，不知道牌面；打出来、或者摸到自己手里，才由房主告诉。
    /// 每一局的编号都重新打乱，从编号猜不出牌面。
    /// </summary>
    public sealed class CardBook
    {
        readonly Dictionary<int, CardItem> cards = new Dictionary<int, CardItem>();
        public CardItem Get(int id) { if (!cards.TryGetValue(id, out var c)) cards[id] = c = new CardItem(id, default); return c; }
        /// <summary>弃牌重洗时编号换过了，以前记住的都不算。</summary>
        public void Forget(int id) => cards.Remove(id);
        public CardItem Learn(int id, int face) { var c = Get(id); if (!c.Known) c.Learn(WireThings.FaceFrom(face)); return c; }
        public void Read(WireReader r, bool faces, List<CardItem> into) { into.Clear(); int n = r.Byte(); for (int i = 0; i < n; i++) { int id = r.Byte(); if (!faces) { into.Add(Get(id)); continue; } int face = r.Byte(); var c = Learn(id, face & 127); c.Stamped = (face & 128) != 0; into.Add(c); } }
    }
}
