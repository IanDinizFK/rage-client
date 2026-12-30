using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace Rage
{
    public class GameMatch { public string When, Suspect; public int Minutes, Small, Big; public double Avg, Low; }

    /// Contas da partida. Recebe a hora de cada quadro e devolve FPS, 1% pior, engasgos e o provavel culpado.
    /// A regra do que e engasgo foi aprendida no CS Client; a referencia aqui e o Hz do monitor, e nao 60 FPS fixos.
    public class FrameStats
    {
        class Second { public List<float> Ms = new List<float>(); public int Small, Big; public bool Away, Load; public Dictionary<string, double> Load1; }
        readonly SortedDictionary<long, Second> all = new SortedDictionary<long, Second>();
        readonly float[] ring = new float[64]; int filled, at; long last;
        readonly double period, menu;
        public const string Disk = "|disco";
        /// hz do monitor; menu = fps_max_ui, para tirar o tempo de menu da conta (0 = nao sei).
        public FrameStats(double hz, double menu) { period = Math.Min(1000.0 / 60, 1000 / Math.Max(1, hz)); this.menu = menu; }

        Second At(long s) { Second x; if (!all.TryGetValue(s, out x)) all[s] = x = new Second(); return x; }
        /// Hora em passos de 100 ns.
        public void Frame(long t)
        {
            lock (all)
            {
                double ms = (t - last) / 1e4; bool first = last == 0; last = t;
                if (first || ms <= 0) return;
                var s = At(t / 10000000);
                if (ms >= 500) s.Load = true; // carregamento, ou o jogo parado
                if (ms >= 2000) { filled = 0; return; }
                s.Ms.Add((float)ms);
                int size = ms >= 1.5 * period && filled == 64 ? Stutter(ms, Median(ring), period) : 0;
                if (size == 2) s.Big++; else if (size == 1) s.Small++;
                ring[at] = (float)ms; at = (at + 1) % 64; if (filled < 64) filled++;
            }
        }
        static double Median(float[] r) { var x = (float[])r.Clone(); Array.Sort(x); return x[x.Length / 2]; }
        /// 0 = normal, 1 = pequeno, 2 = grande. basis = ritmo recente em ms.
        public static int Stutter(double ms, double basis, double period)
        {
            double limit = 1.4 + 0.6 * (Math.Min(16.67, Math.Max(4.17, basis)) - 4.17) / 12.5;
            if (ms >= 3 * basis && ms >= 3 * period) return 2;
            return ms > basis * limit && ms >= 1.5 * period ? 1 : 0;
        }
        /// Uma vez por segundo: o jogo esta na frente? Quanto cada programa usou, em % de um processador logico?
        public void Sample(long second, bool front, Dictionary<string, double> use) { lock (all) { var s = At(second); if (!front) s.Away = true; s.Load1 = use; } }

        public GameMatch Result()
        {
            lock (all)
            {
                var bad = new HashSet<long>(all.Where(p => p.Value.Load).SelectMany(p => Enumerable.Range(-2, 5).Select(i => p.Key + i)));
                var good = all.Where(p => !bad.Contains(p.Key) && !p.Value.Away && p.Value.Ms.Count > 5 && !Menu(p.Value.Ms)).Select(p => p.Value).ToList();
                if (good.Count < 60) return null;
                var ms = good.SelectMany(s => s.Ms).ToArray(); Array.Sort(ms);
                return new GameMatch { Minutes = Math.Max(1, (int)Math.Round(good.Count / 60.0)), Avg = 1000 / ms.Average(x => (double)x), Low = 1000 / ms[(int)Math.Min(ms.Length - 1, ms.Length * 0.99)],
                    Small = good.Sum(s => s.Small), Big = good.Sum(s => s.Big), Suspect = Suspect(good) };
            }
        }
        /// No menu o CS2 trava o FPS no fps_max_ui: fica no valor exato, sem oscilar.
        bool Menu(List<float> ms) { double a = ms.Average(x => (double)x); return menu > 0 && Math.Abs(1000 / a / menu - 1) < 0.02 && Math.Sqrt(ms.Average(x => (x - a) * (x - a))) < a * 0.1; }
        /// Quem gastou mais nos segundos com engasgo do que nos outros. E um indicio, nao prova.
        static string Suspect(List<Second> good)
        {
            var s = good.Where(x => x.Load1 != null).ToList(); var hit = s.Where(x => x.Big + x.Small > 0).ToList(); var calm = s.Where(x => x.Big + x.Small == 0).ToList();
            if (hit.Count < 5 || calm.Count < 30) return "";
            Func<List<Second>, string, double> mean = (l, n) => l.Average(x => { double v; return x.Load1.TryGetValue(n, out v) ? v : 0; });
            var best = hit.SelectMany(x => x.Load1.Keys).Distinct().Select(n => new { Name = n, Hit = mean(hit, n), Calm = mean(calm, n) })
                .Where(x => x.Hit >= 2 * x.Calm && x.Hit - x.Calm >= (x.Name == Disk ? 20 : 5)).OrderByDescending(x => x.Hit - x.Calm).FirstOrDefault();
            return best == null ? "" : best.Name;
        }
    }

    /// Conta os quadros pelos eventos que o Windows ja produz (ETW, provedor DXGI). Nao abre nem toca no processo do jogo.
    public class FrameMeter : IDisposable
    {
        const string Session = "RageClient-Quadros";
        static readonly Guid Dxgi = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
        delegate void Callback(IntPtr record);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int StartTrace(out ulong handle, string name, IntPtr props);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int ControlTrace(ulong handle, string name, IntPtr props, int code);
        [DllImport("advapi32.dll")] static extern int EnableTraceEx2(ulong handle, ref Guid provider, int code, byte level, ulong any, ulong all, int timeout, IntPtr parameters);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern ulong OpenTrace(IntPtr logfile);
        [DllImport("advapi32.dll")] static extern int ProcessTrace(ulong[] handles, int count, IntPtr start, IntPtr end);
        [DllImport("advapi32.dll")] static extern int CloseTrace(ulong handle);
        [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int kind, IntPtr buffer, int size, out int need);

        readonly int pid; readonly FrameStats stats; readonly Callback callback; // o campo segura o delegate vivo
        ulong session, trace; readonly Thread worker; IntPtr name, log;
        public int Events;

        public FrameMeter(int pid, FrameStats stats)
        {
            this.pid = pid; this.stats = stats; callback = OnEvent;
            Stop(0); // sobra de um fechamento forcado
            IntPtr p = Props();
            try { int r = StartTrace(out session, Session, p); if (r != 0) throw new Exception("o Windows não abriu a medição, erro " + r); } finally { Marshal.FreeHGlobal(p); }
            try
            {
                Enable();
                name = Marshal.StringToHGlobalUni(Session); log = Zero(448); // EVENT_TRACE_LOGFILE em 64 bits
                Marshal.WriteIntPtr(log, 8, name); Marshal.WriteInt32(log, 28, 0x10000100); // tempo real, EVENT_RECORD
                Marshal.WriteIntPtr(log, 424, Marshal.GetFunctionPointerForDelegate(callback));
                trace = OpenTrace(log); if (trace == ulong.MaxValue) throw new Exception("o Windows não deixou ler a medição");
            }
            catch { Stop(session); Free(); throw; }
            worker = new Thread(() => ProcessTrace(new[] { trace }, 1, IntPtr.Zero, IntPtr.Zero)) { IsBackground = true }; worker.Start();
        }
        static IntPtr Zero(int size) { IntPtr b = Marshal.AllocHGlobal(size); Marshal.Copy(new byte[size], 0, b, size); return b; }
        static IntPtr Props()
        {
            IntPtr p = Zero(120 + 256); // EVENT_TRACE_PROPERTIES e o nome
            Marshal.WriteInt32(p, 0, 376); Marshal.WriteInt32(p, 40, 1); Marshal.WriteInt32(p, 44, 0x20000); // relogio QPC, WNODE_FLAG_TRACED_GUID
            Marshal.WriteInt32(p, 48, 64); Marshal.WriteInt32(p, 64, 0x100); Marshal.WriteInt32(p, 68, 1); Marshal.WriteInt32(p, 116, 120); // 64 KB, tempo real, entrega a cada 1 s
            return p;
        }
        /// So o evento 42 (Present) e so do processo do jogo: o Windows filtra antes de gerar.
        void Enable()
        {
            IntPtr one = Zero(4), ids = Zero(6), filters = Zero(32), par = Zero(48);
            try
            {
                Marshal.WriteInt32(one, pid);
                Marshal.WriteByte(ids, 0, 1); Marshal.WriteInt16(ids, 2, 1); Marshal.WriteInt16(ids, 4, 42);
                Marshal.WriteInt64(filters, 0, one.ToInt64()); Marshal.WriteInt32(filters, 8, 4); Marshal.WriteInt32(filters, 12, unchecked((int)0x80000004)); // por processo
                Marshal.WriteInt64(filters, 16, ids.ToInt64()); Marshal.WriteInt32(filters, 24, 6); Marshal.WriteInt32(filters, 28, unchecked((int)0x80000200)); // por evento
                Marshal.WriteInt32(par, 0, 2); Marshal.WriteInt64(par, 32, filters.ToInt64()); Marshal.WriteInt32(par, 40, 2);
                Guid g = Dxgi; int r = EnableTraceEx2(session, ref g, 1, 4, 0, 0, 0, par); if (r != 0) throw new Exception("o Windows recusou a medição, erro " + r);
            }
            finally { foreach (var x in new[] { one, ids, filters, par }) Marshal.FreeHGlobal(x); }
        }
        void OnEvent(IntPtr r)
        {
            if (Marshal.ReadInt32(r, 12) != pid || Marshal.ReadInt16(r, 40) != 42) return;
            if ((ushort)Marshal.ReadInt16(r, 86) >= 12 && (Marshal.ReadInt32(Marshal.ReadIntPtr(r, 96), 8) & 1) != 0) return; // DXGI_PRESENT_TEST nao desenha
            Events++; stats.Frame(Marshal.ReadInt64(r, 16));
        }
        static void Stop(ulong h) { IntPtr p = Props(); try { ControlTrace(h, h == 0 ? Session : null, p, 1); } finally { Marshal.FreeHGlobal(p); } }
        void Free() { if (name != IntPtr.Zero) Marshal.FreeHGlobal(name); if (log != IntPtr.Zero) Marshal.FreeHGlobal(log); name = log = IntPtr.Zero; }
        public void Dispose()
        {
            if (session == 0) return;
            Stop(session); session = 0;
            if (!worker.Join(5000)) { CloseTrace(trace); worker.Join(2000); } else CloseTrace(trace);
            if (!worker.IsAlive) Free();
        }

        // ------------------------------------------------ Uso de CPU por programa, numa leitura so
        Dictionary<int, long> before = new Dictionary<int, long>(); long when; IntPtr table; int room = 1 << 20;
        public void Tick(bool front)
        {
            long now = DateTime.UtcNow.ToFileTimeUtc(); var use = new Dictionary<string, double>(); var next = new Dictionary<int, long>();
            if (table == IntPtr.Zero) table = Marshal.AllocHGlobal(room);
            int need, r; while ((r = NtQuerySystemInformation(5, table, room, out need)) == unchecked((int)0xC0000004)) { Marshal.FreeHGlobal(table); table = Marshal.AllocHGlobal(room = need + 65536); }
            if (r == 0)
                for (int o = 0, step = 1; step != 0; o += step)
                {
                    IntPtr p = IntPtr.Add(table, o); step = Marshal.ReadInt32(p); int id = Marshal.ReadInt32(p, 80); if (id == 0) continue;
                    bool game = id == pid; long v = game ? Marshal.ReadInt32(p, 16) : Marshal.ReadInt64(p, 40) + Marshal.ReadInt64(p, 48), old; next[id] = v; // no jogo: paginas lidas do disco
                    if (when == 0 || !before.TryGetValue(id, out old) || v <= old) continue;
                    double x = game ? (v - old) * 1e7 / (now - when) : (v - old) * 100.0 / (now - when); if (x < 1) continue;
                    IntPtr s = Marshal.ReadIntPtr(p, 64); string n = game ? FrameStats.Disk : s == IntPtr.Zero ? "Sistema" : Marshal.PtrToStringUni(s, Marshal.ReadInt16(p, 56) / 2); double sum; use.TryGetValue(n, out sum); use[n] = sum + x;
                }
            before = next; when = now; stats.Sample(now / 10000000, front, use);
        }
        ~FrameMeter() { if (table != IntPtr.Zero) Marshal.FreeHGlobal(table); }

        public static string Explain(string suspect)
        {
            if (string.IsNullOrEmpty(suspect)) return "Sem culpado claro";
            if (suspect == FrameStats.Disk) return "O CS2 lia do disco na hora";
            string n = suspect.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? suspect.Substring(0, suspect.Length - 4) : suspect;
            var known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "MsMpEng", "Windows Defender" }, { "SearchIndexer", "Busca do Windows" }, { "TiWorker", "Windows Update" }, { "TrustedInstaller", "Windows Update" }, { "RageClient", "RAGE CLIENT" }, { "steamwebhelper", "Steam" }, { "System", "Windows ou um driver" }, { "Sistema", "Windows ou um driver" } };
            string f; return "Suspeito: " + (known.TryGetValue(n, out f) ? f : n);
        }
    }

    /// Vibrance do driver NVIDIA, no monitor principal. 50 e o normal.
    public static class Vibrance
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FInit();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FHandle([MarshalAs(UnmanagedType.LPStr)] string display, out IntPtr handle);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FLevel(IntPtr handle, uint output, int[] info);
        static int[] Read(out IntPtr h)
        {
            if (Nvidia.Fn<FInit>(0x0150E828)() != 0) throw new Exception("sem placa NVIDIA");
            if (Nvidia.Fn<FHandle>(0x35C29134)(Checkup.Primary(), out h) != 0) throw new Exception("o monitor principal não está na placa NVIDIA");
            var i = new[] { 20 | 1 << 16, 0, 0, 0, 0 }; int r = Nvidia.Fn<FLevel>(0x0E45002D)(h, 0, i); if (r != 0) throw new Exception("o driver não informou a vibrance, erro " + r);
            return i;
        }
        public static int Get() { IntPtr h; return Read(out h)[1]; }
        public static void Set(int level)
        {
            IntPtr h; var i = Read(out h); i[1] = Math.Max(i[2], Math.Min(i[3], level));
            int r = Nvidia.Fn<FLevel>(0x4A82C2B1)(h, 0, i); if (r != 0) throw new Exception("o driver recusou a vibrance, erro " + r);
        }
    }
}
