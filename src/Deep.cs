using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Rage
{
    /// Pacote Windows: ajustes que ficam ligados ate o jogador desfazer, inclusive depois de reiniciar.
    /// O que entra no jogo e sai com ele fica em Engine, com outro diario.
    public static class Deep
    {
        /// Um valor do registro. Text = funcao que calcula o valor novo a partir do antigo, para textos com varias opcoes.
        public class Reg
        {
            public bool Machine; public string Key, Name; public int Number; public Func<string, string> Text;
            public RegistryKey Root { get { return Machine ? Registry.LocalMachine : Registry.CurrentUser; } }
        }
        public class Tweak
        {
            public string Id, Name, Text, Proof, Warn; public bool Restart, Proven; // Warn = o que se perde. A tela mostra e pede confirmacao
            public Reg[] Regs = new Reg[0];
            public Func<bool> Fits = () => true; // este PC aceita o ajuste?
        }
        public class Status { public string Now; public bool Can, On; }

        const string Compression = "PkMemory";
        public static readonly Tweak[] All = {
            new Tweak { Id = "PkHags", Name = "Agendamento de GPU por hardware", Text = "A placa de vídeo organiza a própria fila, em vez da CPU (HAGS)", Proof = "+0,7% num teste publicado", Restart = true, Proven = true,
                Regs = new[] { new Reg { Machine = true, Key = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", Name = "HwSchMode", Number = 2 } },
                Fits = () => Number(true, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode") != null }, // sem o valor, o driver nao anunciou suporte
            new Tweak { Id = "PkGameMode", Name = "Modo de Jogo", Text = "O Windows segura atualizações e tarefas durante a partida", Proof = "+0,6% num teste publicado", Proven = true,
                Regs = new[] { new Reg { Key = @"Software\Microsoft\GameBar", Name = "AutoGameModeEnabled", Number = 1 } } },
            new Tweak { Id = "PkWindowed", Name = "Otimização de jogos em janela", Text = "Só conta para quem joga em janela ou sem borda", Proof = "Menos atraso, diz a Microsoft", Proven = true,
                Regs = new[] { new Reg { Key = WinReg.Gpu, Name = "DirectXUserGlobalSettings", Text = Swap } }, Fits = () => Build() >= 22000 },
            new Tweak { Id = Compression, Name = "Sem compressão de memória", Text = "A CPU para de comprimir a RAM. Só com 16 GB ou mais", Proof = "Sem prova de FPS", Restart = true, Fits = () => Ram() >= 15 },
            new Tweak { Id = "PkDelivery", Name = "Não enviar atualizações a outros PCs", Text = "O Windows continua se atualizando, só não usa a sua internet para os outros", Proof = "Ajuda na rede, não no FPS", Restart = true,
                Regs = new[] { new Reg { Machine = true, Key = @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", Name = "DODownloadMode", Number = 0 } } },
            // So a integridade da memoria: a VBS continua ligada. Fica de fora se a empresa ou o firmware travou a opcao.
            new Tweak { Id = "PkHvci", Name = "Desligar a integridade da memória", Text = "O Windows para de conferir cada driver que carrega", Proof = "+2,9% num teste publicado", Restart = true,
                Warn = "Tira uma proteção contra vírus que atacam o núcleo do Windows, e a FACEIT pode exigir que ela esteja ligada.",
                Regs = new[] { new Reg { Machine = true, Key = Hvci, Name = "Enabled", Number = 0 } }, Fits = () => Number(true, Hvci, "Enabled") != null && !Locked() } };
        const string Guard = @"SYSTEM\CurrentControlSet\Control\DeviceGuard", Hvci = Guard + @"\Scenarios\HypervisorEnforcedCodeIntegrity";
        static bool Locked() { return Number(true, Hvci, "Locked") == 1 || Number(true, Guard, "Locked") == 1 || Number(true, @"SOFTWARE\Policies\Microsoft\Windows\DeviceGuard", "HypervisorEnforcedCodeIntegrity") != null; }

        // ---------------------------------------------------------------- Leitura
        public static string Swap(string old)
        {
            var keep = (old ?? "").Split(';').Select(x => x.Trim()).Where(x => x.Contains("=") && !x.StartsWith("SwapEffectUpgradeEnable=", StringComparison.OrdinalIgnoreCase));
            return string.Concat(new[] { "SwapEffectUpgradeEnable=1" }.Concat(keep).Select(x => x + ";"));
        }
        static int? Number(bool machine, string key, string name) { using (var k = (machine ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(key)) { object v = k == null ? null : k.GetValue(name); return v is int ? (int?)(int)v : null; } }
        static int Build() { int b; return int.TryParse(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "0") as string, out b) ? b : 0; }
        [StructLayout(LayoutKind.Sequential)] struct MemoryStatus { public int Length, Load; public ulong Total, Free, PageTotal, PageFree, VirtualTotal, VirtualFree, Extended; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus m);
        static double Ram() { var m = new MemoryStatus(); m.Length = Marshal.SizeOf(m); return GlobalMemoryStatusEx(ref m) ? m.Total / 1073741824.0 : 0; }
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        /// Hora em que o Windows iniciou de verdade. Desligar com a inicializacao rapida nao conta, e o ajuste tambem nao entra.
        public static DateTime Boot() { return DateTime.UtcNow.AddMilliseconds(-(double)GetTickCount64()); }

        static string Ps(string command)
        {
            using (var p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -Command \"$ErrorActionPreference='Stop'; " + command + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
            {
                string s = p.StandardOutput.ReadToEnd(); if (!p.WaitForExit(30000)) { p.Kill(); throw new Exception("o Windows demorou para responder"); }
                if (p.ExitCode != 0) throw new Exception("o Windows recusou o ajuste"); return s.Trim();
            }
        }
        /// (tipo, valor em texto). null = o valor nao existe.
        static string[] Read(bool machine, string key, string name)
        {
            using (var k = (machine ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(key))
            {
                object v = k == null ? null : k.GetValue(name); if (v == null) return null;
                var kind = k.GetValueKind(name); if (kind != RegistryValueKind.DWord && kind != RegistryValueKind.String) throw new Exception(name + " tem um tipo que o app não conhece");
                return new[] { kind.ToString(), v.ToString() };
            }
        }
        static string Want(Reg r, string old) { return r.Text != null ? r.Text(old) : r.Number.ToString(); }
        static bool Has(Reg r)
        {
            var v = Read(r.Machine, r.Key, r.Name); if (v == null) return false;
            return r.Text == null ? v[1] == r.Number.ToString() : v[1].Split(';').Any(x => Want(r, null).TrimEnd(';').Equals(x.Trim(), StringComparison.OrdinalIgnoreCase));
        }
        public static Status Look(Tweak t)
        {
            try
            {
                if (!t.Fits()) return new Status { Now = "Não se aplica" };
                bool on = t.Id == Compression ? Ps("(Get-MMAgent).MemoryCompression") == "False" : t.Regs.All(Has);
                return new Status { On = on, Can = !on, Now = on ? "Já está assim" : "Padrão do Windows" };
            }
            catch (Exception e) { return new Status { Now = "Não deu para ler: " + e.Message }; }
        }

        // ---------------------------------------------------------------- Diario
        public class State
        {
            public string At; public bool Undone; // At = quando mudou, em UTC
            public List<string> Ids = new List<string>(); public List<Undo> Undo = new List<Undo>();
            public List<Engine.Score> Before = new List<Engine.Score>(), After = new List<Engine.Score>();
        }
        const string Key_ = @"SOFTWARE\RageClient"; // HKLM: so administradores escrevem
        public static State Load()
        {
            using (var k = Registry.LocalMachine.OpenSubKey(Key_)) { var s = k == null ? null : k.GetValue("Package") as string; return string.IsNullOrEmpty(s) ? null : new JavaScriptSerializer().Deserialize<State>(s); }
        }
        static void Save(State s)
        {
            using (var k = Registry.LocalMachine.CreateSubKey(Key_)) { if (s == null) k.DeleteValue("Package", false); else k.SetValue("Package", new JavaScriptSerializer().Serialize(s)); k.Flush(); }
        }
        static bool Restarts(State s) { return s.Ids.Any(i => All.Any(t => t.Id == i && t.Restart)); }
        /// livre, reiniciar, medir, pronto ou voltando.
        public static string Stage(State s, DateTime boot)
        {
            if (s == null) return "livre";
            bool wait = Restarts(s) && boot <= DateTime.Parse(s.At, null, System.Globalization.DateTimeStyles.RoundtripKind);
            if (s.Undone) return wait ? "voltando" : "livre";
            return wait ? "reiniciar" : s.Before.Count > 0 && s.After.Count == 0 ? "medir" : "pronto";
        }

        // ---------------------------------------------------------------- Mudar e voltar
        public static void Apply(IEnumerable<string> ids, List<Engine.Score> before, Action<string> say)
        {
            var old = Load(); if (old != null && Stage(old, Boot()) != "livre") throw new Exception("desfaça o pacote anterior primeiro");
            var s = new State { At = DateTime.UtcNow.ToString("o"), Before = before ?? new List<Engine.Score>() };
            foreach (var t in All.Where(x => ids.Contains(x.Id)))
            {
                int had = s.Undo.Count;
                try
                {
                    if (!Look(t).Can) { say("– " + t.Name + ": já estava assim ou não se aplica"); continue; }
                    s.Ids.Add(t.Id);
                    if (t.Id == Compression) { s.Undo.Add(new Undo("mma")); Save(s); Ps("Disable-MMAgent -MemoryCompression"); }
                    else foreach (var r in t.Regs) Put(r, u => { s.Undo.Add(u); Save(s); });
                    say("✓ " + t.Name + (t.Restart ? ": entra quando o PC reiniciar" : ": ligado"));
                }
                catch (Exception e)
                {
                    say("✕ " + t.Name + ": " + e.Message); // recusado: volta o que deu para mudar e nao conta como ligado
                    while (s.Undo.Count > had) { Back(s.Undo[s.Undo.Count - 1]); s.Undo.RemoveAt(s.Undo.Count - 1); }
                    s.Ids.Remove(t.Id); Save(s);
                }
            }
            if (s.Undo.Count == 0) { Save(null); throw new Exception("nenhum ajuste foi mudado"); }
            s.At = DateTime.UtcNow.ToString("o"); Save(s);
        }
        /// note recebe o valor antigo ANTES da mudanca.
        public static void Put(Reg r, Action<Undo> note)
        {
            var old = Read(r.Machine, r.Key, r.Name); string next = Want(r, old == null ? null : old[1]); bool made; using (var k = r.Root.OpenSubKey(r.Key)) made = k == null;
            note(new Undo("reg", "machine", r.Machine ? "1" : "0", "key", r.Key, "name", r.Name, "kind", old == null ? null : old[0], "old", old == null ? null : old[1], "new", next, "made", made ? "1" : "0"));
            using (var k = r.Root.CreateSubKey(r.Key)) { if (r.Text != null) k.SetValue(r.Name, next, RegistryValueKind.String); else k.SetValue(r.Name, r.Number, RegistryValueKind.DWord); }
        }
        /// false = outro programa mudou o valor depois de nos, e ele fica como esta.
        public static bool Back(Undo u)
        {
            if (u.Type == "mma") { if (Ps("(Get-MMAgent).MemoryCompression") == "False") Ps("Enable-MMAgent -MemoryCompression"); return true; }
            bool machine = u.Get("machine") == "1"; string key = u.Get("key"), name = u.Get("name"), old = u.Get("old"); var now = Read(machine, key, name); var root = machine ? Registry.LocalMachine : Registry.CurrentUser;
            if (now == null ? old == null : old != null && now[1] == old) return true; // ja voltou
            if (now == null || now[1] != u.Get("new")) return false;
            using (var k = root.OpenSubKey(key, true))
            {
                if (old == null) k.DeleteValue(name, false);
                else if (u.Get("kind") == "DWord") k.SetValue(name, int.Parse(old), RegistryValueKind.DWord);
                else k.SetValue(name, old, RegistryValueKind.String);
            }
            if (u.Get("made") == "1") { bool empty; using (var k = root.OpenSubKey(key)) empty = k != null && k.ValueCount == 0 && k.SubKeyCount == 0; if (empty) root.DeleteSubKey(key, false); }
            return true;
        }
        public static void UndoAll(Action<string> say)
        {
            var s = Load(); if (s == null || s.Undone) return; int n = s.Undo.Count;
            for (int i = s.Undo.Count - 1; i >= 0; i--)
                try { if (!Back(s.Undo[i])) say("– " + s.Undo[i].Get("name") + ": outro programa mudou depois, ficou como está"); s.Undo.RemoveAt(i); Save(s); }
                catch (Exception e) { say("✕ Desfazer o pacote: " + e.Message); }
            if (s.Undo.Count > 0) throw new Exception(s.Undo.Count + " ajustes ainda por desfazer. Tente de novo");
            s.Undone = true; s.At = DateTime.UtcNow.ToString("o"); Save(Restarts(s) ? s : null);
            say("✓ Pacote Windows desfeito, " + n + " ajustes" + (Restarts(s) ? ". Reinicie para terminar" : ""));
        }
        public static void Measured(List<Engine.Score> after) { var s = Load(); if (s == null || s.Undone) return; s.After = after; Save(s); }

        /// Antes e depois sao de dias ou inicializacoes diferentes: a margem sai da variacao dentro de cada lado (95%).
        public static Engine.Report Judge(List<Engine.Score> before, List<Engine.Score> after)
        {
            Func<Func<Engine.Score, double>, double, double[]> f = (get, floor) =>
            {
                var a = before.Select(get).ToList(); var b = after.Select(get).ToList(); double ma = a.Average(), mb = b.Average();
                int df = a.Count + b.Count - 2; double[] t = { 12.7, 4.3, 3.18, 2.78, 2.57, 2.45, 2.36, 2.31 };
                double var_ = df < 1 ? 0 : (a.Sum(x => (x - ma) * (x - ma)) + b.Sum(x => (x - mb) * (x - mb))) / df;
                double m = df < 1 ? 5 : t[Math.Min(df, t.Length) - 1] * Math.Sqrt(var_ * (1.0 / a.Count + 1.0 / b.Count)) / ma * 100;
                return new[] { ma, (mb / ma - 1) * 100, Math.Max(floor, m) };
            };
            var avg = f(s => s.Avg, 1.5); var low = f(s => s.Low, 3); bool up = avg[1] > avg[2] || low[1] > low[2], down = avg[1] < -avg[2] || low[1] < -low[2];
            return new Engine.Report { Base = avg[0], BaseLow = low[0], Margin = avg[2], MarginLow = low[2], Items = new List<Engine.Verdict> { new Engine.Verdict { Id = "Package", Name = "Pacote Windows", Avg = avg[1], Low = low[1], Result = up && down ? "misto" : up ? "ajuda" : down ? "piora" : "igual" } } };
        }
        /// Sem forcar: o Windows ainda avisa se houver algo por salvar.
        public static void Restart() { Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 0") { UseShellExecute = false, CreateNoWindow = true }); }
    }
}
