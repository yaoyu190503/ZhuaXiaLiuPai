using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Paws.App;
using Paws.Core;
using Paws.Shared;
using Object = UnityEngine.Object;

namespace Paws.Tests.App
{
    /// <summary>语音：压缩、整理、缓冲、学舌，和牌桌上谁的嘴动。全部用合成的声音，不碰麦克风。</summary>
    public class VoiceTests
    {
        const int N = VoiceFormat.Frame;
        static List<float[]> Talk(float seconds, float loud = .25f, float noise = .004f, bool speak = true)
        {
            var l = new List<float[]>(); double phase = 0, t = 0; var r = new System.Random(3); for (int f = 0; f < seconds / VoiceFormat.FrameSeconds; f++) { var x = new float[N]; for (int i = 0; i < N; i++) { t += 1.0 / VoiceFormat.Rate; x[i] = (speak ? FakeMic.Voice(t, ref phase) * loud : 0) + ((float)r.NextDouble() - .5f) * noise; } l.Add(x); } return l;
        }
        static float Rms(IEnumerable<float> s) => Mathf.Sqrt(s.Average(v => v * v));

        [Test] public void Codec_KeepsTheVoice()
        {
            var c = new VoiceCodec(); var p = new byte[VoiceCodec.Size]; var o = new float[N]; double sig = 0, err = 0; ushort n = 65530; foreach (var f in Talk(3)) { c.Encode(f, 4, n, p); Assert.IsTrue(VoiceCodec.Decode(p, p.Length, o, out int seat, out ushort order)); Assert.AreEqual(4, seat); Assert.AreEqual(n, order); n++; for (int i = 0; i < N; i++) { sig += f[i] * f[i]; err += (f[i] - o[i]) * (f[i] - o[i]); } }
            double db = 10 * Math.Log10(sig / err); Debug.Log("PAWS 语音 一包 " + VoiceCodec.Size + " 字节，压缩后清晰度 " + db.ToString("0") + " 分贝"); Assert.Greater(db, 22);
            foreach (float x in new[] { float.NaN, 9f, -9f }) { c.Encode(Enumerable.Repeat(x, N).ToArray(), 0, 0, p); Assert.IsTrue(VoiceCodec.Decode(p, p.Length, o, out _, out _)); Assert.IsTrue(o.All(v => v >= -1 && v <= 1)); }
        }
        [Test] public void Codec_RefusesJunk()
        {
            var o = new float[N]; var r = new System.Random(1); Assert.IsFalse(VoiceCodec.Decode(null, 0, o, out _, out _)); Assert.IsFalse(VoiceCodec.Decode(new byte[3], 3, o, out _, out _)); Assert.IsFalse(VoiceCodec.Decode(new byte[VoiceCodec.Size], VoiceCodec.Size, o, out _, out _));
            for (int k = 0; k < 3000; k++) { var b = new byte[VoiceCodec.Size]; r.NextBytes(b); if (k % 2 == 0) b[0] = VoiceCodec.Mark; Assert.DoesNotThrow(() => VoiceCodec.Decode(b, b.Length, o, out _, out _)); }
        }

        [Test] public void Gate_SendsSpeechNotTheFan()
        {
            var g = new VoiceGate(); int fan = Talk(4, 0, .02f, false).Count(f => g.Tidy(f)); Assert.Less(fan, 20, "风扇声传出去了"); var said = Talk(2); int sent = said.Count(f => g.Tidy(f)); Assert.Greater(sent, 95, "说话被切掉了"); Assert.IsTrue(g.Talking); var after = Talk(4, 0, .02f, false); Assert.Less(after.Count(f => g.Tidy(f)), 90, "刚打开风扇，两秒内要认出来"); Assert.IsFalse(g.Talking, "说完要停下来");
        }
        [Test] public void Gate_EvensOutLoudness()
        {
            float Out(float loud) { var g = new VoiceGate(); var l = new List<float>(); int i = 0; foreach (var f in Talk(5, loud, .001f)) { g.Tidy(f); Assert.IsTrue(f.All(v => Mathf.Abs(v) < .99f), "爆音"); if (++i > 150) l.AddRange(f); } return Rms(l); }
            float soft = Out(.06f), loudly = Out(.9f); Debug.Log("PAWS 语音 小声整理后 " + soft.ToString("0.000") + "，大声 " + loudly.ToString("0.000")); Assert.Greater(soft, .05f); Assert.Less(loudly / soft, 2.2f, "大嗓门小嗓门差太多");
        }
        [Test] public void Gate_HoldToTalkSendsWhispers() { var g = new VoiceGate(); var said = Talk(1, .008f, .001f); Assert.AreEqual(said.Count, said.Count(f => g.Tidy(f, true))); }

        [Test] public void Buffer_PlaysInOrder_ThroughBadNetwork([Values(0f, .05f, .15f)] float lost)
        {
            var b = new VoiceBuffer(); var said = Talk(6); var r = new System.Random(9); var due = new List<(float at, ushort n)>(); for (int i = 0; i < said.Count; i++) if (r.NextDouble() >= lost) due.Add((i * .02f + (float)r.NextDouble() * .035f, (ushort)(65500 + i))); // 每包晚到 0 到 35 毫秒，会乱序，序号中途绕回 0
            var got = new List<float>(); var ear = new float[160]; int quietGaps = 0; for (float t = 0; t < 6.4f; t += .01f) { foreach (var d in due.Where(d => d.at <= t && d.at > t - .01f).ToList()) b.Push(d.n, said[(ushort)(d.n - 65500)]); if (!b.Read(ear, 160) && t > .2f && t < 5.9f) quietGaps++; got.AddRange(ear); }
            Debug.Log($"PAWS 语音 丢 {lost:P0}：补了 {b.Patched} 包，来晚 {b.Late} 包，断了 {quietGaps * 10} 毫秒"); Assert.Less(quietGaps, 12 + lost * 120, "断断续续"); Assert.Greater(Rms(got), Rms(said.SelectMany(x => x)) * .8f); Assert.IsFalse(b.Playing); Assert.AreEqual(0, b.Loud);
            if (lost == 0) { var whole = said.SelectMany(x => x).ToArray(); int best = Enumerable.Range(0, 4000).Where(o => o % 160 == 0).OrderByDescending(o => Enumerable.Range(20000, 4000).Sum(i => got[i + o] * whole[i])).First(); float off = Enumerable.Range(20000, 4000).Average(i => Mathf.Abs(got[i + best] - whole[i])); Assert.Less(best, 1700, "慢了超过 0.1 秒"); Assert.Less(off, .02f, "声音变了样"); }
        }
        [Test] public void Buffer_CatchesUpAndSurvivesRestart()
        {
            var b = new VoiceBuffer(); var said = Talk(1); for (int i = 0; i < 40; i++) b.Push((ushort)i, said[i]); var ear = new float[N]; int n = 0; while (b.Read(ear, N)) n++; Assert.LessOrEqual(n, VoiceBuffer.Most + 2, "攒太多要跳着追上"); for (int i = 0; i < 10; i++) b.Push((ushort)(30000 + i), said[i]); Assert.IsTrue(b.Read(ear, N), "对方重新连上以后还能听到"); b.Push(5, said[0]);
            var one = new VoiceBuffer(); one.Push(7, said[4]); bool heard = false; for (int i = 0; i < 20; i++) heard |= one.Read(ear, N); Assert.IsTrue(heard, "只说了一个字也要放出来");
        }

        [Test] public void Parrot_WaitsThenRepeatsOnce()
        {
            var p = new ParrotLink { Seat = 2 }; var back = new List<byte[]>(); p.Got += (b, n) => { back.Add((byte[])b.Clone()); p.Send(b, n); }; var c = new VoiceCodec(); ushort k = 0; byte[] Pack(float[] f) { var b = new byte[VoiceCodec.Size]; c.Encode(f, 0, k++, b); return b; }
            var said = Talk(1); foreach (var f in said) { p.Send(Pack(f), VoiceCodec.Size); p.Tick(.02f); } Assert.AreEqual(0, back.Count, "没说完就抢话"); for (int i = 0; i < 25; i++) p.Tick(.02f); Assert.AreEqual(0, back.Count); for (int i = 0; i < 200; i++) p.Tick(.02f); Assert.AreEqual(said.Count, back.Count, "学一遍，不多不少，也不会没完没了"); Assert.IsTrue(back.All(b => b[1] == 2)); Assert.IsFalse(p.Speaking);
            foreach (var f in Talk(12)) p.Send(Pack(f), VoiceCodec.Size); Assert.IsTrue(p.Speaking, "一直说也不会一直等"); p.On = false; back.Clear(); for (int i = 0; i < 100; i++) p.Tick(.02f); Assert.AreEqual(0, back.Count);
        }

        TableScene t; [TearDown] public void Down() { if (t != null) Object.DestroyImmediate(t.gameObject); }
        [Test] public void Table_MovesTheRightMouth([Values(4, 5, 6)] int seats, [Values(0, 2)] int me)
        {
            PawsBootstrap.Register(); t = new GameObject("Table").AddComponent<TableScene>(); t.Build(TableSession.Default(seats, me)); var v = t.Voice; Assert.AreEqual(seats - 1, v.Speakers.Count); Assert.IsFalse(v.Speakers.ContainsKey(me)); int across = (v.ParrotSeat - me + seats) % seats; Assert.That(across, Is.InRange(seats / 2, (seats + 1) / 2), "对面那位来学");
            var c = new VoiceCodec(); int who = v.Speakers.Keys.Last(); var ear = new float[960 * 2]; float most = 0; ushort n = 0; bool sound = false; int swings = 0; bool open = false;
            foreach (var f in Talk(2.5f)) { foreach (int seat in new[] { who, me, 77 }) { var p = new byte[VoiceCodec.Size]; c.Encode(f, seat, n, p); if (seat == who) v.Receive(p, p.Length); else v.Receive(p, p.Length); } n++; for (int i = 0; i < ear.Length; i++) ear[i] = 1; v.Speakers[who].Mix(ear, 2); sound |= ear.Any(x => Mathf.Abs(x) > .1f); v.Speakers[who].Move(); foreach (var m in t.GetComponentsInChildren<Paws.Characters.MouthLife>(true)) m.Advance(.02f); float now = v.Speakers[who].Mouth.Open; most = Mathf.Max(most, now); if (open ? now < .25f : now > .5f) { open = !open; swings++; } }
            Assert.IsTrue(sound); Assert.Greater(most, .6f, "嘴没张开"); Assert.GreaterOrEqual(swings, 12, "要一张一合，不能一直张着"); foreach (var s in v.Speakers.Where(s => s.Key != who)) Assert.AreEqual(0, s.Value.Mouth.Open, "别人的嘴不该动");
        }

        /// <summary>右上角：谁说话出谁的头像，自己那行顶替麦克风小牌，几个人往下排，停一会儿收起来，往上补位。</summary>
        [Test] public void Corner_ShowsWhoIsTalking([Values(4, 6)] int seats)
        {
            PawsBootstrap.Register(); t = new GameObject("Table").AddComponent<TableScene>(); t.Build(TableSession.Default(seats, 2)); var r = t.Voice.Rows; Assert.IsNotNull(r); RectTransform Box(int s) => t.GetComponentsInChildren<RectTransform>(true).First(x => x.name == "Talk" + s); void Go(float sec, params int[] who) { for (float q = 0; q < sec; q += .02f) { for (int s = 0; s < seats; s++) r.Say(s, who.Contains(s), .8f, .02f); r.Refresh(.02f); } }
            GameObject Tag() => t.GetComponentsInChildren<RectTransform>(true).First(x => x.name == "Voice" && x.parent.name == "VoiceHud").gameObject; Go(.5f); CollectionAssert.IsEmpty(r.Seats); Assert.AreEqual(0, r.Bottom); for (int s = 0; s < seats; s++) { Assert.IsFalse(Box(s).gameObject.activeSelf); Assert.Greater(Box(s).Find("Face").childCount, 0, "有头像"); }
            Go(.4f, 1); CollectionAssert.AreEqual(new[] { 1 }, r.Seats); Assert.IsFalse(r.Mine); Assert.IsTrue(Box(1).gameObject.activeSelf); Assert.Greater(Box(1).GetComponentsInChildren<RectTransform>().Where(x => x.name == "Bar").Max(x => x.localScale.y), .6f, "语音条跟着声音走"); float top = Box(1).anchoredPosition.y;
            Go(.4f, 1, 3); CollectionAssert.AreEqual(new[] { 1, 3 }, r.Seats); Assert.Less(Box(3).anchoredPosition.y, top - 40, "后开口的排在下面"); Go(.4f, 1, 2, 3); CollectionAssert.AreEqual(new[] { 2, 1, 3 }, r.Seats, "自己在最上面"); Assert.IsTrue(r.Mine); t.Voice.Advance(0); Assert.IsFalse(Tag().activeSelf, "自己说话时头像顶替麦克风小牌"); Assert.AreEqual(top, Box(1).anchoredPosition.y, .5f);
            Go(.8f, 3); CollectionAssert.AreEqual(new[] { 2, 1, 3 }, r.Seats, "换口气不会马上收"); Go(1, 3); CollectionAssert.AreEqual(new[] { 3 }, r.Seats, "停久了收起来"); Assert.AreEqual(top, Box(3).anchoredPosition.y, .5f, "往上补位"); t.Voice.Advance(0); Assert.IsTrue(Tag().activeSelf); Go(2); CollectionAssert.IsEmpty(r.Seats);
        }
    }
}
