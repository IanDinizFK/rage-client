using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Rage
{
    /// Arquivo que o jogador salva e manda por conta propria para ajudar o projeto. So le o PC e nao envia nada.
    /// Regra: so entra o que esta em lista conhecida (docs/DADOS-EXPORTADOS.md). A limpeza do texto e a segunda barreira.
    public static class Export
    {
        public class Input
        {
            public string Version; public Options Options; public List<Measure> History;
            public Engine.Report Each, EachWindows; public List<GameMatch> Games; public Deep.State Package;
            public string Note; // texto livre do jogador
        }
        const int Format = 1; // aumentar quando um campo mudar de nome ou de sentido
        const string Gone = "[removido]";
        public static string FileName(DateTime now) { return "rage-client-dados-" + now.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture) + ".json"; }

        /// Bloqueia por alguns segundos. Chamar numa thread de fundo.
        public static string Build(Input i)
        {
            i = i ?? new Input(); var now = DateTime.Now;
            var d = D(
                "leiaMe", "Dados de teste do RAGE CLIENT. O app não enviou nada: você escolhe se quer mandar este arquivo. Confira antes de publicar.",
                "formato", Format, "versaoDoApp", i.Version, "gerado", now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                "recado", Try(() => Note(i.Note, i.Options == null ? null : i.Options.Server)),
                "pc", D("processador", Try(Processor), "placas", Try(Cards), "memoria", Try(Memory), "sistema", Try(Os), "energia", Try(Plan)),
                "raioX", null, "monitores", null,
                "ajustesDoWindows", Try(Tweaks), "driverNvidia", Try(Driver), "cs2", Try(Cs2),
                "opcoesDoApp", Try(() => Choices(i.Options)),
                "medicoes", Try(() => (i.History ?? new List<Measure>()).Where(m => m != null).Select(m => Quick(m, now)).ToList()),
                "umaPorUma", Try(() => Report(i.Each, now)), "telaEWindows", Try(() => Report(i.EachWindows, now)),
                "partidas", Try(() => (i.Games ?? new List<GameMatch>()).Where(g => g != null).Select(g => (object)D("haHoras", Ago(g.When, now), "minutos", g.Minutes, "fps", N(g.Avg), "pior1", N(g.Low), "engasgosGrandes", g.Big, "engasgosPequenos", g.Small, "suspeito", Suspect(g.Suspect))).ToList()),
                "pacoteWindows", Try(() => Package(i.Package, now)));
            List<Check> checks = null; var x = Try(() => { checks = Checkup.Run(); return Xray(checks); });
            d["raioX"] = x; d["monitores"] = checks == null ? x : Try(() => Screens(checks));
            return Indent(new JavaScriptSerializer().Serialize(Clean(d, Names())));
        }

        // ------------------------------------------------------------ Pecas
        static Dictionary<string, object> D(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }
        /// O texto do erro pode ter caminho ou nome: fica so o tipo.
        static object Try(Func<object> f) { try { return f(); } catch (Exception e) { return Unread(e.GetType().Name); } }
        static object Unread(string why) { return D("naoDeuParaLer", why); }
        static object N(double v) { return double.IsNaN(v) || double.IsInfinity(v) ? null : (object)Math.Round(v, 2); }
        /// Horas antes da exportacao: da a ordem das coisas sem mostrar relogio nem fuso.
        static object Ago(string when, DateTime now)
        {
            DateTime t; if (!DateTime.TryParse(when, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out t)) return null;
            return Math.Round((now - (t.Kind == DateTimeKind.Utc ? t.ToLocalTime() : t)).TotalHours, 1);
        }
        static List<ManagementBaseObject> Wmi(string query, string scope = @"root\cimv2") { using (var s = new ManagementObjectSearcher(scope, query)) return s.Get().Cast<ManagementBaseObject>().ToList(); }
        static object Machine(string key, string name) { return Registry.GetValue(@"HKEY_LOCAL_MACHINE\" + key, name, null); }
        static string Match(object text, string pattern) { var m = Regex.Match(Convert.ToString(text), pattern, RegexOptions.IgnoreCase); return m.Success ? m.Groups[m.Groups.Count - 1].Value : null; }

        // ------------------------------------------------------------ PC
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetLogicalProcessorInformationEx(int rel, IntPtr buf, ref int len);
        static object Processor()
        {
            var cores = Cpu.Topology(); var reserved = Cpu.Reserved(cores);
            return D("modelo", Cpu.Model(), "nucleos", cores.Count, "threads", cores.Sum(c => c.Logical.Count),
                "classes", cores.GroupBy(c => c.Efficiency).OrderByDescending(g => g.Key).Select(g => D("classe", g.Key, "nucleos", g.Count(), "threads", g.Sum(c => c.Logical.Count))).ToList(),
                "blocosL3", Try(L3), "threadsForaDoJogo", string.Join(",", reserved), "threadsCalmos", string.Join(",", Cpu.Quiet(cores)), "opcaoThreads", Cpu.Threads(cores, reserved));
        }
        /// Mesma leitura de Cpu.SmallCache, com o tamanho de cada bloco.
        static object L3()
        {
            var l = new List<object>(); int len = 0; GetLogicalProcessorInformationEx(2, IntPtr.Zero, ref len); if (len == 0) return l;
            IntPtr p = Marshal.AllocHGlobal(len);
            try
            {
                if (GetLogicalProcessorInformationEx(2, p, ref len))
                    for (int o = 0; o < len; o += Marshal.ReadInt32(p, o + 4))
                        if (Marshal.ReadByte(p, o + 8) == 3) { ulong mask = (ulong)Marshal.ReadInt64(p, o + 40); l.Add(D("mb", (uint)Marshal.ReadInt32(p, o + 12) >> 20, "threads", Enumerable.Range(0, 64).Count(b => (mask >> b & 1) == 1))); }
            }
            finally { Marshal.FreeHGlobal(p); }
            return l;
        }
        /// Placa virtual entrega qual programa a criou, por isso so passam os fabricantes de verdade.
        public static string Card(string name) { return Regex.IsMatch(name ?? "", @"^(NVIDIA|GeForce|AMD|ATI|Radeon|Intel|Qualcomm|Microsoft Basic)\b", RegexOptions.IgnoreCase) ? name.Trim() : "Outra, talvez virtual"; }
        static object Cards()
        {
            var smi = new List<string[]>(); try { smi = Smi(); } catch { }
            return Wmi("SELECT Name,DriverVersion,DriverDate FROM Win32_VideoController").Select(x =>
            {
                string name = Convert.ToString(x["Name"]).Trim(), date = Convert.ToString(x["DriverDate"]);
                var d = D("nome", Card(name), "memoriaGb", Try(() => Vram(name)), "driver", Match(x["DriverVersion"], @"^[\d.]+$"), "driverDe", date.Length < 8 ? null : date.Substring(0, 4) + "-" + date.Substring(4, 2) + "-" + date.Substring(6, 2));
                var s = smi.FirstOrDefault(f => f[0] == name);
                if (s != null) { d["driverNvidia"] = Match(s[1], @"^[\d.]+$"); d["limiteWatts"] = Figure(s[2]); d["pcieLinhas"] = Figure(s[3]); d["pcieLinhasMax"] = Figure(s[4]); d["pcieGeracaoMax"] = Figure(s[5]); }
                return d;
            }).ToList();
        }
        static object Figure(string s) { double v; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? N(v) : null; }
        internal static object Vram(string card)
        {
            using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                foreach (string n in k.GetSubKeyNames().Where(n => Regex.IsMatch(n, @"^\d{4}$")))
                    using (var c = k.OpenSubKey(n)) { object v = c.GetValue("HardwareInformation.qwMemorySize"); if (v is long && Convert.ToString(c.GetValue("DriverDesc")).Trim() == card) return Math.Round((long)v / 1073741824.0, 1); }
            return null;
        }
        static List<string[]> Smi()
        {
            string exe = Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe"); if (!File.Exists(exe)) return new List<string[]>();
            using (var p = Process.Start(new ProcessStartInfo(exe, "--query-gpu=name,driver_version,power.limit,pcie.link.width.current,pcie.link.width.max,pcie.link.gen.max --format=csv,noheader,nounits") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
            {
                var read = p.StandardOutput.ReadToEndAsync(); if (!read.Wait(5000)) { try { p.Kill(); } catch { } return new List<string[]>(); }
                return read.Result.Split('\n').Select(l => l.Split(',').Select(f => f.Trim()).ToArray()).Where(f => f.Length == 6).ToList();
            }
        }
        static object Memory()
        {
            var types = new Dictionary<int, string> { { 24, "DDR3" }, { 26, "DDR4" }, { 30, "LPDDR4" }, { 34, "DDR5" }, { 35, "LPDDR5" } };
            var m = Wmi("SELECT Capacity,Speed,ConfiguredClockSpeed,PartNumber,SMBIOSMemoryType,DeviceLocator,BankLabel FROM Win32_PhysicalMemory");
            return D("totalGb", m.Sum(x => Convert.ToInt64(x["Capacity"])) >> 30, "pentes", m.Select(x =>
            {
                string type; types.TryGetValue(Convert.ToInt32(x["SMBIOSMemoryType"] ?? 0), out type); int rated = Checkup.PartSpeed(Convert.ToString(x["PartNumber"]));
                return D("gb", Convert.ToInt64(x["Capacity"]) >> 30, "tipo", type, "mts", x["ConfiguredClockSpeed"], "mtsInformado", x["Speed"], "mtsNoCodigo", rated == 0 ? null : (object)rated, "canal", Match(x["BankLabel"] + " " + x["DeviceLocator"], @"channel\s*-?([A-H]|\d)\b"));
            }).ToList());
        }
        static object Os()
        {
            const string key = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion"; object laptop = Try(() => Convert.ToInt32(Wmi("SELECT PCSystemType FROM Win32_ComputerSystem").First()["PCSystemType"]) == 2);
            var d = D("windows", Match(Machine(key, "CurrentBuildNumber"), @"^\d+$") + "." + Match(Machine(key, "UBR"), @"^\d+$"), "versao", Match(Machine(key, "DisplayVersion"), @"^\w{4}$"), "notebook", laptop, "ligadoHaHoras", Math.Round((DateTime.UtcNow - Deep.Boot()).TotalHours, 1));
            if (true.Equals(laptop)) d["naTomada"] = Try(() => Wmi("SELECT BatteryStatus FROM Win32_Battery").All(b => Convert.ToInt32(b["BatteryStatus"]) != 1));
            return d;
        }
        static readonly string[] Plans = { "Equilibrado", "Balanced", "Alto desempenho", "High performance", "Economia de energia", "Power saver", "Desempenho Máximo", "Ultimate Performance", "AMD Ryzen Balanced", "AMD Ryzen High Performance", "Bitsum Highest Performance", "RAGE CLIENT" };
        static string OneOf(string[] known, string v, string other) { return known.FirstOrDefault(k => k.Equals(v ?? "", StringComparison.OrdinalIgnoreCase)) ?? other; }
        static object Plan()
        {
            string over = Convert.ToString(Machine(@"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes", "ActiveOverlayAcPowerScheme")); // o "modo de energia" do Windows 11
            return D("plano", OneOf(Plans, Power.Name(), "Outro plano"), "modo", over == "" ? "Padrão" : over.StartsWith("ded574b5") ? "Melhor desempenho" : over.StartsWith("961cc777") ? "Economia" : over.StartsWith("00000000") ? "Equilibrado" : "Outro");
        }

        // ------------------------------------------------------------ Raio-X e ajustes
        static readonly string[] Plain = { "Memória", "Quantidade de memória", "Placa de vídeo", "Memória do vídeo integrado", "Driver de vídeo", "Resizable BAR", "Agendamento de GPU (HAGS)", "Modo de Jogo", "Gravação em segundo plano", "Programas que abrem com o Windows", "Espaço no disco do CS2",
            "Modo de tela", "NVIDIA Reflex", "Opção -threads", "Opções sem efeito no FPS", "Programas de terceiros", "Instalação", "VBS", "Integridade da memória" };
        static readonly string[] Unrelated = { "TPM 2.0", "Secure Boot", "Windows", "Monitor principal", "Outro monitor" }; // nao mexe com FPS, ou ja esta em outro campo
        /// Texto so dos itens conhecidos. Item novo entra com o estado e sem o texto, ate alguem conferir o que ele pode mostrar.
        public static List<Dictionary<string, object>> Xray(List<Check> checks)
        {
            return checks.Where(c => !Unrelated.Contains(c.Title)).Select(c =>
            {
                string now = Plain.Contains(c.Title) ? c.Now : null;
                if (c.Title == "Placa de vídeo" && c.State == "info" && !c.Now.Contains(", com a tela")) now = Card(c.Now); // aqui o texto e o nome que a placa informou
                if (c.Title == "Outros otimizadores") now = c.State == "ok" ? "Nenhum aberto" : "Há outro aberto"; // sem dizer qual programa
                return D("item", c.Title, "estado", c.State, "agora", now);
            }).ToList();
        }
        public static object Screens(List<Check> checks)
        {
            return checks.Where(c => c.Title == "Monitor principal" || c.Title == "Outro monitor").Select(c => { var n = Regex.Matches(c.Now, @"\d+").Cast<Match>().Select(m => int.Parse(m.Value)).ToList(); return D("principal", c.Title == "Monitor principal", "largura", n[0], "altura", n[1], "hz", n[2], "hzMax", n[n.Count - 1]); }).ToList();
        }
        static object Tweaks()
        {
            var d = D(); foreach (var t in Deep.All) { string now = Deep.Look(t).Now; d[t.Id] = now.StartsWith("Não deu para ler") ? "Não deu para ler" : now; }
            foreach (string id in new[] { "Windows", "Fso", "Dvr", "Services" }) { var p = Engine.Peek(id); d[id] = p[1] == "Não se aplica" ? "Não deu para ler" : p[0]; }
            return d;
        }
        static object Driver()
        {
            if (!Nvidia.Present()) return D("semPlacaNvidia", true);
            using (var nv = new Nvidia())
            {
                var l = Nvidia.Table.Select(t => new { Name = t[2], Want = "=" + t[1], Now = Try(() => nv.Read((uint)t[0])) }).ToList(); // "=valor", default ou none (nada definido no perfil do CS2)
                return D("total", l.Count, "iguaisAoPerfil", l.Count(x => x.Want.Equals(x.Now)), "semNadaDefinido", l.Count(x => "none".Equals(x.Now)), "diferentes", l.Where(x => !x.Want.Equals(x.Now) && !"none".Equals(x.Now)).Select(x => D("ajuste", x.Name, "agora", x.Now, "perfil", x.Want)).ToList());
            }
        }

        // ------------------------------------------------------------ CS2
        static readonly string[] VideoKeys = { "cpu_level", "gpu_level", "gpu_mem_level", "defaultres", "defaultresheight", "refreshrate_numerator", "refreshrate_denominator", "fullscreen", "coop_fullscreen", "nowindowborder", "aspectratiomode", "mat_vsync", "r_low_latency", "msaa_samples", "r_csgo_cmaa_enable",
            "shaderquality", "r_texturefilteringquality", "videocfg_shadow_quality", "videocfg_dynamic_shadows", "videocfg_texture_detail", "videocfg_particle_detail", "videocfg_ao_detail", "videocfg_parallax_detail", "videocfg_hdr_detail", "videocfg_fsr_detail" };
        static object Cs2()
        {
            string exe = Game.Exe(); if (exe == null) return Unread("CS2 não encontrado");
            const string closed = "Steam fechada ou CS2 nunca aberto nesta conta"; string f = Game.VideoFile(); bool user = Game.ConvarFiles().Count > 0;
            return D("versao", Try(() => Match(File.ReadAllText(Path.GetFullPath(Path.Combine(exe, @"..\..\..\csgo\steam.inf"))), @"PatchVersion=([\d.]+)")), "aberto", Game.Find() != null, "disco", Try(() => Disk(exe[0])),
                "fpsMax", user ? Cap("fps_max") : Unread(closed), "fpsMaxMenu", user ? Cap("fps_max_ui") : Unread(closed),
                "video", f == null ? Unread(closed) : Try(() => Video_(File.ReadAllText(f))), "opcoesDeInicializacao", f == null && !user ? Unread(closed) : Try(() => Launch(Game.UserOptions())));
        }
        static object Cap(string name) { return Try(() => { double v = Game.Convar(name, -1); return v < 0 ? null : (object)v; }); }
        static object Disk(char letter)
        {
            const string scope = @"root\Microsoft\Windows\Storage"; string n = Wmi("SELECT DriveLetter,DiskNumber FROM MSFT_Partition", scope).Where(p => char.ToUpperInvariant(Convert.ToChar(p["DriveLetter"])) == char.ToUpperInvariant(letter)).Select(p => Convert.ToString(p["DiskNumber"])).FirstOrDefault();
            var d = Wmi("SELECT DeviceId,MediaType,BusType FROM MSFT_PhysicalDisk", scope).FirstOrDefault(p => Convert.ToString(p["DeviceId"]) == n); if (d == null) return null;
            int kind = Convert.ToInt32(d["MediaType"]), bus = Convert.ToInt32(d["BusType"]); return bus == 17 ? "SSD NVMe" : kind == 4 ? "SSD" : kind == 3 ? "HD" : "Outro";
        }
        public static Dictionary<string, object> Video_(string text) { var d = D(); foreach (string k in VideoKeys) { string v = Match(Video.Get(text, "setting." + k), @"^-?\d{1,6}$"); if (v != null) d[k] = int.Parse(v); } return d; }
        static readonly string[] Flags = { "-novid", "-high", "-low", "-nojoy", "-console", "-condebug", "-fullscreen", "-windowed", "-sw", "-window", "-noborder", "-vulkan", "-dx11", "-noreflex", "-allow_third_party_software", "-insecure", "-dev", "-forcenovsync", "-limitvsconst", "-softparticlesdefaultoff", "-nohltv", "-noaafonts", "-d3d9ex", "-nod3d9ex", "-r_emulate_gl", "-useforcedmparms", "-noforcemaccel", "-noforcemspd", "-noforcemparms" };
        static readonly string[] Valued = { "-threads", "-w", "-width", "-h", "-height", "-freq", "-refresh", "-refreshrate", "-tickrate", "-mainthreadpriority", "-worker_count", "+fps_max", "+fps_max_ui", "+cl_forcepreload", "+mat_queue_mode", "+mat_vsync", "+r_dynamic", "+r_drawparticles", "+r_low_latency", "+engine_low_latency_sleep_after_client_tick", "+cl_showfps", "+rate" };
        /// So opcoes conhecidas, e so valor numerico. O resto (servidor, senha, exec) vira uma contagem.
        public static Dictionary<string, object> Launch(string options)
        {
            var t = Regex.Matches(options ?? "", "\"[^\"]*\"|\\S+").Cast<Match>().Select(m => m.Value.Trim('"').ToLowerInvariant()).ToList(); var known = new List<string>(); int other = 0;
            for (int i = 0; i < t.Count; i++)
                if (Flags.Contains(t[i])) known.Add(t[i]);
                else if (Valued.Contains(t[i])) known.Add(i + 1 < t.Count && Regex.IsMatch(t[i + 1], @"^-?\d{1,7}(\.\d{1,4})?$") ? t[i] + " " + t[++i] : t[i]);
                else if (Regex.IsMatch(t[i], @"^[-+][a-z_@]")) other++;
            return D("conhecidas", known, "outras", other);
        }

        // ------------------------------------------------------------ Testes
        static object Choices(Options o)
        {
            if (o == null) return null;
            var d = D("Preset", OneOf(Video.Presets.Keys.Concat(new[] { "manter" }).ToArray(), o.Preset, "outro"), "Screen", OneOf(new[] { "manter", "cheia", "esticada" }, o.Screen, "outro"), "Vibrance", o.Vibrance);
            foreach (var f in typeof(Options).GetFields(BindingFlags.Public | BindingFlags.Instance).Where(f => f.FieldType == typeof(bool))) d[f.Name] = f.GetValue(o); // so sim ou nao: o servidor nunca passa por aqui
            return d;
        }
        static object Quick(Measure m, DateTime now)
        {
            double a = (m.On / m.Off - 1) * 100, l = (m.OnLow / m.OffLow - 1) * 100; // 3% e a margem fixa da tela
            return D("haHoras", Ago(m.When, now), "corridas", m.Runs, "semFps", N(m.Off), "semPior1", N(m.OffLow), "comFps", N(m.On), "comPior1", N(m.OnLow), "ganhoFps", N(a), "ganhoPior1", N(l), "margemFps", 3, "resultado", N(a) == null ? null : Math.Abs(a) < 3 ? "igual" : a > 0 ? "ajuda" : "piora", "opcoes", Choices(m.O));
        }
        static object Report(Engine.Report r, DateTime now)
        {
            if (r == null) return null;
            return D("haHoras", Ago(r.When, now), "baseFps", N(r.Base), "basePior1", N(r.BaseLow), "margemFps", N(r.Margin), "margemPior1", N(r.MarginLow),
                "itens", (r.Items ?? new List<Engine.Verdict>()).Where(v => v != null).Select(v => D("id", v.Id, "nome", v.Name, "ganhoFps", N(v.Avg), "ganhoPior1", N(v.Low), "resultado", v.Result)).ToList());
        }
        static object Package(Deep.State s, DateTime now)
        {
            if (s == null) return null;
            Func<List<Engine.Score>, List<Engine.Score>> ok = l => (l ?? new List<Engine.Score>()).Where(x => x != null).ToList(); Func<List<Engine.Score>, object> runs = l => l.Select(x => D("fps", N(x.Avg), "pior1", N(x.Low))).ToList();
            var a = ok(s.Before); var b = ok(s.After);
            return D("etapa", Try(() => Deep.Stage(s, Deep.Boot())), "haHoras", Ago(s.At, now), "ajustes", Deep.All.Select(t => t.Id).Where((s.Ids ?? new List<string>()).Contains).ToList(), "antes", runs(a), "depois", runs(b), "resultado", a.Count > 0 && b.Count > 0 ? Report(Deep.Judge(a, b), now) : null);
        }
        static readonly string[] Programs = { "Sistema", "System", "MsMpEng", "SearchIndexer", "TiWorker", "TrustedInstaller", "svchost", "dwm", "explorer", "audiodg", "csrss", "WmiPrvSE", "RageClient", "steam", "steamwebhelper", "Discord", "Spotify", "chrome", "msedge", "msedgewebview2", "firefox", "opera", "brave", "obs64", "nvcontainer", "NVIDIA Overlay", "RTSS", "MSIAfterburner", "OneDrive" };
        /// Nome de programa so se for um dos bem comuns.
        public static string Suspect(string s)
        {
            if (string.IsNullOrEmpty(s)) return "nenhum"; if (s == FrameStats.Disk) return "CS2 lendo do disco";
            return OneOf(Programs, Regex.Replace(s, @"\.exe$", "", RegexOptions.IgnoreCase), "outro programa");
        }

        // ------------------------------------------------------------ Limpeza
        static readonly string[] Always = {
            @"(?:\b[a-z]:|%\w+%|file:)?[\\/]+(?:users|usu[aá]rios|documents and settings)[\\/]+[^\r\n""]*", // ate o fim da linha: o nome da pasta pode ter espacos
            @"\\\\[^\s""]+", @"[^\s@""<>]+@[^\s@""<>]+\.[a-z]{2,}", @"\{?[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}\}?", @"\b[0-9a-f]{2}(?:[:-][0-9a-f]{2}){5}\b",
            @"(?<!\d)7656119\d{10}(?!\d)", @"STEAM_\d:\d:\d+", @"\[?U:1:\d+\]?", @"userdata[\\/]+\d+", @"(?:https?://)?(?:www\.)?(?:steamcommunity\.com|s\.team)/\S+" };
        static readonly string[] InNote = {
            @"steam://\S+", @"\bconnect\s+\S+", @"\b(?:\w+_)?(?:password|passwd|senha|pass|pw)\b(?:\s+d[oe]\s+\w+)?\s*(?:[:=]|é|eh|is)?\s*""?[^\s""]+", @"\b\d{1,3}(?:\.\d{1,3}){3}(?:[:/]\S+)?", @"\b[\w-]+(?:\.[\w-]+)+:\d{2,5}\b", @"(?<![\w:])[0-9a-f]{0,4}(?::[0-9a-f]{0,4}){3,7}(?![\w:])" };
        public static string Scrub(string text, IEnumerable<string> names, params string[] more)
        {
            foreach (string p in more.Concat(Always)) text = Regex.Replace(text, p, Gone, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            foreach (string n in names.OrderByDescending(n => n.Length)) text = Regex.Replace(text, @"(?<!\p{L})" + Regex.Escape(n) + @"(?!\p{L})", Gone, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return text;
        }
        static List<string> Read(params Func<object>[] f) { var l = new List<string>(); foreach (var x in f) try { l.Add(Convert.ToString(x()).Trim()); } catch { } return l.Where(s => s != "").Distinct(StringComparer.OrdinalIgnoreCase).ToList(); }
        /// Nomes que identificam este PC. Com 1 ou 2 letras ficam fora daqui, para nao apagar palavras comuns; no recado valem todos.
        static List<string> Names() { return Ids().Where(n => n.Length > 2).ToList(); }
        static List<string> Ids()
        {
            return Read(() => Environment.UserName, () => Environment.MachineName, () => Environment.UserDomainName, () => System.Net.Dns.GetHostName(), () => Path.GetFileName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)), () => Machine(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "RegisteredOwner"));
        }
        static string Note(string note, string server)
        {
            if (string.IsNullOrWhiteSpace(note)) return null;
            const string steam = @"HKEY_CURRENT_USER\Software\Valve\Steam"; var l = Ids();
            l.AddRange(l.SelectMany(n => Regex.Split(n, @"[\s._\-]+")).Where(n => n.Length > 2).ToList()); // nome e sobrenome separados
            l.AddRange(Read(() => Registry.GetValue(steam, "AutoLoginUser", ""), () => Registry.GetValue(steam, "LastGameNameUsed", "")));
            try { l.AddRange(Directory.GetDirectories(Path.Combine(Game.SteamDir(), "userdata")).Select(Path.GetFileName).Where(n => n.Length > 3)); } catch { }
            foreach (string s in Regex.Split(server ?? "", @"\s+").Where(s => s != "" && s != "+connect" && s != "+password")) { l.Add(s); l.Add(s.Split(':')[0]); }
            return Scrub(note.Trim(), l.Where(n => n != "").Distinct(), InNote);
        }
        static object Clean(object v, List<string> names)
        {
            var s = v as string; if (s != null) return Scrub(s, names);
            var d = v as Dictionary<string, object>; if (d != null) return d.ToDictionary(k => k.Key, k => Clean(k.Value, names));
            var l = v as IEnumerable; return l == null ? v : l.Cast<object>().Select(x => Clean(x, names)).ToList();
        }
        /// Quebra as linhas do JSON e devolve os sinais que o serializador escreve como \u0027.
        public static string Indent(string json)
        {
            var b = new StringBuilder(); int depth = 0; bool text = false; Action line = () => b.Append("\r\n").Append(' ', depth * 2);
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (text)
                {
                    if (c == '\\') { string u = json[i + 1] == 'u' ? json.Substring(i + 2, 4) : ""; int at = Array.IndexOf(new[] { "0026", "0027", "003c", "003e" }, u); if (at >= 0) { b.Append("&'<>"[at]); i += 5; } else b.Append(c).Append(json[++i]); }
                    else { b.Append(c); text = c != '"'; }
                }
                else if (c == '"') { b.Append(c); text = true; }
                else if (c == '{' || c == '[') { b.Append(c); if (json[i + 1] == '}' || json[i + 1] == ']') b.Append(json[++i]); else { depth++; line(); } }
                else if (c == '}' || c == ']') { depth--; line(); b.Append(c); }
                else if (c == ',') { b.Append(c); line(); }
                else if (c == ':') b.Append(": ");
                else b.Append(c);
            }
            return b.ToString();
        }
    }
}
