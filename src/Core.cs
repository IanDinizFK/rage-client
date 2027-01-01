using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Rage
{
    public class Options
    {
        public string Preset = "manter";
        public bool Power = true, Nvidia = true, Affinity = true, Background = true, Windows = true, Services = false;
        public bool Faceit = false; // o jogador abre o jogo pelo FACEIT
        public bool Threads = true; // manda -threads junto
        public bool Soft = true;    // CPU Sets no jogo em vez de afinidade: rendeu mais na medicao de 30/12/2026
        public bool Calm, Fso, Dvr;  // so valem a pena se ajudarem na medicao deste PC
        public string Screen = "manter"; // manter, cheia, esticada
        public int Vibrance = 0;     // 0 = como esta
        public string Server = "";   // endereco ja conferido por Game.Connect
        public bool Meter = true;    // conta os quadros da partida
        public Train.Plan Plan;      // treino. null = partida normal
        /// So com Power, em PC sem placa dedicada: segura a CPU para sobrar energia para o video integrado. Cap = ate 3 GHz, Flat = sem turbo.
        public bool Cap = false, Flat = false;
        /// Tudo desligado: a base das medicoes.
        public static Options None() { return new Options { Power = false, Nvidia = false, Affinity = false, Background = false, Windows = false, Services = false, Threads = false, Soft = false, Meter = false }; }
        public Options Copy() { return (Options)MemberwiseClone(); }
    }

    /// Uma medicao rapida ou precisa, com e sem otimizacao.
    public class Measure { public string When; public int Runs; public double Off, OffLow, On, OnLow; public Options O; } // O = o que estava ligado, sem o servidor

    /// Uma alteracao reversivel. E gravada ANTES de a alteracao ser feita.
    public class Undo
    {
        public string Type;
        public Dictionary<string, string> Data = new Dictionary<string, string>();
        public Undo() { }
        public Undo(string type, params string[] kv)
        {
            Type = type;
            for (int i = 0; i + 1 < kv.Length; i += 2) Data[kv[i]] = kv[i + 1];
        }
        public string Get(string k) { string v; return Data.TryGetValue(k, out v) ? v : null; }
    }

    // ------------------------------------------------------------------ CPU
    public class Core { public int Efficiency; public List<int> Logical = new List<int>(); }

    public static class Cpu
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetLogicalProcessorInformationEx(int rel, IntPtr buf, ref int len);

        public static List<Core> Topology()
        {
            var cores = new List<Core>();
            int len = 0;
            GetLogicalProcessorInformationEx(0, IntPtr.Zero, ref len);
            if (len == 0) return cores;
            IntPtr p = Marshal.AllocHGlobal(len);
            try
            {
                if (!GetLogicalProcessorInformationEx(0, p, ref len)) return cores;
                for (int o = 0; o < len; )
                {
                    int size = Marshal.ReadInt32(p, o + 4);
                    // PROCESSOR_RELATIONSHIP: Flags@8 EfficiencyClass@9 GroupCount@30 GroupMask@32
                    var c = new Core { Efficiency = Marshal.ReadByte(p, o + 9) };
                    ulong mask = (ulong)Marshal.ReadInt64(p, o + 32);
                    short group = Marshal.ReadInt16(p, o + 40);
                    if (group == 0)
                    {
                        for (int b = 0; b < 64; b++) if ((mask >> b & 1) == 1) c.Logical.Add(b);
                        cores.Add(c);
                    }
                    o += size;
                }
            }
            finally { Marshal.FreeHGlobal(p); }
            return cores.OrderBy(c => c.Logical[0]).ToList();
        }

        /// Processadores logicos do bloco com MENOS cache L3 (Ryzen X3D de dois blocos). Vazio = todos os blocos sao iguais.
        public static List<int> SmallCache()
        {
            var caches = new List<KeyValuePair<long, ulong>>();
            int len = 0; GetLogicalProcessorInformationEx(2, IntPtr.Zero, ref len);
            if (len == 0) return new List<int>();
            IntPtr p = Marshal.AllocHGlobal(len);
            try
            {
                if (!GetLogicalProcessorInformationEx(2, p, ref len)) return new List<int>();
                // CACHE_RELATIONSHIP: Level@8 CacheSize@12 GroupMask@40 (Group@48)
                for (int o = 0; o < len; o += Marshal.ReadInt32(p, o + 4))
                    if (Marshal.ReadByte(p, o + 8) == 3 && Marshal.ReadInt16(p, o + 48) == 0)
                        caches.Add(new KeyValuePair<long, ulong>((uint)Marshal.ReadInt32(p, o + 12), (ulong)Marshal.ReadInt64(p, o + 40)));
            }
            finally { Marshal.FreeHGlobal(p); }
            return Smaller(caches);
        }
        public static List<int> Smaller(List<KeyValuePair<long, ulong>> caches)
        {
            var r = new List<int>(); if (caches.Count < 2) return r;
            long top = caches.Max(c => c.Key);
            foreach (var c in caches.Where(c => c.Key * 3 < top * 2)) for (int b = 0; b < 64; b++) if ((c.Value >> b & 1) == 1) r.Add(b);
            return Clean(r);
        }
        /// Lista deste PC: a do cliente original, corrigida pelo cache medido quando o processador tem dois blocos diferentes.
        public static List<int> Reserved(List<Core> cores) { return Reserved(cores, Model(), SmallCache()); }
        public static List<int> Reserved(List<Core> cores, string model, List<int> small)
        {
            if (small.Count == 0 || cores.Select(c => c.Efficiency).Distinct().Count() > 1) return Reserved(cores, model);
            var big = cores.Where(c => !c.Logical.Any(small.Contains)).ToList();
            if (big.Count < 6) return Clean(small.ToList());
            var r = new List<int>(small); r.AddRange(big[0].Logical);
            foreach (var c in big.Skip(1).Where(c => c.Logical.Count > 1)) r.Add(c.Logical[0]);
            return Clean(r);
        }

        public static string Model()
        {
            return Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "")).Trim();
        }

        public static bool IsAmd()
        {
            return Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "VendorIdentifier", "")) == "AuthenticAMD";
        }

        /// Processadores logicos que o CS2 NAO usa (algoritmo recuperado: funcoes CF/xF do core.asar).
        public static List<int> Reserved(List<Core> cores, string model)
        {
            int physical = cores.Count, logical = cores.Sum(c => c.Logical.Count);
            var r = new List<int>();
            if (physical == 0) return r;
            int top = cores.Max(c => c.Efficiency);
            if (cores.Any(c => c.Efficiency != top)) // hibrido: E-cores ficam para o resto
            {
                var perf = cores.Where(c => c.Efficiency == top).ToList();
                foreach (var c in cores.Where(c => c.Efficiency != top)) r.AddRange(c.Logical);
                if (perf.Count < 6) return Clean(r);
                if (!perf.All(c => c.Logical.Count >= 2)) { r.Add(perf[0].Logical[0]); return Clean(r); }
                if (perf.Count < 8) { r.AddRange(perf.Select(c => c.Logical[0])); return Clean(r); }
                r.AddRange(perf[0].Logical);
                r.AddRange(perf.Skip(1).Select(c => c.Logical[0]));
                return Clean(r);
            }
            if (physical < 6) return r;
            bool smt = logical == physical * 2;
            bool dualX3D = model.ToUpperInvariant().Contains("X3D") && physical >= 12;
            int ccd1 = physical / 2 * Math.Max(1, (int)Math.Round((double)logical / physical));
            if (physical < 8)
            {
                if (!smt) { r.Add(0); return r; }
                for (int i = 0; i < logical; i += 2) r.Add(i);
                return r;
            }
            if (!smt) r.Add(0);
            else { r.Add(0); r.Add(1); for (int i = 2; i < (dualX3D ? ccd1 : logical); i += 2) r.Add(i); }
            if (dualX3D) for (int i = ccd1; i < logical; i++) r.Add(i);
            return Clean(r);
        }
        /// Para onde vao os outros programas quando o jogo usa todos os nucleos (FACEIT ou afinidade desligada): E-cores,
        /// ou os ultimos nucleos. Nunca o 0: na partida gravada ele foi o mais carregado (68%) e os dois ultimos, os mais livres.
        public static List<int> Quiet(List<Core> cores)
        {
            if (cores.Count < 4) return new List<int>();
            int top = cores.Max(c => c.Efficiency);
            var slow = cores.Where(c => c.Efficiency != top).ToList();
            if (slow.Count == 0) slow = cores.Skip(cores.Count - (cores.Count >= 8 ? 2 : 1)).ToList();
            return Clean(slow.SelectMany(c => c.Logical).Where(l => l != 0).ToList());
        }
        static List<int> Clean(List<int> l) { return l.Distinct().OrderBy(x => x).ToList(); }

        /// -threads = nucleos fisicos ainda disponiveis para o jogo + 1 (funcao eI + 1).
        public static int Threads(List<Core> cores, List<int> reserved)
        {
            return cores.Count(c => c.Logical.Any(l => !reserved.Contains(l))) + 1;
        }
        public static long GameMask(List<Core> cores, List<int> reserved)
        {
            long m = 0;
            foreach (int l in cores.SelectMany(c => c.Logical)) if (!reserved.Contains(l)) m |= 1L << l;
            return m;
        }
    }

    // ---------------------------------------------- Apps em segundo plano (CPU Sets)
    public static class Background
    {
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetProcessDefaultCpuSets(IntPtr h, uint[] ids, uint count);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetProcessDefaultCpuSets(IntPtr h, uint[] ids, uint count, out uint needed);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetSystemCpuSetInformation(IntPtr buf, uint len, out uint needed, IntPtr process, uint flags);

        // Nunca tocar: o jogo, componentes do sistema, anti-cheats, gravacao e o proprio cliente.
        static readonly HashSet<string> Skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "cs2","dwm","csrss","winlogon","fontdrvhost","sihost","ctfmon","audiodg","explorer","steam","RageClient",
            "faceitclient","faceitservice","faceit","easyanticheat","easyanticheat_eos","vgtray","vgc","obs64","obs32","RTSS","MSIAfterburner" };

        public static Dictionary<int, uint> SetIds()
        {
            var map = new Dictionary<int, uint>();
            uint need;
            GetSystemCpuSetInformation(IntPtr.Zero, 0, out need, IntPtr.Zero, 0);
            if (need == 0) return map;
            IntPtr p = Marshal.AllocHGlobal((int)need);
            try
            {
                if (!GetSystemCpuSetInformation(p, need, out need, IntPtr.Zero, 0)) return map;
                for (int o = 0; o < need; o += Marshal.ReadInt32(p, o))
                    if (Marshal.ReadInt16(p, o + 12) == 0) map[Marshal.ReadByte(p, o + 14)] = (uint)Marshal.ReadInt32(p, o + 8);
            }
            finally { Marshal.FreeHGlobal(p); }
            return map;
        }

        public static bool Assign(int pid, uint[] ids)
        {
            IntPtr h = OpenProcess(0x2000, false, pid); // PROCESS_SET_LIMITED_INFORMATION
            if (h == IntPtr.Zero) return false;
            try { return SetProcessDefaultCpuSets(h, ids, ids == null ? 0 : (uint)ids.Length); }
            finally { CloseHandle(h); }
        }
        public static int Count(int pid)
        {
            IntPtr h = OpenProcess(0x1000, false, pid);
            if (h == IntPtr.Zero) return -1;
            try { uint n; GetProcessDefaultCpuSets(h, null, 0, out n); return (int)n; }
            finally { CloseHandle(h); }
        }

        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetProcessInformation(IntPtr h, int kind, int[] info, int size);
        // Voz e musica: com prioridade baixa podem picotar.
        static readonly HashSet<string> Voice = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Discord", "DiscordPTB", "DiscordCanary", "ts3client_win64", "TeamSpeak", "mumble", "Spotify", "steamwebhelper" };
        /// Prioridade abaixo do normal e modo de eficiencia. So mexe em quem esta no normal; quem ja escolheu a sua fica como esta.
        public static bool Calm(Process p)
        {
            try { if (Voice.Contains(p.ProcessName) || p.PriorityClass != ProcessPriorityClass.Normal) return false; p.PriorityClass = ProcessPriorityClass.BelowNormal; Eco(p.Id, true); return true; } catch { return false; }
        }
        public static void Uncalm(int pid)
        {
            try { using (var p = Process.GetProcessById(pid)) { Eco(pid, false); if (p.PriorityClass == ProcessPriorityClass.BelowNormal) p.PriorityClass = ProcessPriorityClass.Normal; } } catch { }
        }
        static void Eco(int pid, bool on)
        {
            IntPtr h = OpenProcess(0x200, false, pid); if (h == IntPtr.Zero) return; // PROCESS_SET_INFORMATION
            try { SetProcessInformation(h, 4, new[] { 1, on ? 1 : 0, on ? 1 : 0 }, 12); } finally { CloseHandle(h); } // ProcessPowerThrottling
        }

        /// Processos da sessao do utilizador que ainda nao tem CPU Sets proprios.
        public static List<Process> Candidates()
        {
            int session = Process.GetCurrentProcess().SessionId;
            return Process.GetProcesses().Where(p => p.Id > 4 && p.SessionId == session && !Skip.Contains(p.ProcessName)).ToList();
        }
    }

    // ------------------------------------------------------------ Plano de energia
    public static class Power
    {
        public const string Guid = "4a474552-c1e7-4552-8000-524147450001";
        public const string Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
        const string Ultimate = "e9a42b02-d5df-448d-aa00-03f14749eb61", High = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";

        // Tabela recuperada de csclient-service.exe (0x5c32f0): subgrupo, definicao, AC, DC.
        // Unico desvio: "suspender apos" passa de 1800/900 para 0 (nunca), porque o plano so vive com o jogo aberto.
        public static readonly string[] Table = {
            "0012ee47-9041-4b5d-9b77-535fba8b1442 6738e2c4-e8a5-4a42-b16a-e040e769756e 0 0",
            "0d7dbae2-4294-402a-ba8e-26777e8488cd 309dce9b-bef4-4119-9921-a851fb12f0f4 1 1",
            "19cbb8fa-5279-450e-9fac-8a3d5fedd0c1 12bbebe6-58d6-4636-95bb-3217ef867c1a 0 0",
            "238c9fa8-0aad-41ed-83f4-97be242c8f20 29f6c1db-86da-48c5-9fdb-f2b67b1f44da 0 0",
            "238c9fa8-0aad-41ed-83f4-97be242c8f20 9d7815a6-7ee4-497e-8888-515a05f02364 0 0",
            "238c9fa8-0aad-41ed-83f4-97be242c8f20 bd3b718a-0680-4d9d-8ab2-e1d2b4ac806d 0 1",
            "2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 0 0",
            "4f971e89-eebd-4455-a8de-9e59040e7347 a7066653-8d6c-40a8-910e-a1f54b84c7e5 0 0",
            "501a4d13-42af-4429-9fd1-a8218c268e20 ee12f906-d277-404b-b6da-e5fa1a576df5 0 0",
            "54533251-82be-4824-96c1-47b60b740d00 06cadf0e-64ed-448a-8927-ce7bf90eb35d 0 10",
            "54533251-82be-4824-96c1-47b60b740d00 12a0ab44-fe28-4fa9-b3bd-4b64f44960a6 0 8",
            "54533251-82be-4824-96c1-47b60b740d00 893dee8e-2bef-41e0-89c6-b55d0929964c 100 100",
            "54533251-82be-4824-96c1-47b60b740d00 bc5038f7-23e0-4960-96da-33abaf5935ec 100 100",
            "7516b95f-f776-4464-8c53-06167f40cc99 3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e 600 0",
            "7516b95f-f776-4464-8c53-06167f40cc99 aded5e82-b909-4619-9949-f5d71dac0bcb 100 100",
            "7516b95f-f776-4464-8c53-06167f40cc99 f1fbfde2-a960-4165-9f88-50667911ce96 50 50",
            "7516b95f-f776-4464-8c53-06167f40cc99 fbd9aa66-9553-4097-ba44-ed6e9d65eab8 0 0",
            "9596fb26-9850-41fd-ac3e-f7c3c00afd4b 03680956-93bc-4294-bba6-4e0f09bb717f 1 0",
            "9596fb26-9850-41fd-ac3e-f7c3c00afd4b 10778347-1370-4ee0-8bbd-33bdacaade49 1 1",
            "9596fb26-9850-41fd-ac3e-f7c3c00afd4b 34c7b99f-9a6d-4b3c-8dc7-b6693b78cef4 0 0",
            "c763b4ec-0e50-4b6b-9bed-2b92a6ee884e 7ec1751b-60ed-4588-afb5-9819d3d77d90 3 2",
            "e276e160-7cb0-43c6-b20b-73f5dce39954 a1662ab2-9d34-4e53-ba8b-2639b9e20857 3 0",
            "e73a048d-bf27-4f12-9731-8b2076e8891f 5dbb7c9f-38e9-40d2-9749-4f8a0e9f640f 1 1",
            "e73a048d-bf27-4f12-9731-8b2076e8891f 637ea02f-bbcb-4015-8e2c-a1c7b9c0b546 2 2",
            "e73a048d-bf27-4f12-9731-8b2076e8891f 8183ba9a-e910-48da-8769-14ae6dc1170a 10 10",
            "e73a048d-bf27-4f12-9731-8b2076e8891f 9a66d8d7-4ff7-4ef9-b5a2-5a326ca2a469 5 5",
            "e73a048d-bf27-4f12-9731-8b2076e8891f bcded951-187b-4d05-bccc-f7e51960c258 1 1",
            "e73a048d-bf27-4f12-9731-8b2076e8891f d8742dcb-3e6a-4b3c-b3fe-374623cdcf06 0 0",
            "e73a048d-bf27-4f12-9731-8b2076e8891f f3c5027d-cd16-4930-aa6b-90db844a8f00 7 7" };

        // Ultimas 2 linhas, escolhidas pela marca do CPU (0x140030a85: compara a string com "amd").
        public static string[] ForVendor(bool amd)
        {
            return Table.Concat(new[] {
                "238c9fa8-0aad-41ed-83f4-97be242c8f20 94ac6d29-73ce-41a6-809f-6363ba21b47e " + (amd ? "1 1" : "0 1"),
                "54533251-82be-4824-96c1-47b60b740d00 bae08b81-2d5e-4688-ad6a-13243356654b " + (amd ? "2 1" : "1 1") }).ToArray();
        }

        static int Run(string args, out string output)
        {
            var i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "powercfg.exe"), args) {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.OEMCodePage) };
            using (var p = Process.Start(i))
            {
                p.ErrorDataReceived += delegate { };
                p.BeginErrorReadLine();
                output = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                return p.ExitCode;
            }
        }
        public static string Active()
        {
            string o; Run("/getactivescheme", out o);
            var m = Regex.Match(o, "[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}", RegexOptions.IgnoreCase);
            return m.Success ? m.Value.ToLowerInvariant() : null;
        }
        public static string Name()
        {
            string o; Run("/getactivescheme", out o);
            var m = Regex.Match(o, @"\(([^)]*)\)\s*$");
            return m.Success ? m.Groups[1].Value : "Desconhecido";
        }
        public static int Create()
        {
            string o;
            if (Run("/query " + Guid, out o) != 0
                && Run("/duplicatescheme " + Ultimate + " " + Guid, out o) != 0
                && Run("/duplicatescheme " + High + " " + Guid, out o) != 0)
                throw new Exception("o Windows não deixou criar o plano");
            Run("/changename " + Guid + " \"RAGE CLIENT\" \"Plano de desempenho do RAGE CLIENT\"", out o);
            int ok = 0;
            foreach (string row in ForVendor(Cpu.IsAmd()))
            {
                var f = row.Split(' ');
                bool a = Run(string.Format("/setacvalueindex {0} {1} {2} {3}", Guid, f[0], f[1], f[2]), out o) == 0;
                bool d = Run(string.Format("/setdcvalueindex {0} {1} {2} {3}", Guid, f[0], f[1], f[3]), out o) == 0;
                if (a && d) ok++;
            }
            return ok;
        }
        const string Cpus = "54533251-82be-4824-96c1-47b60b740d00 ";
        /// Copia do plano que o jogador usa, mudando so o teto da CPU. A segunda linha de cada um vale para os P-cores da Intel.
        public static readonly string[] CapRows = { Cpus + "75b0ae3f-bce0-45a7-8c89-c9611c25e100 3000", Cpus + "75b0ae3f-bce0-45a7-8c89-c9611c25e101 3000" };
        public static readonly string[] FlatRows = { Cpus + "be337238-0d82-4146-a960-4f3749d470c7 0" };
        public static void Hold(string from, bool flat)
        {
            string o; Delete(); // sobra de uma sessao antiga
            if (Run("/duplicatescheme " + new Guid(from) + " " + Guid, out o) != 0) throw new Exception("o Windows não deixou criar o plano");
            Run("/changename " + Guid + " \"RAGE CLIENT\" \"Plano do RAGE CLIENT para vídeo integrado\"", out o);
            int ok = 0;
            foreach (string row in flat ? FlatRows : CapRows) if (Run("/setacvalueindex " + Guid + " " + row, out o) == 0 && Run("/setdcvalueindex " + Guid + " " + row, out o) == 0) ok++;
            if (ok == 0) { Delete(); throw new Exception("este Windows não deixa limitar a CPU"); }
        }
        public static void Activate(string guid)
        {
            string o; if (Run("/setactive " + new Guid(guid), out o) != 0) throw new Exception("não deu para ativar o plano " + guid);
        }
        public static void Delete() { string o; Run("/delete " + Guid, out o); }
    }

    // ------------------------------------------------------------------ NVIDIA (NVAPI DRS)
    public class Nvidia : IDisposable
    {
        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr Query(uint id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int F0();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FOut(out IntPtr s);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int F1(IntPtr s);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FFind(IntPtr s, [MarshalAs(UnmanagedType.LPWStr)] string app, out IntPtr profile, IntPtr application);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FGet(IntPtr s, IntPtr p, uint id, IntPtr setting);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FSet(IntPtr s, IntPtr p, IntPtr setting);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FDel(IntPtr s, IntPtr p, uint id);
        internal static T Fn<T>(uint id) where T : class
        {
            IntPtr p = Query(id);
            if (p == IntPtr.Zero) throw new Exception("NVAPI sem a funcao 0x" + id.ToString("X"));
            return Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T;
        }
        const int Size = 12320; const int VSync = 0xa879cf;

        // Perfil recuperado do bundle do cliente (38 definicoes): id, valor, nome.
        public static readonly object[][] Table = {
            new object[]{8102046u,1u,"Fotogramas pre-renderizados: 1"}, new object[]{0xa879cfu,0x8416747u,"VSync: desligado"},
            new object[]{274197361u,1u,"Energia: desempenho maximo"}, new object[]{549528094u,0u,"Otimizacao por threads: auto"},
            new object[]{1675263u,1u,"Cache de shaders: ligada"}, new object[]{0xac8497u,4096u,"Cache de shaders: 4 GB"},
            new object[]{0xce2691u,20u,"Filtragem: alto desempenho"}, new object[]{277041154u,0u,"Limite de FPS do driver: nenhum"},
            new object[]{983226u,1u,"Resizable BAR: ligado"}, new object[]{983227u,0u,"Resizable BAR: opcoes"},
            new object[]{390467u,0u,"Ultra Low Latency CPL: desligado"}, new object[]{277041152u,0u,"Ultra Low Latency: desligado"},
            new object[]{278196567u,0u,"G-SYNC global: desligado"}, new object[]{278196727u,0u,"G-SYNC modo global: desligado"},
            new object[]{294973784u,0u,"G-SYNC na app: desligado"}, new object[]{279476686u,0u,"Controlo VRR: 0"},
            new object[]{279476652u,1u,"G-SYNC pedido: forcar desligado"}, new object[]{279476687u,1u,"G-SYNC estado: forcar desligado"},
            new object[]{5912412u,0x96861077u,"Tearing control: normal"}, new object[]{553505273u,0u,"Triple buffering: desligado"},
            new object[]{270198627u,0u,"Smooth AFR: desligado"}, new object[]{6600001u,1u,"Taxa de atualizacao: a mais alta"},
            new object[]{0x50166c5eu,0u,"CUDA P2: desligado"}, new object[]{282245910u,0u,"Anisotropico: controlado pelo jogo"},
            new object[]{270426537u,1u,"Nivel anisotropico: linear"}, new object[]{8703344u,0u,"Otimizacao de filtro aniso: desligada"},
            new object[]{0xe73211u,0u,"Otimizacao de amostra aniso: desligada"}, new object[]{3066610u,0u,"Otimizacao trilinear: ligada"},
            new object[]{1686376u,1u,"LOD bias negativo: limitar"}, new object[]{6524559u,0u,"Ajuste de LOD: desligado"},
            new object[]{276757595u,0u,"AA: controlado pelo jogo"}, new object[]{271895433u,0u,"FXAA: desligado"},
            new object[]{276652957u,0u,"AA gamma: desligado"}, new object[]{545898348u,0u,"AA line gamma: desligado"},
            new object[]{0xde429au,0u,"Ray tracing DXR: desligado"}, new object[]{549198379u,0u,"Ray tracing Vulkan: desligado"},
            new object[]{271965065u,0u,"Freestyle: desligado"}, new object[]{276158834u,0u,"Ansel: desligado"} };

        IntPtr session, profile;
        public Nvidia()
        {
            Check(Fn<F0>(0x0150E828)(), "Initialize");
            Check(Fn<FOut>(0x0694D52E)(out session), "CreateSession");
            Check(Fn<F1>(0x375DBD6B)(session), "LoadSettings");
            IntPtr app = Buffer(12296);
            try { Check(Fn<FFind>(0xEEE566B2)(session, "cs2.exe", out profile, app), "perfil do cs2.exe"); }
            finally { Marshal.FreeHGlobal(app); }
        }
        /// Ha driver NVIDIA neste PC? A biblioteca so vem com ele.
        public static bool Present() { return File.Exists(Path.Combine(Environment.SystemDirectory, "nvapi64.dll")); }
        static void Check(int r, string what) { if (r != 0) throw new Exception("NVAPI " + what + ": erro " + r); }
        static IntPtr Buffer(int size)
        {
            IntPtr b = Marshal.AllocHGlobal(size);
            Marshal.Copy(new byte[size], 0, b, size);
            Marshal.WriteInt32(b, size | 1 << 16);
            return b;
        }
        /// "=valor" (definido pelo utilizador), "default" (predefinicao NVIDIA) ou "none" (herdado).
        public string Read(uint id)
        {
            IntPtr b = Buffer(Size);
            try
            {
                int r = Fn<FGet>(0x73BF8338)(session, profile, id, b);
                if (r == -160) return "none"; // NVAPI_SETTING_NOT_FOUND
                Check(r, "ler 0x" + id.ToString("X"));
                if (Marshal.ReadInt32(b, 4108) != 0) return "none";
                if (Marshal.ReadInt32(b, 4112) != 0) return "default";
                return "=" + (uint)Marshal.ReadInt32(b, 8220);
            }
            finally { Marshal.FreeHGlobal(b); }
        }
        public bool Write(uint id, uint value)
        {
            IntPtr b = Buffer(Size);
            try
            {
                Marshal.WriteInt32(b, 4100, (int)id);
                Marshal.WriteInt32(b, 4104, 0);
                Marshal.WriteInt32(b, 8220, (int)value);
                return Fn<FSet>(0x577DD202)(session, profile, b) == 0;
            }
            finally { Marshal.FreeHGlobal(b); }
        }
        public void Revert(uint id, string old)
        {
            if (old.StartsWith("=")) Write(id, uint.Parse(old.Substring(1)));
            else if (old == "default") Fn<FDel>(0x53F0381E)(session, profile, id);
            else Fn<FDel>(0xE4A26362)(session, profile, id);
        }
        public void Save() { Check(Fn<F1>(0xFCBC7E14)(session), "SaveSettings"); }
        public void Dispose() { if (session != IntPtr.Zero) Fn<F1>(0xDAD9CFF8)(session); session = IntPtr.Zero; }
        public static bool Known(uint id) { return Table.Any(t => (uint)t[0] == id); }
        public static bool IsVsync(uint id) { return id == VSync; }
    }

    // ------------------------------------------------------------------ Steam / CS2
    public static class Game
    {
        public static string SteamDir()
        {
            var s = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            return s == null ? null : Path.GetFullPath(s);
        }
        public static string Exe()
        {
            string steam = SteamDir();
            if (steam == null) return null;
            var libs = new List<string> { steam };
            string vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\"")) libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            return libs.Select(l => Path.Combine(l, @"steamapps\common\Counter-Strike Global Offensive\game\bin\win64\cs2.exe")).FirstOrDefault(File.Exists);
        }
        public static string VideoFile()
        {
            object id = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess", "ActiveUser", 0);
            string steam = SteamDir();
            if (steam == null || id == null || (int)id == 0) return null;
            string f = Path.Combine(steam, "userdata", ((uint)(int)id).ToString(), @"730\local\cfg\cs2_video.txt");
            return File.Exists(f) ? f : null;
        }
        static string UserDir()
        {
            object id = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess", "ActiveUser", 0);
            string steam = SteamDir();
            return steam == null || id == null || (int)id == 0 ? null : Path.Combine(steam, "userdata", ((uint)(int)id).ToString());
        }
        /// Opcoes de inicializacao que o jogador definiu na Steam.
        public static string UserOptions()
        {
            string d = UserDir(), f = d == null ? null : Path.Combine(d, @"config\localconfig.vdf");
            if (f == null || !File.Exists(f)) return "";
            string v = Vdf(File.ReadAllText(f), "UserLocalConfigStore", "Software", "Valve", "Steam", "apps", "730", "LaunchOptions") ?? "";
            int c = v.IndexOf("%command%", StringComparison.OrdinalIgnoreCase);
            return (c >= 0 ? v.Substring(c + 9) : v).Trim();
        }
        public static string Vdf(string text, params string[] path)
        {
            var stack = new List<string>(); string key = null;
            foreach (Match m in Regex.Matches(text, "\"((?:\\\\.|[^\"\\\\])*)\"|[{}]"))
            {
                if (m.Value == "{") { stack.Add(key ?? ""); key = null; }
                else if (m.Value == "}") { if (stack.Count > 0) stack.RemoveAt(stack.Count - 1); key = null; }
                else if (key == null) key = m.Groups[1].Value;
                else
                {
                    if (stack.Concat(new[] { key }).SequenceEqual(path, StringComparer.OrdinalIgnoreCase)) return Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1");
                    key = null;
                }
            }
            return null;
        }
        /// So as nossas opcoes: a Steam acrescenta sozinha as do jogador (visto na linha de comando do cs2.exe). O -threads dele manda.
        public static string Args(string user, string ours, int threads)
        {
            bool has = Regex.IsMatch(user, @"(^|\s)-threads(\s|$)", RegexOptions.IgnoreCase);
            return string.Join(" ", new[] { threads > 0 && !has ? "-threads " + threads : "", ours }.Where(x => x != ""));
        }
        /// "connect 1.2.3.4:27015; password abc" ou so o endereco. null = nao entendi. Aceita poucos caracteres porque vai para a linha de comando.
        public static string Connect(string text)
        {
            var m = Regex.Match((text ?? "").Trim(), @"^(?:steam://connect/|connect\s+)?([A-Za-z0-9][A-Za-z0-9.\-]*\.[A-Za-z0-9\-]+(?::\d{1,5})?)(?:\s*;?\s*password\s+""?([\w.\-@#!]+)""?|/([\w.\-@#!]+))?;?$", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            string pass = m.Groups[2].Value + m.Groups[3].Value;
            return (pass == "" ? "" : "+password " + pass + " ") + "+connect " + m.Groups[1].Value;
        }
        /// Valor de uma opcao guardada pelo CS2, como fps_max_ui.
        public static double Convar(string name, double fallback)
        {
            foreach (string f in ConvarFiles())
            {
                var m = Regex.Match(File.ReadAllText(f), "\"" + Regex.Escape(name) + "(?:\\$\\d)?\"\\s+\"([0-9.]+)\"", RegexOptions.IgnoreCase); double v;
                if (m.Success && double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) return v;
            }
            return fallback;
        }
        /// Arquivos em que o CS2 guarda fps_max e companhia.
        public static List<string> ConvarFiles()
        {
            string d = UserDir();
            return d == null ? new List<string>() : new[] { "cs2_user_convars_0_slot0.vcfg", "cs2_machine_convars.vcfg" }
                .Select(n => Path.Combine(d, @"730\local\cfg", n)).Where(File.Exists).ToList();
        }
        public const string BenchMap = "3240880604"; // o mesmo mapa que o cliente original usava
        public static bool BenchReady() { return MapReady(BenchMap); }
        static string MapDir(string id) { string exe = Exe(); return exe == null || !Train.Valid(id) ? null : Path.GetFullPath(Path.Combine(exe, @"..\..\..\..\..\..\workshop\content\730\" + id)); }
        /// O mapa da Oficina ja foi baixado?
        public static bool MapReady(string id) { string d = MapDir(id); return d != null && Directory.Exists(d) && Directory.EnumerateFileSystemEntries(d).Any(); }
        /// O jogo so abre o mapa com o nome certo, que esta no arquivo baixado. known vale se ainda existir la.
        public static string MapFile(string id, string known)
        {
            try
            {
                string d = MapDir(id), f = d == null || !Directory.Exists(d) ? null : Directory.GetFiles(d, "*_dir.vpk").FirstOrDefault() ?? Directory.GetFiles(d, "*.vpk").FirstOrDefault(); if (f == null) return known ?? "";
                using (var s = File.OpenRead(f)) return Train.Choose(Train.MapsIn(s), known);
            }
            catch (IOException) { return known ?? ""; }
        }
        public static string CfgDir() { return Path.GetFullPath(Path.Combine(Exe(), @"..\..\..\csgo\cfg")); }
        public static Process Find() { return Process.GetProcessesByName("cs2").FirstOrDefault(); }

        public static void Launch(string args)
        {
            string steam = Path.Combine(SteamDir(), "steam.exe");
            if (Process.GetProcessesByName("steam").Length == 0)
            {
                // Pelo Explorer, para a Steam nao herdar privilegios de administrador.
                Process.Start("explorer.exe", "\"" + steam + "\"");
                for (int i = 0; i < 60 && Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess", "ActiveUser", 0)) == 0; i++) Thread.Sleep(1000);
            }
            Process.Start(new ProcessStartInfo(steam, "-applaunch 730 " + args) { UseShellExecute = false });
        }
    }

    public static class Video
    {
        // As chaves e os significados vem do cliente (funcao d$). Os valores por preset eram enviados pelo
        // servidor e nao existem localmente: estes sao escolhas do RAGE CLIENT.
        public static readonly Dictionary<string, Dictionary<string, string>> Presets = new Dictionary<string, Dictionary<string, string>> {
            { "competitivo", Make("4", "2", "1", "0", "2", "0", "0", "0", "3") },
            { "desempenho",  Make("0", "0", "0", "0", "0", "0", "0", "0", "3") },
            { "equilibrado", Make("4", "2", "1", "1", "3", "0", "1", "2", "-1") } };
        static Dictionary<string, string> Make(string msaa, string shadow, string dyn, string tex, string filter, string shader, string particle, string ao, string hdr)
        {
            return new Dictionary<string, string> {
                { "setting.msaa_samples", msaa }, { "setting.r_csgo_cmaa_enable", "0" }, { "setting.videocfg_shadow_quality", shadow },
                { "setting.videocfg_dynamic_shadows", dyn }, { "setting.videocfg_texture_detail", tex }, { "setting.r_texturefilteringquality", filter },
                { "setting.shaderquality", shader }, { "setting.videocfg_particle_detail", particle }, { "setting.videocfg_ao_detail", ao },
                { "setting.videocfg_hdr_detail", hdr }, { "setting.videocfg_fsr_detail", "0" }, { "setting.mat_vsync", "0" }, { "setting.r_low_latency", "1" } };
        }
        public const int StretchW = 1280, StretchH = 960;
        /// O que muda no cs2_video.txt: preset de graficos e modo de tela.
        public static Dictionary<string, string> Changes(string preset, string screen)
        {
            var d = preset != "manter" && Presets.ContainsKey(preset) ? new Dictionary<string, string>(Presets[preset]) : new Dictionary<string, string>();
            if (screen == "cheia" || screen == "esticada") { d["setting.fullscreen"] = "1"; d["setting.coop_fullscreen"] = "0"; d["setting.nowindowborder"] = "0"; }
            if (screen == "esticada") { d["setting.defaultres"] = StretchW.ToString(); d["setting.defaultresheight"] = StretchH.ToString(); d["setting.aspectratiomode"] = "0"; }
            return d;
        }
        /// Quanto a opcao pesa na placa de video. So serve para comparar dois valores da mesma opcao. null = nao mexe com o peso.
        static int? Weight(string key, string value)
        {
            int v; if (!int.TryParse(value, out v)) return null;
            switch (key)
            {
                case "setting.videocfg_fsr_detail": return -v;          // 0 = resolucao cheia, 4 = a que mais alivia a placa
                case "setting.videocfg_hdr_detail": return v == 3 ? 0 : 1; // 3 = Desempenho, -1 = Qualidade
                case "setting.msaa_samples": case "setting.r_csgo_cmaa_enable": case "setting.r_texturefilteringquality": case "setting.shaderquality": return v;
            }
            return key.StartsWith("setting.videocfg_") ? v : (int?)null;
        }
        static bool Heavier(string text, KeyValuePair<string, string> kv) { int? old = Weight(kv.Key, Get(text, kv.Key)), now = Weight(kv.Key, kv.Value); return old != null && now != null && now > old; }
        /// O preset deixa alguma opcao mais pesada do que o jogador usa hoje?
        public static bool Heavier(string text, string preset) { return Changes(text, preset, "manter").Any(kv => Heavier(text, kv)); }
        /// O que muda de verdade neste arquivo. Desempenho nunca deixa nada mais pesado: quem ja usa FSR continua com ele.
        /// O Reflex so e ligado se estava desligado, para nao tirar o "Ligado + Boost" de quem escolheu.
        public static Dictionary<string, string> Changes(string text, string preset, string screen)
        {
            bool small = Small(text);
            return Changes(preset, screen).Where(kv =>
            {
                if (small && kv.Key.StartsWith("setting.defaultres")) return false;
                string old = Get(text, kv.Key); if (old == null || old == kv.Value) return false;
                if (kv.Key == "setting.r_low_latency") return old == "0";
                return preset != "desempenho" || !Heavier(text, kv);
            }).ToDictionary(kv => kv.Key, kv => kv.Value);
        }
        /// Ja joga em 4:3 ou 5:4 com a resolucao da esticada ou menor: trocar so deixaria mais pesado.
        public static bool Small(string text)
        {
            int w, h; return int.TryParse(Get(text ?? "", "setting.defaultres"), out w) && int.TryParse(Get(text ?? "", "setting.defaultresheight"), out h) && h > 0 && w * 10 <= h * 14 && w * h <= StretchW * StretchH;
        }
        static Regex Line(string key) { return new Regex("(\"" + Regex.Escape(key) + "\"\\s+\")([^\"]*)(\")", RegexOptions.IgnoreCase); }
        public static string Get(string text, string key) { var m = Line(key).Match(text); return m.Success ? m.Groups[2].Value : null; }
        /// So altera chaves que ja existem no ficheiro; o resto fica byte a byte igual.
        public static string Set(string text, string key, string value)
        {
            return Line(key).Replace(text, m => m.Groups[1].Value + value + m.Groups[3].Value, 1);
        }
    }

    public static class WinReg
    {
        public const string Gpu = @"Software\Microsoft\DirectX\UserGpuPreferences";
        public const string Layers = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
        /// Gravacao da Game Bar: chave e nome, em HKCU.
        public static readonly string[][] Dvr = { new[] { @"System\GameConfigStore", "GameDVR_Enabled" }, new[] { @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled" } };
        public static bool DvrOn()
        {
            return Dvr.Any(d => { using (var k = Registry.CurrentUser.OpenSubKey(d[0])) { object v = k == null ? null : k.GetValue(d[1]); return !(v is int) || (int)v != 0; } });
        }
        /// null = ja esta desligada para este programa.
        public static string FsoValue(string old)
        {
            var t = (old ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).Where(x => x != "~").ToList();
            return t.Contains("DISABLEDXMAXIMIZEDWINDOWEDMODE", StringComparer.OrdinalIgnoreCase) ? null : string.Join(" ", new[] { "~" }.Concat(t).Concat(new[] { "DISABLEDXMAXIMIZEDWINDOWEDMODE" }));
        }
        public static string GpuValue(string old)
        {
            var keep = (old ?? "").Split(';').Select(x => x.Trim()).Where(x => x.Contains("=") && !x.StartsWith("GpuPreference=", StringComparison.OrdinalIgnoreCase));
            return string.Concat(new[] { "GpuPreference=2" }.Concat(keep).Select(x => x + ";"));
        }
        /// null = ja existe uma opcao de DPI, nao mexer.
        public static string DpiValue(string old)
        {
            var t = (old ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).Where(x => x != "~").ToList();
            if (t.Any(x => new[] { "HIGHDPIAWARE", "DPIUNAWARE", "GDIDPISCALING" }.Contains(x.ToUpperInvariant()))) return null;
            return string.Join(" ", new[] { "~" }.Concat(t).Concat(new[] { "HIGHDPIAWARE" }));
        }
    }

    // ------------------------------------------------------------------ Motor
    public class Engine
    {
        public static readonly string[] ServiceList = { "SysMain", "WSearch", "DiagTrack" };
        const string JournalKey = @"SOFTWARE\RageClient"; // HKLM: so administradores escrevem
        readonly object gate = new object();
        readonly List<int> moved = new List<int>(), calmed = new List<int>();
        bool pinnedGame; int softGame;
        List<Undo> journal = new List<Undo>();
        public event Action<string> Log = delegate { };
        public event Action<GameMatch> Played = delegate { };
        public volatile bool Active, Cancel;

        public void Say(string s) { Log(s); }
        /// (passo, estado, detalhe). Estados: run, ok, skip, fail.
        public event Action<string, string, string> Progress = delegate { };
        /// O passo devolve o detalhe; "–" no comeco quer dizer que nao havia nada a fazer.
        void Step(string id, Func<string> a)
        {
            Progress(id, "run", "");
            try { Done(id, a()); }
            catch (Exception e) { Say("✕ " + id + ": " + e.Message); Progress(id, "fail", e.Message); }
        }
        void Done(string id, string detail)
        {
            bool skip = detail.StartsWith("–");
            Say((skip ? "" : "✓ ") + id + ": " + detail);
            Progress(id, skip ? "skip" : "ok", detail.TrimStart('–', ' '));
        }
        /// O que esta valendo agora e o que passa a valer, para mostrar antes de ligar.
        public static string[] Peek(string id)
        {
            var cores = Cpu.Topology(); var res = Cpu.Reserved(cores); int all = cores.Sum(c => c.Logical.Count);
            try
            {
                switch (id)
                {
                    case "Power": return new[] { Power.Name(), "RAGE CLIENT" };
                    case "Nvidia":
                        using (var nv = new Nvidia())
                        {
                            int same = Nvidia.Table.Count(x => nv.Read((uint)x[0]) == "=" + x[1]);
                            return new[] { same + " de " + Nvidia.Table.Length + " ajustes", Nvidia.Table.Length + " de " + Nvidia.Table.Length + " ajustes" };
                        }
                    case "Affinity": return res.Count == 0 ? new[] { all + " threads", "Sem mudança" } : new[] { all + " threads", (all - res.Count) + " exclusivos" };
                    case "Background": return new[] { "Junto com o jogo", Cpu.Quiet(cores).Count == 0 ? "Sem mudança" : "Longe do jogo" };
                    case "Windows":
                        string exe = Game.Exe();
                        if (exe == null) return new[] { "CS2 não encontrado", "–" };
                        return new[] { (GetUser(WinReg.Gpu, exe) ?? "").Contains("GpuPreference=2") ? "Alto desempenho" : "Windows decide", "Alto desempenho" };
                    case "Calm": return new[] { "Mesma prioridade", "Abaixo do jogo" };
                    case "Fso": return new[] { Game.Exe() != null && WinReg.FsoValue(GetUser(WinReg.Layers, Game.Exe())) == null ? "Desligadas" : "O Windows decide", "Desligadas" };
                    case "Dvr": return new[] { WinReg.DvrOn() ? "Ligada" : "Já desligada", "Desligada" };
                    case "Services":
                        int on = ServiceList.Count(s => { try { using (var c = new ServiceController(s)) return c.Status == ServiceControllerStatus.Running; } catch { return false; } });
                        return new[] { on + " rodando", "Pausados" };
                }
            }
            catch (Exception e) { return new[] { id == "Nvidia" ? "Sem placa NVIDIA" : e.Message, "Não se aplica" }; }
            return new[] { "", "" };
        }

        void Push(Undo u) { journal.Add(u); SaveJournal(); }
        void SaveJournal()
        {
            using (var k = Registry.LocalMachine.CreateSubKey(JournalKey))
            {
                if (journal.Count == 0) k.DeleteValue("Journal", false);
                else { k.SetValue("Journal", new JavaScriptSerializer().Serialize(journal)); k.Flush(); }
            }
        }
        public bool LoadJournal()
        {
            using (var k = Registry.LocalMachine.OpenSubKey(JournalKey))
            {
                var s = k == null ? null : k.GetValue("Journal") as string;
                if (string.IsNullOrEmpty(s)) return false;
                journal = new JavaScriptSerializer().Deserialize<List<Undo>>(s);
                return journal.Count > 0;
            }
        }

        /// Bloqueia ate o jogo fechar. Chamar numa thread de fundo.
        public void Run(Options o)
        {
            if (o.Faceit) o.Affinity = o.Soft = o.Threads = false; // com anti-cheat, nunca tocar no processo do jogo
            Begin();
            var cores = Cpu.Topology(); var reserved = Cpu.Reserved(cores); bool train = o.Plan != null, wait = o.Faceit && !train;
            try
            {
                Apply(o, Game.Find() != null);
                if (Game.Find() == null)
                {
                    Progress("Launch", "run", wait ? "Esperando você abrir" : "A Steam está abrindo o jogo");
                    if (wait) Say("Pronto. Abra o CS2 pelo FACEIT.");
                    else
                    {
                        string enter = o.Server ?? "";
                        if (train && o.Plan.Kind != "servidor")
                        {
                            string rules = Train.RulesFile(o.Plan); if (rules != "") PutCfg(rules, Train.Rules(o.Plan));
                            if (o.Plan.Kind == "granadas" && o.Plan.Nades.Count > 0) { PutCfg(Nades.GuidePath(o.Plan.Map), Nades.Write(o.Plan.Map, o.Plan.Nades)); PutCfg(Nades.After + ".cfg", Nades.Later(o.Plan.Nades[0])); }
                            var book = Train.Load(); if (o.Plan.Kind == "mapa") { var spot = book.Find(o.Plan.Map); spot.File = Game.MapFile(spot.Id, spot.File); if (spot.File == "") throw new Exception("não achei o mapa dentro do arquivo da Steam"); }
                            PutCfg(Train.CfgName + ".cfg", Train.Start(o.Plan, book)); enter = "+exec " + Train.CfgName;
                        }
                        string args = Game.Args(Game.UserOptions(), enter, o.Affinity && o.Threads && reserved.Count > 0 ? Cpu.Threads(cores, reserved) : 0);
                        Say("Abrindo o CS2 " + Regex.Replace(args, @"(\+password )\S+", "$1***"));
                        Game.Launch(args);
                    }
                    if (!WaitGame(wait ? 3600 : 180)) { if (Cancel) Progress("Launch", "skip", "Cancelado"); else Progress("Launch", "fail", "O CS2 não abriu. Abra a Steam e tente de novo."); Say(Cancel ? "Cancelado." : "✕ O CS2 não abriu."); return; }
                }
                Done("Launch", "Aberto");
                FrameStats stats = null; FrameMeter meter = null;
                if (o.Meter && !o.Faceit && !train) // treino nao entra na media das partidas
                    try { var g = Game.Find(); if (g != null) meter = new FrameMeter(g.Id, stats = new FrameStats(Checkup.MainHz(), Game.Convar("fps_max_ui", 200))); }
                    catch (Exception e) { Say("✕ Medir a partida: " + e.Message); }
                try { Watch(o, cores, reserved, meter == null ? (Func<bool>)null : () => { meter.Tick(GameInFront()); return false; }); }
                finally { if (meter != null) meter.Dispose(); }
                var m = stats == null ? null : stats.Result();
                if (m != null) { m.When = DateTime.Now.ToString("s"); Say("✓ Partida: " + Math.Round(m.Avg) + " FPS, 1% pior " + Math.Round(m.Low) + ", " + m.Big + " engasgos grandes e " + m.Small + " pequenos"); Played(m); }
            }
            catch (Exception e) { Say("✕ " + e.Message); }
            finally { Restore(); Active = false; }
        }
        /// Arquivo de regras na pasta do jogo. Se o jogador ja tem um igual, o dele vem antes e volta depois.
        void PutCfg(string name, string text)
        {
            string f = Path.Combine(Game.CfgDir(), name), old = File.Exists(f) ? File.ReadAllText(f) : null; if (old != null && name.StartsWith("gamemode_")) text = old.TrimEnd() + "\n" + text;
            if (Nades.OurGuide(name)) { old = null; Directory.CreateDirectory(Path.GetDirectoryName(f)); } Push(new Undo("cfg", "name", name, "old", old, "new", text)); File.WriteAllText(f, text);
        }
        void Begin()
        {
            Active = true; Cancel = false;
            if (LoadJournal()) { Say("A última sessão não foi desfeita. Desfazendo primeiro."); Restore(); }
        }
        bool WaitGame(int seconds)
        {
            for (int i = 0; i < seconds && !Cancel; i++) { if (Game.Find() != null) return true; Thread.Sleep(1000); }
            return false;
        }
        void Apply(Options o, bool running)
        {
            if (o.Power) Step("Power", () => ApplyPower(o));
            if (o.Nvidia) Step("Nvidia", ApplyNvidia);
            if (o.Windows) Step("Windows", ApplyWindows);
            if (o.Services) Step("Services", ApplyServices);
            if (o.Dvr) Step("Dvr", ApplyDvr);
            if (o.Fso) Step("Fso", ApplyFso);
            if (Video.Changes(o.Preset, o.Screen).Count > 0) Step("Video", () => running ? "– entra na próxima vez, o CS2 já está aberto" : ApplyVideo(o));
            if (o.Vibrance > 0) Step("Vibrance", () => { if (!Nvidia.Present()) return "– só funciona em placa NVIDIA"; int old = Vibrance.Get(); if (old == o.Vibrance) return "– já estava assim"; Push(new Undo("vibrance", "old", old.ToString(), "new", o.Vibrance.ToString())); Vibrance.Set(o.Vibrance); return "de " + old + "% para " + Vibrance.Get() + "%"; });
        }

        // ---------------------------------------------------------------- Medicao
        public class Score { public double Avg, Low; }
        /// Linha impressa pelo CS2 no fim do mapa de benchmark.
        public static Score ParseScore(string text)
        {
            var m = Regex.Matches(text, @"\[VProf\] FPS: Avg=([0-9.]+), P1=([0-9.]+)").Cast<Match>().LastOrDefault();
            if (m == null) return null;
            var c = System.Globalization.CultureInfo.InvariantCulture;
            return new Score { Avg = double.Parse(m.Groups[1].Value, c), Low = double.Parse(m.Groups[2].Value, c) };
        }
        /// Ordem alternada: cache quente nao favorece sempre o mesmo lado.
        public static bool[] Order(int runs) { return runs >= 4 ? new[] { false, true, true, false } : new[] { false, true }; }
        // ---------------------------------------------------------------- Uma por uma
        public class Trial { public string Id, Name; public Options O; }
        /// Cada otimizacao sozinha, contra tudo desligado.
        public static List<Trial> Trials(bool nvidia, bool pin, bool power, bool quiet, bool shared = false, bool flat = true)
        {
            var l = new List<Trial>();
            Action<bool, string, string, Action<Options>> add = (ok, id, name, set) => { if (!ok) return; var o = Options.None(); set(o); l.Add(new Trial { Id = id, Name = name, O = o }); };
            add(pin, "Affinity", "Núcleos do jogo, fixo", o => o.Affinity = true);
            add(pin, "Soft", "Núcleos do jogo, flexível", o => o.Affinity = o.Soft = true);
            add(pin, "AffinityT", "Fixo, com -threads", o => o.Affinity = o.Threads = true);
            add(pin, "SoftT", "Flexível, com -threads", o => o.Affinity = o.Soft = o.Threads = true);
            add(nvidia, "Nvidia", "Driver NVIDIA", o => o.Nvidia = true);
            add(power, "Power", "Energia no máximo", o => o.Power = true);
            add(shared, "PowerCap", "CPU até 3 GHz, sobra energia para o vídeo", o => o.Power = o.Cap = true);
            add(shared && flat, "PowerFlat", "CPU sem turbo, sobra energia para o vídeo", o => o.Power = o.Flat = true);
            add(quiet, "Background", "Afastar outros programas", o => o.Background = true);
            return l;
        }
        public static List<Trial> TrialsHere()
        {
            bool nv = Nvidia.Present(); if (nv) try { using (new Nvidia()) { } } catch { nv = false; }
            var cores = Cpu.Topology();
            return Trials(nv, Cpu.Reserved(cores).Count > 0, Cpu.SmallCache().Count == 0, Cpu.Quiet(cores).Count > 0, Checkup.Shared(), FlatWorth(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "~MHz", 0) as int? ?? 0));
        }
        /// Sem turbo a CPU fica no clock base. Com base baixa (5700U, 1,8 GHz) o FPS caiu 21%: nem vale testar. 0 = nao deu para ler.
        public static bool FlatWorth(int mhz) { return mhz == 0 || mhz >= 2500; }
        /// Segunda bateria: tela e Windows. full = o jogador ja usa tela cheia.
        public static List<Trial> TrialsWindows(bool full, bool stretch, bool dvr, bool calm)
        {
            var l = new List<Trial>();
            Action<bool, string, string, Action<Options>> add = (ok, id, name, set) => { if (!ok) return; var o = Options.None(); set(o); l.Add(new Trial { Id = id, Name = name, O = o }); };
            add(!full, "Full", "Tela cheia", o => o.Screen = "cheia");
            add(true, "Fso", full ? "Sem as otimizações de tela cheia" : "Tela cheia, sem as otimizações do Windows", o => { o.Fso = true; if (!full) o.Screen = "cheia"; });
            add(stretch, "Stretch", "4:3 esticada, 1280 x 960", o => o.Screen = "esticada");
            add(calm, "Calm", "Outros programas com menos prioridade", o => o.Calm = true);
            add(dvr, "Dvr", "Sem gravação da Game Bar", o => o.Dvr = true);
            add(true, "Services", "Pausar serviços", o => o.Services = true);
            return l;
        }
        public static List<Trial> TrialsWindowsHere()
        {
            string f = Game.VideoFile(), v = f == null ? null : File.ReadAllText(f);
            return TrialsWindows(v != null && Video.Get(v, "setting.fullscreen") == "1", !Video.Small(v) && Checkup.HasMode(Video.StretchW, Video.StretchH), WinReg.DvrOn(), true);
        }
        static readonly string[] Pins = { "Soft", "Affinity", "SoftT", "AffinityT" }; // da mais leve para a mais pesada
        /// O que vale medir de novo: o que ajudou. Se prender os nucleos ajudou de algum jeito, entram os quatro.
        public static List<Trial> Finalists(List<Trial> all, Report r)
        {
            var good = r.Items.Where(i => i.Result == "ajuda").Select(i => i.Id).ToList(); bool pin = good.Any(Pins.Contains); if (good.Contains("Fso")) good.Add("Full");
            return all.Where(t => Pins.Contains(t.Id) ? pin : good.Contains(t.Id)).ToList();
        }
        /// O melhor jeito de prender os nucleos, ou null. Uma opcao mais pesada so ganha se passar da margem.
        public static Verdict BestPin(Report r)
        {
            var l = Pins.Select(p => r.Items.FirstOrDefault(i => i.Id == p)).Where(v => v != null && v.Result == "ajuda").ToList();
            return l.Count == 0 ? null : l.First(v => v.Avg >= l.Max(x => x.Avg) - r.Margin);
        }
        static readonly string[] Powers = { "Power", "PowerCap", "PowerFlat" };
        /// O melhor jeito de usar a energia, ou null. Segurar a CPU so ganha se passar da margem.
        public static Verdict BestPower(Report r)
        {
            var l = Powers.Select(p => r.Items.FirstOrDefault(i => i.Id == p)).Where(v => v != null && v.Result == "ajuda").ToList();
            return l.Count == 0 ? null : l.First(v => v.Avg >= l.Max(x => x.Avg) - r.Margin);
        }
        // ---------------------------------------------------------------- O melhor para este PC
        static readonly string[] Alone = { "Nvidia", "Power", "Background", "Services", "Calm", "Dvr", "Fso" }; // o Id do teste e o nome da opcao
        /// Uma otimizacao ja testada: como esta (Was), como o teste manda ficar (On) e o resultado que decidiu.
        /// Tuned = continua ligada, so muda o jeito de prender os nucleos.
        public class Choice { public string Id; public bool Was, On, Tuned; public Verdict V; public bool Changes { get { return Was != On || Tuned; } } }
        static Verdict Found(string id, Report[] tests) { return tests.Where(r => r != null).SelectMany(r => r.Items).FirstOrDefault(i => i.Id == id); }
        /// O resultado que representa os nucleos: o melhor jeito, ou o que chegou mais perto se nenhum ajudou.
        public static Verdict Pin(Report r) { return r == null ? null : BestPin(r) ?? r.Items.Where(i => Pins.Contains(i.Id)).OrderByDescending(i => i.Avg).FirstOrDefault(); }
        public static bool Half(Report r) { return r != null && r.Items.Count < r.Of; }
        /// As opcoes do jogador com o que o teste decidiu: fica ligado so o que ajudou. O que nao foi testado nao muda.
        public static Options Best(Options now, params Report[] tests)
        {
            var o = now.Copy();
            foreach (var r in tests.Where(t => t != null))
            {
                Func<string, Verdict> helped = id => r.Items.FirstOrDefault(i => i.Id == id && i.Result == "ajuda");
                foreach (string id in Alone) if (r.Items.Any(i => i.Id == id)) typeof(Options).GetField(id).SetValue(o, helped(id) != null);
                if (r.Items.Any(i => Powers.Contains(i.Id))) { var e = BestPower(r); o.Power = e != null; o.Cap = e != null && e.Id == "PowerCap"; o.Flat = e != null && e.Id == "PowerFlat"; }
                if (Pin(r) != null)
                {
                    var p = BestPin(r); o.Affinity = p != null; o.Threads = p != null && p.Id.EndsWith("T"); if (p != null) o.Soft = p.Id.StartsWith("Soft");
                }
                var f = helped("Full"); var x = helped("Fso"); if (f == null && x == null) continue;
                if (o.Screen == "manter" && r.Items.Any(i => i.Id == "Full")) o.Screen = "cheia";
                if (f != null && x != null && x.Avg < f.Avg + r.Margin) o.Fso = false; // a tela cheia sozinha ja da o ganho
            }
            return o;
        }
        /// O que Best muda, item por item, para mostrar antes de aplicar.
        public static List<Choice> Plan(Options now, params Report[] tests)
        {
            var best = Best(now, tests); var l = new List<Choice>(); var pin = tests.Select(Pin).FirstOrDefault(v => v != null);
            if (pin != null) l.Add(new Choice { Id = "Affinity", Was = now.Affinity, On = best.Affinity, Tuned = now.Affinity && best.Affinity && (now.Soft != best.Soft || now.Threads != best.Threads), V = pin });
            var held = tests.Where(r => r != null).Select(BestPower).FirstOrDefault(v => v != null);
            foreach (string id in Alone) { var v = (id == "Power" ? held : null) ?? Found(id, tests); var f = typeof(Options).GetField(id); if (v != null) l.Add(new Choice { Id = id, Was = (bool)f.GetValue(now), On = (bool)f.GetValue(best), V = v, Tuned = id == "Power" && now.Power && best.Power && (now.Cap != best.Cap || now.Flat != best.Flat) }); }
            if (best.Screen != now.Screen) { var v = Found("Full", tests); l.Insert(pin == null ? 0 : 1, new Choice { Id = "Screen", On = true, V = v.Result == "ajuda" ? v : Found("Fso", tests) }); }
            return l;
        }
        /// O proximo passo do jogador. testar: nunca testou. usar: ha resultado que nao esta valendo. terminar: parou no meio. pronto: ja usa o melhor.
        public static string Next(Report ours, List<Choice> plan) { return plan.Any(c => c.Changes) ? "usar" : ours == null ? "testar" : Half(ours) ? "terminar" : "pronto"; }
        /// Os quatro jeitos de prender os nucleos viram uma linha so.
        public static List<Verdict> Short(Report r)
        {
            var p = Pin(r); var l = r.Items.Where(i => !Pins.Contains(i.Id)).ToList();
            if (p != null) l.Insert(0, new Verdict { Id = p.Id, Name = "Núcleos só para o jogo", Result = p.Result, Avg = p.Avg, Low = p.Low }); return l;
        }
        /// Resultado novo por cima do antigo. Itens que nao existem mais saem.
        public static Report Merge(Report old, Report now, List<Trial> all)
        {
            var items = all.Select(t => now.Items.FirstOrDefault(i => i.Id == t.Id) ?? (old == null ? null : old.Items.FirstOrDefault(i => i.Id == t.Id))).Where(v => v != null).ToList();
            return new Report { When = now.When, Base = now.Base, BaseLow = now.BaseLow, Margin = now.Margin, MarginLow = now.MarginLow, Items = items, Of = all.Count };
        }
        public class Verdict { public string Id, Name, Result; public double Avg, Low; }
        public class Report { public string When; public double Base, BaseLow, Margin, MarginLow; public int Of; public List<Verdict> Items = new List<Verdict>(); } // Of = quantas deviam ser testadas. 0 = versao antiga, que nao guardava
        /// bases tem uma corrida a mais que tests: base, teste, base, teste, base. Cada teste e comparado com as duas bases
        /// vizinhas, e a margem sai do quanto as proprias bases variam entre si.
        public static Report Judge(List<Trial> trials, List<Score> bases, List<Score> tests)
        {
            var r = new Report { Base = bases.Average(b => b.Avg), BaseLow = bases.Average(b => b.Low), Margin = Noise(bases.Select(b => b.Avg).ToList(), 1.5), MarginLow = Noise(bases.Select(b => b.Low).ToList(), 3) };
            for (int i = 0; i < tests.Count; i++)
            {
                double a = (tests[i].Avg / ((bases[i].Avg + bases[i + 1].Avg) / 2) - 1) * 100, l = (tests[i].Low / ((bases[i].Low + bases[i + 1].Low) / 2) - 1) * 100;
                bool up = a > r.Margin || l > r.MarginLow, down = a < -r.Margin || l < -r.MarginLow;
                r.Items.Add(new Verdict { Id = trials[i].Id, Name = trials[i].Name, Avg = a, Low = l, Result = up && down ? "misto" : up ? "ajuda" : down ? "piora" : "igual" });
            }
            return r;
        }
        /// Margem de 95% em %, pela diferenca de cada base para a media das vizinhas (mesma variancia do teste). Nunca menor que floor.
        static double Noise(List<double> b, double floor)
        {
            var d = Enumerable.Range(1, Math.Max(0, b.Count - 2)).Select(i => (b[i] / ((b[i - 1] + b[i + 1]) / 2) - 1) * 100).ToList();
            if (d.Count == 0) return Math.Max(floor, 5);
            double[] t = { 12.7, 4.3, 3.18, 2.78, 2.57, 2.45, 2.36, 2.31 };
            return Math.Max(floor, t[Math.Min(d.Count, t.Length) - 1] * Math.Sqrt(d.Average(x => x * x)));
        }
        /// running(feitas, total, nome); partial(resultado ate agora).
        public void Suite(List<Trial> trials, Action<int, int, string> running, Action<Report> partial)
        {
            Begin();
            try
            {
                if (Game.Find() != null) throw new Exception("feche o CS2 antes de medir");
                int total = trials.Count * 2 + 2, n = 0; var bases = new List<Score>(); var tests = new List<Score>();
                Func<string, Options, Score> go = (name, o) => { running(n++, total, name); Say("Corrida " + n + " de " + total + ": " + name); var s = Measure(o); if (s != null) Say("✓ " + Math.Round(s.Avg) + " FPS, 1% pior " + Math.Round(s.Low)); return s; };
                if (go("Aquecimento, não conta", Options.None()) == null) return;
                var b = go("Tudo desligado", Options.None()); if (b == null) return; bases.Add(b);
                foreach (var t in trials)
                {
                    var x = go(t.Name, t.O); if (x == null) return;
                    b = go("Tudo desligado", Options.None()); if (b == null) return;
                    tests.Add(x); bases.Add(b); partial(Judge(trials, bases, tests));
                }
            }
            catch (Exception e) { Say("✕ Medição: " + e.Message); }
            finally { Restore(); Active = false; }
        }
        /// So corridas sem otimizacao, para comparar antes e depois do pacote Windows. null = nao terminou.
        public List<Score> Sample(int runs, Action<int> started)
        {
            Begin(); var l = new List<Score>();
            try
            {
                if (Game.Find() != null) throw new Exception("feche o CS2 antes de medir");
                for (int i = 0; i <= runs; i++)
                {
                    started(i); Say(i == 0 ? "Aquecimento, não conta" : "Corrida " + i + " de " + runs);
                    var s = Measure(Options.None()); if (s == null) return null;
                    if (i > 0) { l.Add(s); Say("✓ " + Math.Round(s.Avg) + " FPS, 1% pior " + Math.Round(s.Low)); }
                }
                return l;
            }
            catch (Exception e) { Say("✕ Medição: " + e.Message); return null; }
            finally { Restore(); Active = false; }
        }
        /// O lado "sem otimizacao". Se o preset escolhido pesa mais que os graficos do jogador, ele entra dos dois lados:
        /// senao o custo da imagem melhor esconde o ganho das otimizacoes.
        public static Options Plain(Options o, string video)
        {
            var p = Options.None(); if (video != null && Video.Heavier(video, o.Preset)) p.Preset = o.Preset; return p;
        }
        /// started(corrida) e measured(corrida, resultado) avisam a tela. Corrida -1 = aquecimento.
        public void Benchmark(Options o, int runs, Action<int> started, Action<int, Score> measured)
        {
            Begin();
            try
            {
                if (Game.Find() != null) throw new Exception("feche o CS2 antes de medir");
                var order = Order(runs); string f = Game.VideoFile(); var plain = Plain(o, f == null ? null : File.ReadAllText(f));
                if (plain.Preset != "manter") Say("O gráfico escolhido pesa mais que o seu, então entra nos dois lados da comparação.");
                for (int i = 0; i < order.Length; i++)
                {
                    if (i == 0 && runs >= 4) { started(-1); Say("Aquecimento, não conta"); if (Measure(plain) == null) return; }
                    started(i);
                    Say("Corrida " + (i + 1) + ", " + (order[i] ? "com otimização" : "sem otimização"));
                    var s = Measure(order[i] ? o : plain);
                    if (s == null) return;
                    Say("✓ Corrida " + (i + 1) + ": " + Math.Round(s.Avg) + " FPS, 1% pior " + Math.Round(s.Low));
                    measured(i, s);
                }
            }
            catch (Exception e) { Say("✕ Medição: " + e.Message); }
            finally { Restore(); Active = false; }
        }
        /// Repete uma vez se a corrida nao valeu. null = desistir.
        Score Measure(Options o)
        {
            for (int i = 0; i < 2 && !Cancel; i++)
            {
                lostFocus = false; var s = MeasureOnce(o);
                if (s != null || !lostFocus) return s;
                Say(i == 0 ? "✕ O CS2 perdeu o foco e a corrida não vale. Repetindo." : "✕ O CS2 perdeu o foco de novo. Deixe o PC parado durante a medição.");
            }
            return null;
        }
        bool lostFocus;
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        static bool GameInFront()
        {
            int pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            var g = Game.Find(); return g != null && g.Id == pid;
        }
        Score MeasureOnce(Options o)
        {
            var cores = Cpu.Topology(); var reserved = Cpu.Reserved(cores);
            string csgo = Path.GetFullPath(Path.Combine(Game.Exe(), @"..\..\..\csgo"));
            string cfg = Path.Combine(csgo, @"cfg\rage_benchmark.cfg"), log = Path.Combine(csgo, "console.log"), old = Path.Combine(csgo, "console.antes-do-rage.log");
            // O +fps_max 0 fica salvo na conta: guardar os arquivos para devolver o valor do jogador.
            foreach (string f in Game.ConvarFiles().Concat(new[] { Game.VideoFile() }).Where(x => x != null)) Push(new Undo("file", "path", f, "content", Convert.ToBase64String(File.ReadAllBytes(f))));
            Apply(o, false);
            if (File.Exists(log)) { File.Delete(old); File.Move(log, old); }
            File.WriteAllText(cfg, "r_drawworld true\nmap_workshop " + Game.BenchMap + " de_dust2\n");
            Score result = null;
            try
            {
                Game.Launch(Game.Args(Game.UserOptions(), "-novid -condebug +fps_max 0 +exec rage_benchmark", o.Threads && reserved.Count > 0 ? Cpu.Threads(cores, reserved) : 0));
                if (!WaitGame(180)) { Say(Cancel ? "Medição cancelada." : "✕ O CS2 não abriu. Abra a Steam e tente de novo."); return null; }
                var limit = DateTime.Now.AddMinutes(7);
                bool seen = false; int away = 0;
                Func<bool> done = () =>
                {
                    if (GameInFront()) { seen = true; away = 0; } else if (seen && ++away >= 5) { lostFocus = true; return true; }
                    if (File.Exists(log))
                        using (var r = new StreamReader(new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))) result = ParseScore(r.ReadToEnd());
                    return result != null || DateTime.Now > limit;
                };
                Watch(o, cores, reserved, done);
                if (result == null && !lostFocus) Say(Cancel ? "Medição cancelada." : "✕ O mapa não informou o FPS. Tente de novo sem trocar de janela.");
            }
            finally
            {
                for (int i = 0; i < 20 && Game.Find() != null; i++) { try { Game.Find().Kill(); } catch { } Thread.Sleep(500); }
                try { File.Delete(cfg); } catch { }
            }
            Restore();
            return result;
        }

        void Watch(Options o, List<Core> cores, List<int> reserved, Func<bool> done)
        {
            long mask = Cpu.GameMask(cores, reserved);
            var ids = Background.SetIds();
            var quiet = Cpu.Quiet(cores);
            if (o.Affinity && reserved.Count == 0) Done("Affinity", "– esta CPU tem poucos núcleos, o jogo usa todos");
            if (o.Background && quiet.Count == 0) Done("Background", "– sem núcleos livres para separar");
            var mine = cores.SelectMany(c => c.Logical).Where(l => !reserved.Contains(l)).ToList();
            bool pinned = false; int announced = 0;
            for (int tick = 0; !Cancel; tick++)
            {
                var game = Game.Find();
                if (game == null || done != null && done()) return;
                if (o.Affinity && reserved.Count > 0)
                    try
                    {
                        if (o.Soft)
                        {
                            if (!pinned)
                            {
                                if (!Background.Assign(game.Id, mine.Where(ids.ContainsKey).Select(l => ids[l]).ToArray()) || Background.Count(game.Id) <= 0) throw new Exception("o Windows recusou os CPU Sets");
                                softGame = game.Id;
                            }
                        }
                        else if ((long)game.ProcessorAffinity != mask) { game.ProcessorAffinity = (IntPtr)mask; pinnedGame = true; }
                        if (!pinned) { pinned = true; Done("Affinity", "CS2 nos threads " + string.Join(", ", mine)); }
                    }
                    catch (Exception e) { if (tick == 0) { Say("✕ Affinity: " + e.Message); Progress("Affinity", "fail", "O anti-cheat ou o Windows não deixou"); } }
                if (o.Background && quiet.Count > 0 && tick % 5 == 0)
                {
                    // So usa a lista grande se o jogo ficou mesmo fora dela.
                    var sets = (pinned ? reserved : quiet).Where(ids.ContainsKey).Select(l => ids[l]).ToArray();
                    foreach (var p in Background.Candidates())
                        if (!moved.Contains(p.Id) && Background.Count(p.Id) == 0 && Background.Assign(p.Id, sets)) moved.Add(p.Id);
                    if (moved.Count > announced && announced == 0) Done("Background", moved.Count + " processos afastados do CS2");
                    announced = moved.Count;
                }
                if (o.Calm && tick % 5 == 0)
                {
                    int had = calmed.Count;
                    foreach (var p in Background.Candidates()) if (!calmed.Contains(p.Id) && Background.Calm(p)) calmed.Add(p.Id);
                    if (had == 0 && calmed.Count > 0) Done("Calm", calmed.Count + " programas com menos prioridade");
                }
                Thread.Sleep(1000);
            }
        }

        string ApplyDvr()
        {
            if (!WinReg.DvrOn()) return "– já estava desligada";
            foreach (var d in WinReg.Dvr)
                using (var k = Registry.CurrentUser.CreateSubKey(d[0]))
                {
                    object v = k.GetValue(d[1]); Push(new Undo("dvr", "key", d[0], "name", d[1], "old", v is int ? v.ToString() : null));
                    k.SetValue(d[1], 0, RegistryValueKind.DWord);
                }
            return "gravação desligada";
        }
        string ApplyFso()
        {
            string exe = Game.Exe(); if (exe == null) throw new Exception("CS2 não encontrado");
            string v = WinReg.FsoValue(GetUser(WinReg.Layers, exe)); if (v == null) return "– já estavam desligadas";
            SetUser(WinReg.Layers, exe, v); return "desligadas só no CS2";
        }
        string ApplyPower(Options o)
        {
            bool hold = (o.Cap || o.Flat) && Checkup.Shared();
            if (!hold && Cpu.SmallCache().Count > 0) return "– este Ryzen X3D rende mais no plano do Windows";
            string before = Power.Active();
            if (before == null) throw new Exception("plano ativo desconhecido");
            Push(new Undo("power", "guid", before));
            int n = 0; if (hold) Power.Hold(before == Power.Guid ? Power.Balanced : before, o.Flat); else n = Power.Create();
            Power.Activate(Power.Guid);
            if (Power.Active() != Power.Guid) throw new Exception("o Windows não trocou de plano");
            return hold ? (o.Flat ? "CPU sem turbo" : "CPU até 3 GHz") + ", sobra energia para o vídeo" : "plano ativo, " + n + " ajustes";
        }
        string ApplyNvidia()
        {
            if (!Nvidia.Present()) return "– este PC não tem placa NVIDIA";
            using (var nv = new Nvidia())
            {
                var u = new Undo("nvidia");
                string v = Game.VideoFile(); bool vsync = v != null && Video.Get(File.ReadAllText(v), "setting.mat_vsync") == "1"; // quem joga com V-Sync continua com ele
                foreach (var t in Nvidia.Table.Where(x => !vsync || !Nvidia.IsVsync((uint)x[0]))) try { u.Data[((uint)t[0]).ToString()] = nv.Read((uint)t[0]); } catch { }
                Push(u);
                int n = u.Data.Keys.Count(k => nv.Write(uint.Parse(k), (uint)Nvidia.Table.First(t => (uint)t[0] == uint.Parse(k))[1]));
                nv.Save();
                if (n == 0) throw new Exception("o driver recusou os ajustes");
                // Sessao nova: le o que ficou gravado de verdade
                using (var check = new Nvidia()) n = u.Data.Keys.Count(k => check.Read(uint.Parse(k)) == "=" + Nvidia.Table.First(t => (uint)t[0] == uint.Parse(k))[1]);
                if (n == 0) throw new Exception("o driver não guardou os ajustes");
                return n + " de " + u.Data.Count + " ajustes conferidos";
            }
        }
        string ApplyWindows()
        {
            string exe = Game.Exe();
            if (exe == null) throw new Exception("CS2 não encontrado");
            SetUser(WinReg.Gpu, exe, WinReg.GpuValue(GetUser(WinReg.Gpu, exe)));
            string dpi = WinReg.DpiValue(GetUser(WinReg.Layers, exe));
            if (dpi != null) SetUser(WinReg.Layers, exe, dpi);
            if (GetUser(WinReg.Gpu, exe) != WinReg.GpuValue(GetUser(WinReg.Gpu, exe))) throw new Exception("o Windows não guardou a preferência");
            return "placa principal e DPI nativo";
        }
        static string GetUser(string key, string name) { using (var k = Registry.CurrentUser.OpenSubKey(key)) return k == null ? null : k.GetValue(name) as string; }
        void SetUser(string key, string name, string value)
        {
            Push(new Undo("reg", "key", key, "name", name, "old", GetUser(key, name)));
            using (var k = Registry.CurrentUser.CreateSubKey(key)) k.SetValue(name, value);
        }
        string ApplyServices()
        {
            int n = 0;
            foreach (string s in ServiceList)
                try
                {
                    using (var c = new ServiceController(s)) if (c.Status == ServiceControllerStatus.Running)
                    {
                        Push(new Undo("service", "name", s));
                        c.Stop(); c.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20)); n++;
                    }
                }
                catch (Exception e) { Say("✕ " + s + ": " + e.Message); }
            return n == 0 ? "– nenhum estava rodando" : n + " pausados";
        }
        string ApplyVideo(Options o)
        {
            string f = Game.VideoFile();
            if (f == null) throw new Exception("configuração de vídeo não encontrada. Abra o CS2 uma vez");
            if (o.Screen == "esticada" && !Video.Small(File.ReadAllText(f)) && !Checkup.HasMode(Video.StretchW, Video.StretchH)) throw new Exception("o monitor não aceita " + Video.StretchW + " x " + Video.StretchH);
            string text = File.ReadAllText(f), next = text;
            var u = new Undo("video", "@path", f);
            foreach (var kv in Video.Changes(text, o.Preset, o.Screen))
            {
                u.Data[kv.Key] = Video.Get(text, kv.Key) + "|" + kv.Value;
                next = Video.Set(next, kv.Key, kv.Value);
            }
            if (next == text) return "– já estava assim";
            Push(u);
            WriteText(f, next);
            return (u.Data.Count - 1) + " opções mudadas";
        }
        static void WriteText(string f, string text)
        {
            var a = File.GetAttributes(f);
            if ((a & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, a & ~FileAttributes.ReadOnly);
            File.WriteAllText(f, text, new UTF8Encoding(false));
            if ((a & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, a);
        }

        public void Restore()
        {
            lock (gate)
            {
                foreach (int pid in moved) Background.Assign(pid, null);
                moved.Clear();
                foreach (int pid in calmed) Background.Uncalm(pid);
                calmed.Clear();
                var game = Game.Find();
                if (game != null && softGame == game.Id) Background.Assign(softGame, null);
                softGame = 0;
                if (game != null && pinnedGame) try { game.ProcessorAffinity = Process.GetCurrentProcess().ProcessorAffinity; } catch { }
                pinnedGame = false;
                var failed = new List<Undo>();
                for (int i = journal.Count - 1; i >= 0; i--)
                    try { Revert(journal[i]); }
                    catch (Exception e) { failed.Insert(0, journal[i]); Say("✕ Desfazer " + journal[i].Type + ": " + e.Message); }
                int done = journal.Count - failed.Count;
                if (journal.Count > 0) Progress("Restore", failed.Count == 0 ? "ok" : "fail", failed.Count == 0 ? done + " mudanças desfeitas" : failed.Count + " ainda por desfazer");
                journal = failed; SaveJournal();
                Say(failed.Count == 0 ? "Tudo desfeito (" + done + " mudanças)." : failed.Count + " mudanças ainda por desfazer. Use Desfazer tudo.");
            }
        }
        void Revert(Undo u)
        {
            switch (u.Type)
            {
                case "power":
                    if (Power.Active() == Power.Guid) Power.Activate(u.Get("guid"));
                    Power.Delete(); break;
                case "nvidia":
                    using (var nv = new Nvidia())
                    {
                        foreach (var kv in u.Data) { uint id = uint.Parse(kv.Key); if (Nvidia.Known(id)) nv.Revert(id, kv.Value); }
                        nv.Save();
                    }
                    break;
                case "reg":
                    if (u.Get("key") != WinReg.Gpu && u.Get("key") != WinReg.Layers) break;
                    using (var k = Registry.CurrentUser.CreateSubKey(u.Get("key")))
                        if (u.Get("old") == null) k.DeleteValue(u.Get("name"), false); else k.SetValue(u.Get("name"), u.Get("old"));
                    break;
                case "service":
                    if (!ServiceList.Contains(u.Get("name"))) break;
                    using (var c = new ServiceController(u.Get("name"))) if (c.Status == ServiceControllerStatus.Stopped) c.Start();
                    break;
                case "dvr":
                    if (!WinReg.Dvr.Any(d => d[0] == u.Get("key") && d[1] == u.Get("name"))) break;
                    using (var k = Registry.CurrentUser.CreateSubKey(u.Get("key")))
                        if (u.Get("old") == null) k.DeleteValue(u.Get("name"), false); else k.SetValue(u.Get("name"), int.Parse(u.Get("old")), RegistryValueKind.DWord);
                    break;
                case "vibrance":
                    if (Vibrance.Get() == int.Parse(u.Get("new"))) Vibrance.Set(int.Parse(u.Get("old"))); break;
                case "file":
                    string path = u.Get("path");
                    if (!Game.ConvarFiles().Concat(new[] { Game.VideoFile() }).Contains(path, StringComparer.OrdinalIgnoreCase)) break;
                    if (Game.Find() != null) throw new Exception("feche o CS2 para devolver as configs");
                    File.WriteAllBytes(path, Convert.FromBase64String(u.Get("content")));
                    break;
                case "cfg":
                    if (!Train.OurFile(u.Get("name"))) break;
                    string c_ = Path.Combine(Game.CfgDir(), u.Get("name")); if (!File.Exists(c_) || !Nades.OurGuide(u.Get("name")) && File.ReadAllText(c_) != u.Get("new")) break; // o jogador mexeu: fica o dele
                    if (u.Get("old") == null) File.Delete(c_); else File.WriteAllText(c_, u.Get("old"));
                    break;
                case "video":
                    string f = u.Get("@path");
                    if (!f.EndsWith(@"\730\local\cfg\cs2_video.txt", StringComparison.OrdinalIgnoreCase) || !File.Exists(f)) break;
                    if (Game.Find() != null) throw new Exception("feche o CS2 para devolver o vídeo");
                    string text = File.ReadAllText(f), next = text;
                    foreach (var kv in u.Data.Where(d => d.Key != "@path"))
                    {
                        var v = kv.Value.Split('|');
                        if (Video.Get(next, kv.Key) == v[1]) next = Video.Set(next, kv.Key, v[0]); // preserva o que mudou dentro do jogo
                    }
                    if (next != text) WriteText(f, next);
                    break;
            }
        }

        /// Ponto de restauracao do Windows. Ele so cria um a cada 24 h, por isso confere se apareceu.
        public void RestorePoint()
        {
            var scope = new System.Management.ManagementScope(@"\\.\root\default");
            Func<int> count = () => { using (var s = new System.Management.ManagementObjectSearcher(scope, new System.Management.ObjectQuery("SELECT SequenceNumber FROM SystemRestore"))) return s.Get().Count; };
            int before = count();
            using (var c = new System.Management.ManagementClass(scope, new System.Management.ManagementPath("SystemRestore"), null))
            {
                int r = Convert.ToInt32(c.InvokeMethod("CreateRestorePoint", new object[] { "RAGE CLIENT", 12, 100 }));
                if (r != 0) throw new Exception(r == 1058 ? "A Proteção do Sistema está desligada no Windows." : "O Windows não criou o ponto, erro " + r + ".");
            }
            if (count() <= before) throw new Exception("O Windows já tem um ponto das últimas 24 horas e não criou outro.");
            Say("✓ Ponto de restauração criado.");
        }

        /// Mesmas pastas que o cliente original limpava.
        public void ClearShaders()
        {
            if (Game.Find() != null) { Say("– Feche o CS2 antes de limpar os shaders."); return; }
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string low = Path.Combine(Path.GetDirectoryName(local), "LocalLow"), exe = Game.Exe();
            var dirs = new[] { "D3DSCache", @"NVIDIA\GLCache", @"NVIDIA\DXCache", @"AMD\DxCache", @"AMD\DxcCache", @"AMD\GLCache", @"AMD\VkCache", @"Intel\ShaderCache" }
                .Select(d => Path.Combine(local, d)).Concat(new[] { "DXCache", "GLCache" }.Select(d => Path.Combine(low, @"NVIDIA\PerDriverVersion", d))).ToList();
            if (exe != null)
            {
                string game = Path.GetFullPath(Path.Combine(exe, @"..\..\..\..")), apps = Path.GetFullPath(Path.Combine(game, @"..\.."));
                dirs.Add(Path.Combine(apps, @"shadercache\730")); dirs.Add(Path.Combine(game, @"game\csgo\shadercache"));
            }
            long bytes = 0; int kept = 0;
            foreach (string d in dirs.Where(Directory.Exists))
                foreach (string f in Directory.GetFiles(d, "*", SearchOption.AllDirectories))
                    try { long n = new FileInfo(f).Length; File.Delete(f); bytes += n; } catch { kept++; }
            Say("✓ Shaders limpos: " + bytes / 1048576 + " MB" + (kept > 0 ? " (" + kept + " arquivos em uso ficaram)" : "") + ". A primeira partida pode engasgar.");
        }
    }
}
