using System;
using System.Collections.Generic;
using System.Net.Sockets;

namespace Paws.Core
{
    /// <summary>
    /// 和一台电脑之间的一条连接（TCP），一条一条地收发，不丢、不乱序。
    /// 不开线程：每一帧来看一眼有没有新的，所以收到的东西都在主线程里处理。
    /// 一条的样子：长度（2 字节）、种类（1 字节）、内容。
    /// </summary>
    public sealed class NetPipe
    {
        /// <summary>一条最长多少；积压太多没发出去，就当对方断了。</summary>
        public const int Longest = 16000; const int Backlog = 1 << 20;
        /// <summary>检查用：假装网络有这么多秒的延迟和抖动。平时都是 0。</summary>
        public static float Lag, Jitter; static readonly Random shake = new Random(9);

        readonly Socket socket; readonly byte[] chunk = new byte[8192]; byte[] inbox = new byte[4096]; int have; byte[] outbox = new byte[4096]; int waiting;
        readonly Queue<(double Due, byte[] Data)> late = new Queue<(double, byte[])>(); double lastDue; static readonly System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        public static double Clock => watch.Elapsed.TotalSeconds;

        public bool Dead { get; private set; }
        /// <summary>最后一次收到东西的时刻。</summary>
        public double Heard { get; private set; }
        /// <summary>来回一趟多少毫秒。</summary>
        public int Ping { get; private set; }
        public long Sent { get; private set; }
        public Socket Socket => socket;

        public NetPipe(Socket s) { socket = s; s.Blocking = false; s.NoDelay = true; Heard = Clock; }

        public void Send(int kind, WireWriter body = null)
        {
            if (Dead) return; int n = body?.Count ?? 0; if (n + 1 > Longest) throw new WireException("一条太长：" + kind); var b = new byte[n + 3]; b[0] = (byte)(n + 1); b[1] = (byte)((n + 1) >> 8); b[2] = (byte)kind; if (n > 0) Array.Copy(body.Data, 0, b, 3, n); Sent += b.Length;
            if (Lag > 0) { lastDue = Math.Max(lastDue, Clock + Lag + Jitter * shake.NextDouble()); late.Enqueue((lastDue, b)); } else Put(b);
        }
        void Put(byte[] b) { if (waiting + b.Length > outbox.Length) Array.Resize(ref outbox, Math.Max(outbox.Length * 2, waiting + b.Length)); Array.Copy(b, 0, outbox, waiting, b.Length); waiting += b.Length; if (waiting > Backlog) Close(); }

        /// <summary>把攒着的发出去。</summary>
        public void Flush()
        {
            while (late.Count > 0 && late.Peek().Due <= Clock) Put(late.Dequeue().Data); if (Dead || waiting == 0) return;
            try
            {
                int sent = 0; while (sent < waiting) { int n = socket.Send(outbox, sent, waiting - sent, SocketFlags.None, out var error); if (error == SocketError.WouldBlock || n <= 0) { if (error != SocketError.WouldBlock && error != SocketError.Success) Close(); break; } sent += n; }
                if (sent > 0) { Array.Copy(outbox, sent, outbox, 0, waiting - sent); waiting -= sent; }
            }
            catch (Exception e) when (e is SocketException || e is ObjectDisposedException) { Close(); }
        }

        /// <summary>收，每收齐一条就交给 got。got 里报 WireException 就断开，免得一条坏数据拖垮整桌。</summary>
        public void Poll(Action<int, WireReader> got)
        {
            if (Dead) return; bool end = false;
            try
            {
                while (true)
                {
                    int n = socket.Receive(chunk, 0, chunk.Length, SocketFlags.None, out var error); if (error == SocketError.WouldBlock) break; if (n <= 0 || error != SocketError.Success) { end = true; break; }
                    if (have + n > inbox.Length) Array.Resize(ref inbox, Math.Max(inbox.Length * 2, have + n)); Array.Copy(chunk, 0, inbox, have, n); have += n; Heard = Clock; if (have > Backlog) { end = true; break; }
                }
            }
            catch (Exception e) when (e is SocketException || e is ObjectDisposedException) { end = true; }
            int at = 0;
            while (!Dead && have - at >= 2)
            {
                int len = inbox[at] | inbox[at + 1] << 8; if (len < 1 || len > Longest) { Close(); break; } if (have - at - 2 < len) break; var body = new byte[len - 1]; Array.Copy(inbox, at + 3, body, 0, len - 1); int kind = inbox[at + 2]; at += 2 + len;
                try { got(kind, new WireReader(body)); } catch (WireException) { Close(); }
            }
            if (at > 0) { Array.Copy(inbox, at, inbox, 0, have - at); have -= at; }
            if (end) Close();   // 断开之前收到的最后几条先处理完，例如“你被请出去了”
        }

        public void Measured(double sentAt) { int ms = (int)Math.Round((Clock - sentAt) * 1000); Ping = Ping == 0 ? ms : (Ping * 3 + ms) / 4; }
        public void Close() { if (Dead) return; Dead = true; try { socket.Shutdown(SocketShutdown.Send); } catch (Exception) { } try { socket.Close(1); } catch (Exception) { } }
    }
}
