using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Rage
{
    /// State: ok, warn (da para melhorar), bad (atrapalha de verdade), info (nao deu para ler ou so aviso).
    public class Check
    {
        public string Group, Title, State, Now, Fix, Link, LinkText;
        public Check(string group, string title, string state, string now, string fix = "", string link = null, string linkText = null) { Group = group; Title = title; State = state; Now = now; Fix = fix; Link = link; LinkText = linkText; }
    }

    /// Raio-X: so le. Nenhuma linha daqui muda o PC.
    public static class Checkup
    {
        public const string Pc = "Seu PC", Cs = "CS2", Fc = "Para jogar na FACEIT";

        public static List<Check> Run()
        {
            var l = new List<Check>();
            var parts = new Func<IEnumerable<Check>>[] { Monitors, Memory, Graphics, Windows, Others, Disk, GameChecks, Faceit };
            foreach (var p in parts) try { l.AddRange(p()); } catch (Exception e) { l.Add(new Check(Pc, "Não deu para conferir um item", "info", e.Message)); }
            return l;
        }
        static List<ManagementBaseObject> Wmi(string query, string scope = @"root\cimv2")
        {
            using (var s = new ManagementObjectSearcher(scope, query)) return s.Get().Cast<ManagementBaseObject>().ToList();
        }
        static object Reg(string key, string name) { return Registry.GetValue(key, name, null); }

        // ------------------------------------------------------------ Monitor
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Device { public int cb; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text; public int Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Mode
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; public short Spec, Driver, Size, Extra; public int Fields, X, Y, Orientation, FixedOutput; public short Color, Duplex, YRes, TT, Collate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form; public short LogPixels; public int Bits, Width, Height, DisplayFlags, Hz, A, B, C, D, E, F, G, H;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string dev, int i, ref Device d, int flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string dev, int i, ref Mode m);
        static IEnumerable<Device> Displays()
        {
            for (int i = 0; ; i++)
            {
                var d = new Device(); d.cb = Marshal.SizeOf(d);
                if (!EnumDisplayDevices(null, i, ref d, 0)) yield break;
                if ((d.Flags & 1) != 0) yield return d;
            }
        }
        public static string Primary() { return Displays().Where(d => (d.Flags & 4) != 0).Select(d => d.Name).FirstOrDefault(); }
        public static double MainHz() { var m = new Mode(); m.Size = (short)Marshal.SizeOf(m); return EnumDisplaySettings(Primary(), -1, ref m) && m.Hz > 1 ? m.Hz : 60; }
        public static bool HasMode(int width, int height)
        {
            string d = Primary(); var m = new Mode(); m.Size = (short)Marshal.SizeOf(m);
            for (int i = 0; EnumDisplaySettings(d, i, ref m); i++) if (m.Width == width && m.Height == height) return true;
            return false;
        }
        static IEnumerable<Check> Monitors()
        {
            foreach (var d in Displays())
            {
                var now = new Mode(); now.Size = (short)Marshal.SizeOf(now); if (!EnumDisplaySettings(d.Name, -1, ref now)) continue;
                int max = now.Hz; var m = new Mode(); m.Size = now.Size;
                for (int i = 0; EnumDisplaySettings(d.Name, i, ref m); i++) if (m.Width == now.Width && m.Height == now.Height && m.Bits == now.Bits) max = Math.Max(max, m.Hz);
                yield return Hz((d.Flags & 4) != 0, now.Width, now.Height, now.Hz, max);
            }
        }
        public static Check Hz(bool primary, int w, int h, int hz, int max)
        {
            bool ok = max - hz <= 1; // 143 e 144 sao o mesmo modo
            return new Check(Pc, primary ? "Monitor principal" : "Outro monitor", ok ? "ok" : primary ? "bad" : "warn", w + " x " + h + " a " + hz + " Hz" + (ok ? ", o máximo dele" : ", e ele chega a " + max + " Hz"),
                ok ? "" : "Escolha " + max + " Hz nas configurações avançadas de vídeo.", ok ? null : "ms-settings:display-advanced", "Abrir configuração");
        }

        // ------------------------------------------------------------ Memoria
        static IEnumerable<Check> Memory()
        {
            var m = Wmi("SELECT Capacity,Speed,ConfiguredClockSpeed,PartNumber FROM Win32_PhysicalMemory");
            if (m.Count == 0) yield break;
            long gb = m.Sum(x => Convert.ToInt64(x["Capacity"])) >> 30;
            yield return Ram(gb, m.Count, m.Min(x => Convert.ToInt32(x["ConfiguredClockSpeed"] ?? 0)), m.Min(x => Math.Max(Convert.ToInt32(x["Speed"] ?? 0), PartSpeed(Convert.ToString(x["PartNumber"])))), m.Select(x => Convert.ToInt64(x["Capacity"])).Distinct().Count() > 1);
            if (gb < 16) yield return new Check(Pc, "Quantidade de memória", "warn", gb + " GB", "Com 16 GB, o CS2 divide melhor o espaço com Discord e navegador.");
        }
        /// Velocidade escrita no codigo do pente, como em F4-3600C16 ou CMK16GX4M2B3200C16. 0 = nao achei.
        public static int PartSpeed(string part)
        {
            var known = new[] { 2400, 2666, 2933, 3000, 3200, 3333, 3400, 3466, 3600, 3733, 3800, 4000, 4133, 4266, 4400, 4800, 5200, 5600, 6000, 6200, 6400, 6600, 6800, 7000, 7200, 7600, 8000, 8200, 8400 };
            return Regex.Matches(part ?? "", @"(?<!\d)\d{4}(?!\d)").Cast<Match>().Select(x => int.Parse(x.Value)).Where(known.Contains).DefaultIfEmpty(0).Max();
        }
        public static Check Ram(long gb, int sticks, int now, int rated, bool uneven = false)
        {
            if (now == 0) return new Check(Pc, "Memória", "info", gb + " GB, velocidade não informada");
            if (Math.Abs(now * 2 - rated) <= 40) now = rated; // alguns PCs informam metade
            string text = gb + " GB em " + (sticks == 1 ? "1 pente" : sticks + " pentes") + " a " + now + " MT/s";
            if (rated - now > 60) return new Check(Pc, "Memória", "bad", text + ", e ela foi feita para " + rated, "Ligue o XMP (Intel) ou EXPO/DOCP (AMD) na BIOS. O app não mexe na BIOS.");
            if (sticks == 1) return new Check(Pc, "Memória", "warn", text, "Com dois pentes iguais, a memória trabalha em dois canais e o CS2 ganha.");
            if (sticks == 2 && uneven) return new Check(Pc, "Memória", "warn", text + ", de tamanhos diferentes", "Só uma parte trabalha em dois canais. Com dois pentes iguais, o CS2 ganha, e mais ainda sem placa dedicada.");
            return new Check(Pc, "Memória", "ok", text);
        }

        // ------------------------------------------------------------ Placa de video
        /// Vega 3 a 11 e "R5 Graphics" sao video integrado, mesmo com RX no nome.
        public static bool Dedicated(string name) { return !Regex.IsMatch(name ?? "", @"Vega (3|6|7|8|9|10|11)\b|\bR[2-7] Graphics", RegexOptions.IgnoreCase) && Regex.IsMatch(name ?? "", @"GeForce|\bRTX\b|\bGTX\b|Radeon ?(\(TM\) )?(RX|Pro|VII|R[579])|Arc(\(TM\))? [AB]\d", RegexOptions.IgnoreCase); }
        /// O CS2 roda no video integrado: nao ha placa dedicada, e CPU e video dividem energia e memoria.
        public static bool Shared() { try { return Shared(Wmi("SELECT Name FROM Win32_VideoController").Select(x => Convert.ToString(x["Name"]))); } catch { return false; } }
        public static bool Shared(IEnumerable<string> cards) { var l = cards.ToList(); return !l.Any(Dedicated) && l.Any(c => Regex.IsMatch(c, "AMD|Radeon|Intel", RegexOptions.IgnoreCase)); }
        /// Memoria que a BIOS separa para o video integrado. Nao muda o FPS sozinha quando ja cabe o jogo, entao nunca e um alerta.
        public static Check Reserve(string card, string cpu, double gb, double ram)
        {
            const string title = "Memória do vídeo integrado"; string size = gb < 1 ? Math.Round(gb * 1024) + " MB" : Math.Round(gb, 1) + " GB";
            if (Regex.IsMatch(card, "Intel", RegexOptions.IgnoreCase))
                return new Check(Pc, title, "info", "O driver pega da RAM quando precisa", Regex.IsMatch(cpu, @"Core.*Ultra", RegexOptions.IgnoreCase) ? "O Intel Graphics Software pode ter a opção de mudar o limite. Não achamos prova de FPS no CS2." : "O truque de aumentar pelo registro só muda o número mostrado, não o FPS.");
            if (gb >= 1) return new Check(Pc, title, "ok", size + " reservados", "Mais que isso não tem prova de FPS no CS2 e tira RAM do Windows.");
            if (ram < 15) return new Check(Pc, title, "info", size + " reservados", "Com pouca RAM, deixe no automático. O vídeo pega mais quando precisa.");
            return new Check(Pc, title, "info", size + " reservados", (Regex.IsMatch(cpu, @"Ryzen AI", RegexOptions.IgnoreCase) ? "Teste 2 GB ou mais no AMD Adrenalin, em Desempenho, Ajuste, Variable Graphics Memory." : "Se a BIOS tiver UMA Frame Buffer Size, teste 2 GB.") + " Meça antes e depois: o ganho varia.");
        }
        static IEnumerable<Check> Graphics()
        {
            var cards = Wmi("SELECT Name,DriverDate FROM Win32_VideoController").Select(x => new { Name = Convert.ToString(x["Name"]), Date = Convert.ToString(x["DriverDate"]) }).ToList();
            var card = cards.FirstOrDefault(c => Dedicated(c.Name));
            bool laptop = Wmi("SELECT DeviceID FROM Win32_Battery").Count > 0;
            var main = Displays().Where(d => (d.Flags & 4) != 0).Select(d => d.Text).FirstOrDefault() ?? "";
            yield return Cable(card == null ? null : card.Name, main, laptop);
            var first = card ?? cards.FirstOrDefault();
            if (Shared(cards.Select(c => c.Name)))
            {
                string chip = cards.Select(c => c.Name).First(n => Regex.IsMatch(n, "AMD|Radeon|Intel", RegexOptions.IgnoreCase)); object gb = Export.Vram(chip.Trim());
                if (gb != null || chip.Contains("Intel")) yield return Reserve(chip, Cpu.Model(), gb == null ? 0 : (double)gb, Wmi("SELECT Capacity FROM Win32_PhysicalMemory").Sum(x => Convert.ToInt64(x["Capacity"])) / 1073741824.0);
            }
            if (first != null && first.Date.Length >= 8) yield return Driver(first.Name, ManagementDateTimeConverter.ToDateTime(first.Date), DateTime.Now);
            if (card != null && Regex.IsMatch(card.Name, "RTX|GTX")) { var bar = Rebar(Smi(), card.Name); if (bar != null) yield return bar; }
            object h = Reg(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode");
            bool on = h is int && (int)h == 2;
            yield return new Check(Pc, "Agendamento de GPU (HAGS)", on ? "ok" : "info", on ? "Ligado" : "Desligado ou no padrão do driver", on || card == null ? "" : "Num teste publicado, ligado rendeu 0,7%. Vale testar, pede reiniciar.", on || card == null ? null : "ms-settings:display-advancedgraphics", "Abrir configuração");
        }
        public static Check Cable(string card, string main, bool laptop)
        {
            if (card == null) return new Check(Pc, "Placa de vídeo", "info", main == "" ? "Não identificada" : main, "Sem placa dedicada, os gráficos no Desempenho ajudam mais que qualquer ajuste.");
            if (Dedicated(main)) return new Check(Pc, "Placa de vídeo", "ok", main + ", com o monitor ligado nela");
            if (laptop) return new Check(Pc, "Placa de vídeo", "info", card + ", com a tela na placa integrada", "É normal em notebook. Se houver a opção de usar só a dedicada (MUX), ela costuma render mais.");
            return new Check(Pc, "Placa de vídeo", "bad", "O monitor está na placa-mãe, e não na " + card, "Passe o cabo para a saída da placa de vídeo, na parte de baixo do gabinete.");
        }
        static string Smi()
        {
            string exe = Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe"); if (!File.Exists(exe)) return "";
            using (var p = Process.Start(new ProcessStartInfo(exe, "-q -d MEMORY") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
            {
                var read = p.StandardOutput.ReadToEndAsync(); if (!read.Wait(5000)) { try { p.Kill(); } catch { } return ""; } return read.Result;
            }
        }
        /// Sem o Resizable BAR, o processador so enxerga 256 MB da placa por vez.
        public static Check Rebar(string smi, string card)
        {
            var fb = Regex.Match(smi ?? "", @"FB Memory Usage\s+Total\s*:\s*(\d+) MiB"); var bar = Regex.Match(smi ?? "", @"BAR1 Memory Usage\s+Total\s*:\s*(\d+) MiB"); if (!fb.Success || !bar.Success) return null;
            bool on = int.Parse(bar.Groups[1].Value) > 256 && int.Parse(bar.Groups[1].Value) >= int.Parse(fb.Groups[1].Value) / 2;
            if (!on && !Regex.IsMatch(card ?? "", @"RTX [3-9]0\d0")) return null; // GTX e RTX 20 nao tem: nao ha o que ligar
            return new Check(Pc, "Resizable BAR", on ? "ok" : "warn", on ? "Ligado" : "Desligado", on ? "" : "A sua placa aceita. Ligue Above 4G Decoding e Resizable BAR na BIOS. O app não mexe na BIOS.");
        }
        public static Check Driver(string card, DateTime date, DateTime now)
        {
            int months = (int)((now - date).TotalDays / 30.4); bool old = months >= 9;
            string link = card.Contains("NVIDIA") || card.Contains("GeForce") ? "https://www.nvidia.com/pt-br/drivers/" : card.Contains("Intel") ? "https://www.intel.com.br/content/www/br/pt/download-center/home.html" : "https://www.amd.com/pt/support";
            return new Check(Pc, "Driver de vídeo", old ? "warn" : "ok", "De " + date.ToString("MM/yyyy") + (old ? ", com " + months + " meses" : ""), old ? "Baixe o novo no site do fabricante." : "", old ? link : null, "Abrir site");
        }

        // ------------------------------------------------------------ Windows
        static IEnumerable<Check> Windows()
        {
            object g = Reg(@"HKEY_CURRENT_USER\Software\Microsoft\GameBar", "AutoGameModeEnabled");
            bool on = !(g is int) || (int)g != 0;
            yield return new Check(Pc, "Modo de Jogo", on ? "ok" : "warn", on ? "Ligado" : "Desligado", on ? "" : "Ligado, o Windows segura atualizações e tarefas durante a partida.", on ? null : "ms-settings:gaming-gamemode", "Abrir configuração");
            object d = Reg(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled");
            if (d is int && (int)d == 1) yield return new Check(Pc, "Gravação em segundo plano", "warn", "O Windows grava o tempo todo", "Desligue se você não usa os clipes da Game Bar.", "ms-settings:gaming-gamedvr", "Abrir configuração");
        }
        static readonly string[][] Rivals = {
            new[] { "csclient-service", "CS Client" }, new[] { "togsboost", "TogsBoost" }, new[] { "TinyBoost*", "TinyBoost" }, new[] { "ProcessLasso", "Process Lasso" }, new[] { "ProcessGovernor", "Process Lasso" },
            new[] { "SmoothWizard", "SmoothWizard" }, new[] { "CSBoost", "CSBoost" }, new[] { "Hone", "Hone" }, new[] { "RazerCortex", "Razer Cortex" }, new[] { "CPUSetSetter", "CPUSetSetter" } };
        /// Programas que abrem com o Windows: lista Run menos os que o jogador desligou no Gerenciador de Tarefas.
        public static List<string> Startup()
        {
            const string run = @"Software\Microsoft\Windows\CurrentVersion\Run", off = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"; var l = new List<string>();
            foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
                using (var k = root.OpenSubKey(run)) using (var o = root.OpenSubKey(off))
                    if (k != null) foreach (string n in k.GetValueNames().Where(x => x != "" && x != "SecurityHealth")) { var b = o == null ? null : o.GetValue(n) as byte[]; if (b == null || b.Length == 0 || (b[0] & 1) == 0) l.Add(n); }
            return l;
        }
        public static Check AtStartup(int n) { return new Check(Pc, "Programas que abrem com o Windows", n > 5 ? "warn" : "ok", n == 1 ? "1 programa" : n + " programas", n > 5 ? "Desligue os que você não usa. Pesa mais em PC com pouca memória." : "", n > 5 ? "ms-settings:startupapps" : null, "Escolher"); }
        public static List<string> Running(IEnumerable<string> names)
        {
            var n = names.ToList();
            return Rivals.Where(r => n.Any(x => r[0].EndsWith("*") ? x.StartsWith(r[0].TrimEnd('*'), StringComparison.OrdinalIgnoreCase) : x.Equals(r[0], StringComparison.OrdinalIgnoreCase))).Select(r => r[1]).Distinct().ToList();
        }
        static IEnumerable<Check> Others()
        {
            yield return AtStartup(Startup().Count);
            var r = Running(Process.GetProcesses().Select(p => p.ProcessName));
            yield return r.Count == 0 ? new Check(Pc, "Outros otimizadores", "ok", "Nenhum aberto")
                : new Check(Pc, "Outros otimizadores", "warn", string.Join(", ", r) + (r.Count == 1 ? " está aberto" : " estão abertos"), "Dois otimizadores brigam pelos mesmos ajustes. Use um de cada vez.");
        }
        static IEnumerable<Check> Disk()
        {
            string exe = Game.Exe(); if (exe == null) yield break;
            var d = new DriveInfo(Path.GetPathRoot(exe)); long gb = d.AvailableFreeSpace >> 30; bool low = gb < 15;
            yield return new Check(Pc, "Espaço no disco do CS2", low ? "warn" : "ok", gb + " GB livres em " + d.Name.TrimEnd('\\'), low ? "Pouco espaço atrapalha atualizações e o cache de shaders." : "");
        }

        // ------------------------------------------------------------ CS2
        static IEnumerable<Check> GameChecks()
        {
            if (Game.Exe() == null) { yield return new Check(Cs, "Instalação", "bad", "CS2 não encontrado", "Instale o CS2 pela Steam."); yield break; }
            string f = Game.VideoFile(), low = f == null ? null : Video.Get(File.ReadAllText(f), "setting.r_low_latency");
            if (f != null) { string v = File.ReadAllText(f); yield return Screen(Video.Get(v, "setting.fullscreen"), Video.Get(v, "setting.coop_fullscreen"), Video.Get(v, "setting.nowindowborder")); var aa = Msaa(Video.Get(v, "setting.msaa_samples"), Shared()); if (aa != null) yield return aa; }
            foreach (var c in Launch(Game.UserOptions(), Nvidia.Present() ? low : null, Nvidia.Present())) yield return c;
        }
        /// No video integrado o MSAA e o grafico que mais pesou. Medido num 5700U: de 2x para desligado, +18% no FPS.
        public static Check Msaa(string samples, bool shared)
        {
            int n; if (!shared || !int.TryParse(samples, out n)) return null;
            return n <= 1 ? new Check(Cs, "Suavização de bordas (MSAA)", "ok", "Desligada")
                : new Check(Cs, "Suavização de bordas (MSAA)", "warn", "Em " + n + "x", "Pesa muito no vídeo integrado. Num Ryzen 7 5700U, desligar rendeu 18% de FPS. As bordas ficam mais serrilhadas. Os gráficos no Desempenho já desligam.");
        }
        public static Check Screen(string full, string coop, string borderless)
        {
            if (full == "1") return new Check(Cs, "Modo de tela", "ok", "Tela cheia");
            bool wide = coop == "1" || borderless == "1";
            return new Check(Cs, "Modo de tela", wide ? "info" : "warn", wide ? "Tela cheia em janela" : "Janela", "Em Tela cheia o jogo fala direto com o monitor. Dá para escolher em Jogar e comparar em Medir FPS." + (wide ? "" : " Se você usa janela por causa de uma overlay, deixe assim."));
        }
        public static IEnumerable<Check> Launch(string options, string reflex, bool nvidia = true)
        {
            Func<string, bool> has = o => Regex.IsMatch(options ?? "", @"(^|\s)" + Regex.Escape(o) + @"(\s|$)", RegexOptions.IgnoreCase);
            const string where = "Steam, CS2, Propriedades, Opções de inicialização.";
            if (nvidia && has("-noreflex")) yield return new Check(Cs, "NVIDIA Reflex", "warn", "Desligado pela opção -noreflex", "Com o Reflex, a NVIDIA anuncia até 35% menos atraso, em troca de um pouco de FPS. Tire a opção em " + where);
            else if (reflex == "0") yield return new Check(Cs, "NVIDIA Reflex", "warn", "Desligado no jogo", "Ligue em Vídeo, Vídeo avançado. Diminui o atraso do mouse, em troca de um pouco de FPS.");
            else if (reflex != null) yield return new Check(Cs, "NVIDIA Reflex", "ok", "Ligado");
            if (has("-threads")) yield return new Check(Cs, "Opção -threads", "info", "Você já define a sua", "O app respeita e não manda a dele.");
            var idle = new[] { "-high", "-nojoy", "-novid", "-tickrate", "-refresh", "-freq" }.Where(has).Where(o => o != "-novid").ToList();
            if (idle.Count > 0) yield return new Check(Cs, "Opções sem efeito no FPS", "info", string.Join(" ", idle), "Não atrapalham. Pode tirar em " + where);
            if (has("-allow_third_party_software")) yield return new Check(Cs, "Programas de terceiros", "info", "Liberados por -allow_third_party_software", "Deixe só se você precisa, por exemplo para gravar. Ela afrouxa o modo confiável da Valve.");
        }

        // ------------------------------------------------------------ FACEIT (artigo 23117181142556 do suporte)
        static IEnumerable<Check> Faceit()
        {
            string tpm = null; try { var t = Wmi("SELECT SpecVersion,IsEnabled_InitialValue FROM Win32_Tpm", @"root\cimv2\Security\MicrosoftTpm"); tpm = t.Count == 0 ? "" : Convert.ToString(t[0]["SpecVersion"]) + (false.Equals(t[0]["IsEnabled_InitialValue"]) ? " desligado" : ""); } catch { }
            yield return Tpm(tpm);
            object sb = Reg(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled"); bool secure = sb is int && (int)sb == 1;
            yield return new Check(Fc, "Secure Boot", secure ? "ok" : "bad", secure ? "Ligado" : "Desligado", secure ? "" : "A FACEIT exige. Liga na BIOS.");
            int vbs = -1; bool hvci = false;
            try { var g = Wmi("SELECT VirtualizationBasedSecurityStatus,SecurityServicesRunning FROM Win32_DeviceGuard", @"root\Microsoft\Windows\DeviceGuard").First(); vbs = Convert.ToInt32(g["VirtualizationBasedSecurityStatus"]); var r = g["SecurityServicesRunning"] as Array; hvci = r != null && r.Cast<object>().Any(x => Convert.ToInt32(x) == 2); } catch { }
            yield return new Check(Fc, "VBS", vbs == 2 ? "ok" : vbs < 0 ? "info" : "warn", vbs == 2 ? "Rodando" : vbs < 0 ? "Não deu para ler" : "Desligado", vbs == 2 ? "" : "A FACEIT cobra de alguns jogadores, em etapas. Ligue se ela pedir.");
            yield return new Check(Fc, "Integridade da memória", hvci ? "ok" : "info", hvci ? "Ligada" : "Desligada", hvci ? "" : "Só é obrigatória se o anti-cheat pedir.", hvci ? null : "windowsdefender://coreisolation", "Abrir configuração");
            yield return Build(Convert.ToInt32(Reg(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber")));
        }
        public static Check Tpm(string v)
        {
            if (v == null) return new Check(Fc, "TPM 2.0", "info", "Não deu para ler");
            bool ok = v.StartsWith("2.0") && !v.Contains("desligado");
            return new Check(Fc, "TPM 2.0", ok ? "ok" : "bad", ok ? "Ligado" : v == "" ? "Não encontrado" : v.Contains("desligado") ? "Desligado" : "Versão antiga", ok ? "" : "A FACEIT exige. Procure fTPM (AMD) ou PTT (Intel) na BIOS.");
        }
        public static Check Build(int b)
        {
            if (b >= 22000) return new Check(Fc, "Windows", "ok", "Windows 11");
            return b >= 19045 ? new Check(Fc, "Windows", "warn", "Windows 10 22H2", "A FACEIT só aceita com as atualizações estendidas (ESU) e prevê exigir o Windows 11 em outubro de 2027.")
                : new Check(Fc, "Windows", "bad", "Windows antigo", "A FACEIT pede o Windows 11, ou o 10 na versão 22H2 com ESU.");
        }
    }
}
