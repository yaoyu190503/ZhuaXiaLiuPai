using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Paws.Core
{
    /// <summary>插进来的小游戏都有哪些。名字以 Paws.Games. 开头的程序集里，凡是 PartyRules 的子类都算，不用登记。</summary>
    public static class PartyGames
    {
        static List<PartyRules> every; static IReadOnlyList<PartyRules> shown; static bool samples;
        /// <summary>找的时候不对劲的地方，启动时报出来。</summary>
        public static readonly List<string> Problems = new List<string>();
        /// <summary>样品也算进来。自动检查和截图时打开，平时玩家看不到。</summary>
        public static bool Samples { get => samples; set { if (samples == value) return; samples = value; shown = null; } }

        /// <summary>能玩的，按编号排好：每台电脑上的先后都一样。</summary>
        public static IReadOnlyList<PartyRules> All { get { if (shown == null) shown = Every.Where(g => samples || !g.Sample).ToArray(); return shown; } }
        /// <summary>连样品一起，检查用。</summary>
        public static IReadOnlyList<PartyRules> Every { get { if (every == null) Load(); return every; } }
        /// <summary>没有这个小游戏就是 null。</summary>
        public static PartyRules Find(string id) => All.FirstOrDefault(g => g.Id == id);
        /// <summary>插了哪些、各是第几版，压成一个数。两台电脑对不上就不能一起玩。</summary>
        public static int Stamp { get { uint h = 2166136261; foreach (char c in string.Join(",", All.Select(g => g.Id + ":" + g.Version))) h = (h ^ c) * 16777619; return (int)h; } }

        static void Load()
        {
            every = new List<PartyRules>(); Problems.Clear(); foreach (var g in Scan<PartyRules>().OrderBy(g => g.Id, StringComparer.Ordinal))
            {
                string bad = g.Id == null || !Regex.IsMatch(g.Id, "^[a-z][a-z0-9]{1,15}$") ? "编号只能是小写字母和数字" : g.Id == GameCatalog.Paws || g.Id == GameCatalog.Blackjack ? "这个编号已经有人用了" : every.Any(x => x.Id == g.Id) ? "编号重复" : g.Min < 1 || g.Max < g.Min || g.Max > RoomState.MaxPlayers ? "人数不对" : null;
                if (bad != null) { Problems.Add(g.GetType().FullName + "（" + g.Id + "）：" + bad); continue; } every.Add(g); Lang.Add(g.Words);
            }
        }

        /// <summary>小游戏的程序集里，T 的每个子类各造一个。画面那一半也用它找。</summary>
        public static List<T> Scan<T>() where T : class
        {
            var l = new List<T>(); foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                string n = a.GetName().Name; if (!n.StartsWith("Paws.Games.") || n.EndsWith(".Tests") || n.EndsWith(".Editor")) continue;
                foreach (var t in a.GetTypes()) if (typeof(T).IsAssignableFrom(t) && !t.IsAbstract) try { l.Add((T)Activator.CreateInstance(t)); } catch (Exception e) { Problems.Add(t.FullName + "：" + (e.InnerException ?? e).Message); }
            }
            return l;
        }
    }
}
