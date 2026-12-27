using System;
using System.Collections.Generic;
using System.Linq;

namespace Paws.Core
{
    /// <summary>等大家进来、正在玩、打完了看名次。</summary>
    public enum PartyStage { Wait, Play, Done }

    /// <summary>这一局里一个人的筹码：手边的、推上桌的、从坐下到现在多了多少。Gone 是中途走了。Smoking 是按着 Q，正在抽烟。</summary>
    public struct PartyPurse { public int Peer, Chips, OnTable, Net; public bool Gone, Smoking; }

    /// <summary>发给每个人的一份：外面这一层三个游戏都一样，里面是那个小游戏自己的桌面。</summary>
    public sealed class PartyState
    {
        public PartyStage Stage; public float Left; public readonly List<PartyPurse> Purses = new List<PartyPurse>(); public IPartyTable Table;
        /// <summary>小游戏自己出错了，这一局作废，押的都退了。</summary>
        public bool Broken;
        /// <summary>桌面读不出来时的原因，写日志用。</summary>
        public string Unread;
        public int OnTable(int peer) { foreach (var p in Purses) if (p.Peer == peer) return p.OnTable; return 0; }
        /// <summary>两次消息之间，倒计时自己往下数。</summary>
        public void Pass(float dt) { Left = Math.Max(0, Left - dt); if (Table != null && Stage == PartyStage.Play && Table.Left > 0) Table.Left = Math.Max(0, Table.Left - dt); }

        public static PartyState Read(WireReader r, PartyRules rules)
        {
            var s = new PartyState { Stage = (PartyStage)r.Pick((int)PartyStage.Done), Left = r.Float(), Broken = r.Bool() }; for (int i = r.Pick(RoomState.MaxPlayers); i > 0; i--) s.Purses.Add(new PartyPurse { Peer = r.Short(), Chips = r.Int(), OnTable = r.Int(), Net = r.Int(), Gone = r.Bool(), Smoking = r.Bool() });
            if (!r.Bool()) return s; float left = r.Float(); try { s.Table = rules.Read(r); s.Table.Left = left; } catch (Exception e) { s.Table = null; s.Unread = e.ToString(); } return s;   // 小游戏读错了只是这一桌看不见，不断开整个房间
        }
    }

    /// <summary>
    /// 房主这边管着一局小游戏：等人到齐，替电脑补位想，把筹码记到真的那一份上，打完亮名次。
    /// 小游戏拿到的只是名单的抄本。它要是出错，这一局作废，每个人的筹码退回最后一次对得上的数，大堂不受连累。
    /// </summary>
    public sealed class PartyHost
    {
        // ---- 可调，单位秒 ----
        /// <summary>最多等人多久；名次看多久；出错了的停多久；电脑想多久，最短和最多再加。</summary>
        public const float WaitMost = 20, DoneShow = 12, DoneQuick = 1.5f, BrokenShow = 6, BotLow = .8f, BotMore = 1.1f;
        /// <summary>电脑补位的编号从这里起，和连进来的人不会撞。</summary>
        public const int BotPeer = 1000;
        /// <summary>一份桌面最多多少字节，再大网络那边发不出去。</summary>
        public const int Largest = 12000;

        /// <summary>抽烟：n 是 1 按下了，0 松开了。插口自己管，不会传给小游戏；小游戏的动作编号别用它。</summary>
        public const int Smoke = -81;

        sealed class Mind { public SeatPlayer Who; public float Wait; public int Seen = -1; public bool Wants, Told; }
        readonly List<SeatPlayer> people; readonly Func<int, SeatPlayer> real; readonly List<Mind> minds = new List<Mind>(); readonly HashSet<int> waiting = new HashSet<int>(), gone = new HashSet<int>(), smoking = new HashSet<int>(); readonly Dictionary<int, int> start = new Dictionary<int, int>(), kept = new Dictionary<int, int>(), debts = new Dictionary<int, int>();
        readonly Random rng = new Random(); readonly WireWriter mine = new WireWriter(); readonly HashSet<string> told = new HashSet<string>(); readonly long whole; int seen = -1; IPartyGame game;

        public readonly PartyRules Rules; public PartyStage Stage { get; private set; } public float Left { get; private set; }
        /// <summary>变过几次。变了就要发给大家。</summary>
        public int Changes { get; private set; }
        /// <summary>名次也看完了，可以回大堂。</summary>
        public bool Finished { get; private set; }
        public bool Broken { get; private set; }
        public IPartyGame Game => game;
        public event Action<string, string> Said;
        /// <summary>小游戏写得不对的地方往这里说，给开发的人看。同一局里同样的只说一次。</summary>
        public static Action<string> Log = _ => { };

        /// <summary>players 是这一局的名单；real 按编号找房间里真的那位，找不到就是电脑或者已经走了；auto 说谁由电脑来想，不填就是补位的那些。</summary>
        public PartyHost(PartyRules rules, IEnumerable<SeatPlayer> players, Func<int, SeatPlayer> real, Func<int, int> below = null, Func<SeatPlayer, bool> auto = null)
        {
            Rules = rules; this.real = real; people = players.OrderBy(p => p.Seat).Select(p => p.Clone()).ToList(); auto = auto ?? (p => p.Bot); foreach (var p in people)
            {
                if (p.Bot) { p.Chips = Chips.Start; p.Debt = 0; } start[p.Peer] = kept[p.Peer] = p.Chips; debts[p.Peer] = p.Debt; whole += p.Chips; if (auto(p)) minds.Add(new Mind { Who = p }); else waiting.Add(p.Peer);
            }
            Left = WaitMost; try { game = rules.NewGame(people, below ?? TableDeal.Below); game.Said += (zh, name) => Said?.Invoke(zh, name); } catch (Exception e) { Break(e); return; } Sync(); if (waiting.Count == 0) Begin();
        }
        void Begin() { if (Stage != PartyStage.Wait) return; Stage = PartyStage.Play; Left = 0; Changes++; }
        void End(float show) { Stage = PartyStage.Done; Left = show; Changes++; }

        // ================= 外面叫它 =================
        /// <summary>这个人的画面搭好了。都到齐就开始。</summary>
        public void Arrive(int peer) { if (waiting.Remove(peer) && waiting.Count == 0) Begin(); }
        /// <summary>按住抽、松开收。和牌局没关系：没轮到、看名次的时候也能抽。</summary>
        bool Puff(int peer, int n) { if (Stage == PartyStage.Wait || n < 0 || n > 1 || gone.Contains(peer) || people.All(p => p.Peer != peer) || !(n == 1 ? smoking.Add(peer) : smoking.Remove(peer))) return false; Changes++; return true; }
        public bool Do(int peer, int act, int n) { if (act == Smoke) return Puff(peer, n); if (Stage != PartyStage.Play || gone.Contains(peer)) return false; bool ok; try { ok = game.Do(peer, act, n); } catch (Exception e) { Break(e); return false; } Sync(); return ok; }
        /// <summary>有人走了。要在从房间名单里拿掉他之前叫。</summary>
        public void Leave(int peer)
        {
            if (people.All(p => p.Peer != peer) || gone.Contains(peer)) return; if (Stage != PartyStage.Done) { try { game.Leave(peer); } catch (Exception e) { Break(e); } Sync(); } gone.Add(peer); smoking.Remove(peer); Changes++; Arrive(peer);
        }
        /// <summary>房主提前收桌。已经打完了就是不看名次了，马上回大堂。</summary>
        public void Close() { if (Stage == PartyStage.Done) { Left = 0; return; } try { game.Close(); } catch (Exception e) { Break(e); return; } Sync(); End(0); }
        public void Tick(float dt)
        {
            if (Stage != PartyStage.Play) { if ((Left -= dt) > 0) return; Left = 0; if (Stage == PartyStage.Wait) Begin(); else Finished = true; return; }
            try { game.Tick(dt); Think(dt); } catch (Exception e) { Break(e); return; } Sync(); if (!Broken && game.Over) { int left = people.Sum(p => game.Table.OnTable(p.Peer)); if (left != 0) Break(new InvalidOperationException("打完了桌上还剩着筹码 " + left)); else End(Rules.UsesChips ? DoneShow : DoneQuick); }
        }

        // ================= 电脑补位 =================
        /// <summary>每位电脑只看自己那份桌面。该它动了先想一会儿再动，像个人。</summary>
        void Think(float dt)
        {
            foreach (var m in minds)
            {
                if (gone.Contains(m.Who.Peer)) continue; if (m.Seen != game.Changes) { m.Seen = game.Changes; bool wants = Ask(m) != null; if (wants && !m.Wants) m.Wait = BotLow + (float)rng.NextDouble() * BotMore; m.Wants = wants; }
                if (!m.Wants || (m.Wait -= dt) > 0) continue; var a = Ask(m); m.Wants = false; m.Seen = -1; if (a != null && !game.Do(m.Who.Peer, a.Value.Act, a.Value.N)) Tell("电脑想做的事不合规矩：act " + a.Value.Act + " n " + a.Value.N);
            }
        }
        (int Act, int N)? Ask(Mind m) { game.Table.Write(mine.Clear(), m.Who.Peer); return Rules.Think(Rules.Read(new WireReader(mine.ToArray())), m.Who.Peer); }

        // ================= 筹码 =================
        /// <summary>先对一遍账，对得上才照抄本更新真的那一份。欠账改不了；出现负数，或者总数多了少了，这一局作废。</summary>
        void Sync()
        {
            if (Broken) return; try
            {
                long now = 0; foreach (var p in people)
                {
                    if (p.Debt != debts[p.Peer]) { Tell("改了欠账，不算数"); p.Debt = debts[p.Peer]; } int on = game.Table.OnTable(p.Peer); if (p.Chips < 0 || on < 0) throw new InvalidOperationException("筹码变成负数了：编号 " + p.Peer + " 手里 " + p.Chips + " 桌上 " + on); now += (long)p.Chips + on;
                }
                if (!Rules.WithHouse && now != whole) throw new InvalidOperationException("筹码总数对不上：开始 " + whole + "，现在 " + now); bool moved = game.Changes != seen; seen = game.Changes; foreach (var p in people)
                {
                    int all = p.Chips + game.Table.OnTable(p.Peer); if (all != kept[p.Peer]) { kept[p.Peer] = all; moved = true; } var who = p.Bot || gone.Contains(p.Peer) ? null : real(p.Peer); if (who != null && who.Chips != p.Chips) { who.Chips = p.Chips; moved = true; }
                }
                if (moved) Changes++;
            }
            catch (Exception e) { Break(e); }
        }
        void Tell(string what) { if (told.Add(what.Split('：')[0])) Log("小游戏 " + Rules.Id + "：" + what); }
        /// <summary>小游戏抛了异常，或者账不对：这一局作废，每人退回最后一次对得上的数。</summary>
        void Break(Exception e)
        {
            if (Broken) return; Broken = true; foreach (var p in people) { p.Chips = kept[p.Peer]; var who = p.Bot || gone.Contains(p.Peer) ? null : real(p.Peer); if (who != null) who.Chips = p.Chips; } End(BrokenShow); Log("小游戏 " + Rules.Id + " 出错了，这一局作废：" + e);
        }

        // ================= 写给每个人 =================
        /// <summary>从头写一份给 viewer。w 里原来的会清掉。</summary>
        public void Write(WireWriter w, int viewer)
        {
            w.Clear().Byte((int)Stage).Float(Left).Bool(Broken).Byte(people.Count); foreach (var p in people) { int on = 0; if (!Broken) try { on = game.Table.OnTable(p.Peer); } catch (Exception e) { Break(e); Write(w, viewer); return; } w.Short(p.Peer).Int(Math.Max(0, p.Chips)).Int(on).Int(kept[p.Peer] - start[p.Peer]).Bool(gone.Contains(p.Peer)).Bool(smoking.Contains(p.Peer)); }
            if (Broken) { w.Bool(false); return; } try { game.Table.Write(w.Bool(true).Float(game.Table.Left), viewer); if (w.Count > Largest) throw new WireException("桌面太大：" + w.Count + " 字节"); } catch (Exception e) { Break(e); Write(w, viewer); }
        }
        /// <summary>viewer 看到的那一份。房主自己也走一遍写和读，和客人看到的一样。</summary>
        public PartyState See(int viewer) { for (int i = 0; ; i++) { Write(mine, viewer); var s = PartyState.Read(new WireReader(mine.ToArray()), Rules); if (s.Unread == null || i > 0) return s; Break(new WireException("读不回自己写的桌面：" + s.Unread)); } }
    }
}
