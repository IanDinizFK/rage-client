using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Rage
{
    /// Previa com dados de exemplo. Nao aplica, nao mede e nao salva.
    /// --preview: janela de verdade. --shot arquivo.png pagina [estado] [quadro=0.2] [tam=1000x680] [dpi=144] [foco=Go]: desenha fora da tela.
    static partial class App
    {
        static Func<double, Engine.Score> Around(double avg, double low) { return f => new Engine.Score { Avg = avg * f, Low = low * f }; }
        static void DemoData()
        {
            foreach (var t in Deep.All) { bool can = t.Id != "PkGameMode" && t.Id != "PkWindowed"; looks[t.Id] = new Deep.Status { Can = can, On = !can, Now = can ? "Padrão do Windows" : "Já está assim" }; El<CheckBox>(t.Id).IsChecked = t.Proven && t.Warn == null && can; }
            for (int i = 0; i < Modules.Length; i++) El<CheckBox>(Modules[i][0]).IsChecked = i < Proven; cap = flat = false; soft = threads = true; foreach (string n in new[] { "manter", "TelaManter", "CorManter", "Steam" }) Pick(n); // a previa nao mostra as escolhas deste PC
            history = new List<Measure> { new Measure { When = DateTime.Now.AddHours(-3).ToString("s"), Runs = 4, Off = 476, OffLow = 158, On = 521, OnLow = 175 }, new Measure { When = DateTime.Now.AddDays(-2).ToString("s"), Runs = 2, Off = 481, OffLow = 160, On = 488, OnLow = 161 }, new Measure { When = DateTime.Now.AddDays(-6).ToString("s"), Runs = 2, Off = 474, OffLow = 156, On = 449, OnLow = 139 } };
            games = new List<GameMatch> { new GameMatch { When = DateTime.Now.ToString("s"), Minutes = 41, Avg = 471, Low = 214, Big = 6, Small = 58, Suspect = "MsMpEng.exe" }, new GameMatch { When = DateTime.Now.AddHours(-2).ToString("s"), Minutes = 33, Avg = 498, Low = 231, Big = 0, Small = 0, Suspect = "" }, new GameMatch { When = DateTime.Now.AddDays(-1).ToString("s"), Minutes = 38, Avg = 455, Low = 187, Big = 19, Small = 102, Suspect = FrameStats.Disk } };
            var a = Engine.Trials(true, true, true, true); reports[0] = Pretend(a, 480, 160, new[] { 1.036, 1.063, 0.97, 1.08, 1.004, 1.0, 1.01 }); var b = Engine.TrialsWindows(false, true, false, true); reports[1] = Pretend(b, 480, 160, new[] { 1.04, 1.045, 1.12, 1.0, 0.996 });
            foreach (var r in reports) r.Of = r.Items.Count; shown.Clear(); Refresh();
        }
        /// O jogador ja clicou em Usar o melhor.
        static void DemoBest() { var o = Engine.Best(Read(), reports[0], reports[1]); foreach (var m in Modules) El<CheckBox>(m[0]).IsChecked = (bool)typeof(Options).GetField(m[0]).GetValue(o); cap = o.Cap; flat = o.Flat; soft = o.Soft; threads = o.Threads; Pick(Screens.First(x => x[1] == o.Screen)[0]); Refresh(); }
        static void DemoHalf() { reports[1] = null; reports[0].Of = 7; reports[0].Items.RemoveRange(4, 3); DemoBest(); }
        static Engine.Report Pretend(List<Engine.Trial> t, double avg, double low, double[] gain)
        {
            var r = new Random(4); Func<double, Engine.Score> s = f => new Engine.Score { Avg = avg * f * (1 + (r.NextDouble() - .5) * .012), Low = low * f * (1 + (r.NextDouble() - .5) * .03) };
            var x = Engine.Judge(t, Enumerable.Range(0, gain.Length + 1).Select(i => s(1)).ToList(), gain.Select(s).ToList()); x.When = DateTime.Now.ToString("s"); return x;
        }
        static readonly List<DispatcherTimer> waits = new List<DispatcherTimer>();
        static void Later(int ms, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; waits.Add(t); t.Tick += delegate { t.Stop(); waits.Remove(t); a(); }; t.Start(); }
        static readonly Dictionary<string, string> Said = new Dictionary<string, string> { { "Power", "plano ativo, 29 ajustes" }, { "Nvidia", "38 de 38 ajustes conferidos" }, { "Windows", "placa principal e DPI nativo" }, { "Services", "3 pausados" }, { "Video", "13 opções" }, { "Vibrance", "de 50% para 80%" }, { "Launch", "Aberto" }, { "Affinity", "CS2 nos threads 2, 4, 6, 8, 10, 12, 14" }, { "Background", "112 processos afastados do CS2" }, { "Calm", "9 programas com menos prioridade" } };
        static void DemoPlay(Options o)
        {
            var ids = steps.Keys.ToList(); Action<int> next = null;
            next = i =>
            {
                if (engine.Cancel || i >= ids.Count) { Later(engine.Cancel ? 300 : 8000, () => { engine.Active = engine.Cancel = false; EndPlay(); }); return; }
                OnStep(ids[i], "run", ids[i] == "Launch" ? (o.Faceit ? "Esperando você abrir" : "A Steam está abrindo o jogo") : ""); string s; Said.TryGetValue(ids[i], out s);
                Later(ids[i] == "Launch" ? 1800 : 420, () => { OnStep(ids[i], "ok", s ?? "pronto"); next(i + 1); });
            };
            Later(500, () => next(0));
        }
        static List<Servers.Live> DemoLive()
        {
            Func<string, string, string, int, int, Servers.Live> l = (net, host, map, people, max) => new Servers.Live { Address = "203.0.113." + (net == "fire" ? 1 : 2) + ":" + (27000 + people * 10 + map.Length), Net = net, Host = host, Map = map, People = people, Max = max, Ping = 45 };
            string p = "WARMUP.PRACC.COM [BR] MULTI-CFG DM !skins !fps", f = "-=★ FIREGAMES ★ RETAKE RIFLE ★ SKINS ★";
            return new List<Servers.Live> { l("pracc", p, "de_dust2", 18, 27), l("pracc", "WARMUP.PRACC.COM [BR] FFA DM MIRAGE !skins !fps", "de_mirage", 21, 26), l("pracc", p, "de_ancient", 0, 26), l("pracc", p, "de_inferno", 7, 27), l("fire", f, "de_mirage", 7, 9), l("fire", f, "de_dust2", 8, 9), l("fire", f, "de_inferno", 4, 9), l("fire", "-=★ FIREGAMES ★ RETAKE PISTOL ★ SKINS", "de_mirage", 5, 9), l("fire", "-=★ FIREGAMES ★ RETAKE ALL GUNS #02 ★ SKINS", "de_anubis", 9, 9), l("fire", f, "de_nuke", 0, 9), l("fire", f, "de_cache", 3, 9), l("fire", "-=★ FIREGAMES ★ RETAKE MULTICFG ★ SKINS", "de_vertigo", 2, 9) };
        }
        static void DemoBench()
        {
            if (Trying() || busy) return; int n = Is("Full") ? 4 : 2; runs = new Score[n]; current = 0; busy = true; engine.Active = true; Refresh(); Action<int> go = null; var order = Engine.Order(n);
            go = i => Later(1500, () => { if (engine.Cancel || i >= n) { engine.Active = engine.Cancel = false; EndBench(); return; } runs[i] = new Score { Avg = order[i] ? 527 : 478, Low = order[i] ? 181 : 159 }; current = Math.Min(n - 1, i + 1); Refresh(); go(i + 1); }); go(0);
        }

        // ------------------------------------------------------------ Imagem
        /// Monta o estado e devolve a ultima mudanca, para ver um quadro no meio dela.
        static Action Demo(string p, string s)
        {
            gameOpen = () => s == "aberto"; DemoData(); has = m => m != "3070389038"; string id = p == "otim" ? "Otim" : p == "treinar" ? "Treinar" : p == "medir" || p == "exportar" ? "Medir" : p == "raio" ? "Raio" : p == "pacote" ? "Pacote" : "Jogar"; if (s == "troca") { Nav(id == "Jogar" ? "Otim" : "Jogar"); return () => Nav(id); }
            Nav(id); var score = Around(492, 175);
            if (p == "otim" && s != "avancado" && s != "chave")
            {
                if (s == "nunca") { reports[0] = reports[1] = null; Refresh(); } else if (s == "nada") { foreach (var m in Modules) El<CheckBox>(m[0]).IsChecked = false; Refresh(); } else if (s != "falta" && s != "usar") DemoBest(); if (s == "faceit") Pick("Faceit"); if (s == "fechado") { More("Otim"); Nav("Pacote"); More("Otim"); } return s == "usar" ? (Action)UseBest : null;
            }
            if (p == "otim") { More("Otim"); foreach (var m in Modules) { var k = Engine.Peek(m[0]); Text(m[0] + "Now", k[0]); Text(m[0] + "Then", k[1]); } if (s == "chave") return () => { var c = El<CheckBox>("Dvr"); c.IsChecked = true; c.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, c)); }; }
            if (p == "ativ") { Text("LogText", "16:30:26   ✓ Energia no máximo: plano ativo, 29 ajustes\n16:30:27   ✓ Driver NVIDIA: 38 de 38 ajustes conferidos\n16:30:27   Abrindo o CS2\n16:30:41   ✓ CS2: Aberto\n16:30:42   ✓ Afastar outros programas: 112 processos afastados do CS2"); return () => OpenSide("Log"); }
            if (p == "treinar")
            {
                photosAsked = true; if (s != "semfoto") GivePhotos(Photos.Load(System.IO.Path.Combine(Game.CfgDir(), @"..\pak01_dir.vpk"), PhotoMaps())); if (s == "semfoto" || s == "bots" || s == "varre") { Pick("DmBots"); Pick("TabDm"); } if (s.StartsWith("cena")) return () => Pick("M" + book.Maps.First(m => m.Scene == s.Substring(4)).Id);
                if (s == "baixar") Pick("M3070389038"); if (s == "rotina" || s == "completa") { Pick("TabPlan"); step = s == "rotina" ? 1 : 3; Refresh(); } if (s == "dm" || s == "servidor" || s == "retake") GiveLive(DemoLive(), true); if (s == "dm") Pick("TabDm"); if (s == "retake" || s == "procurando") Pick("TabRetake"); if (s == "aovivo") { Pick("TabRetake"); return () => { offline = false; AskLive(true, true); for (int i = 0; asking && i < 600; i++) { System.Threading.Thread.Sleep(50); Settle(); } offline = true; }; } if (s == "lotou") { GiveLive(DemoLive(), true); Pick("TabRetake"); return () => { var l = DemoLive(); l.First(x => x.Address == chosen["retake"]).People = 9; GiveLive(l, false); Refresh(); }; } if (s == "semrede") { GiveLive(new List<Servers.Live>(), true); Pick("TabRetake"); } if (s == "cheio") { var full = DemoLive(); foreach (var l in full) l.People = l.Max; GiveLive(full, true); Pick("TabRetake"); } if (s.StartsWith("granadas")) { Pick("TabNade"); foreach (var x in s.Split(':').Skip(1)) Pick(x.StartsWith("de_") ? "Nade" + x : "Kind" + x); } if (s == "varre") { return () => Pick("Dmde_nuke"); }
                if (s == "servidor") { servers = new List<Train.Server> { new Train.Server { Name = "Servidor de exemplo", Address = "203.0.113.7:27015" }, new Train.Server { Name = "DM só headshot", Address = "dm.exemplo.net:27015" } }; ServerRows(); Pick("TabDm"); return () => El<ScrollViewer>("PaneDm").ScrollToEnd(); } if (s == "aberto") return () => TrainView(true);
                if (s == "fim") { training = Plan(); Nav("Jogar"); busy = true; BeginSteps(Read()); playing = DateTime.Now.AddMinutes(-7); return EndPlay; } return null;
            }
            if (p == "raio")
            {
                if (s == "aqui") { var l = Checkup.Run(); return () => XRayView(l); }
                var x = new List<Check> { Checkup.Hz(true, 1920, 1080, 60, 200), Checkup.Ram(32, 2, 2133, 3200), Checkup.Cable("NVIDIA GeForce RTX 5060 Ti", "AMD Radeon(TM) Graphics", false), Checkup.Driver("NVIDIA GeForce RTX 5060 Ti", DateTime.Now.AddDays(-400), DateTime.Now), Checkup.Tpm(""), Checkup.AtStartup(3), Checkup.Build(26100), Checkup.Screen("1", "0", "0") }; return () => XRayView(x);
            }
            if (p == "pacote")
            {
                if (s == "") { return null; } if (s == "tudo") { foreach (var k in looks.Values) { k.Can = false; k.Now = "Já está assim"; } Refresh(); return null; }
                if (s == "aviso") { El<CheckBox>("PkHvci").IsChecked = true; Refresh(); return PackGo; }
                if (s == "medindo") { busy = true; packAt = 1; packRun = "Corrida 1 de 3"; Refresh(); return null; }
                if (s == "erro") { packError = "Não deu certo: a medição não terminou e nada foi mudado."; Refresh(); return null; }
                pack = new Deep.State { At = DateTime.UtcNow.AddYears(s == "reiniciar" || s == "clique" || s == "voltando" ? 1 : -1).ToString("o"), Undone = s == "voltando", Ids = Deep.All.Where(t => t.Id == "PkHags" || t.Id == "PkMemory").Select(t => t.Id).ToList(), Before = { score(1), score(1.004), score(.997) } };
                if (s == "sem") pack.Before.Clear(); if (s == "pronto") pack.After.AddRange(new[] { score(1.031), score(1.028), score(1.035) }); if (s == "piorou") pack.After.AddRange(new[] { score(.95), score(.956), score(.948) }); if (s == "empate") pack.After.AddRange(new[] { score(1.001), score(.998), score(1.004) });
                if (s == "clique") { PackGo(); return null; } return Refresh;
            }
            if (p == "exportar")
            {
                ExportStage("ask"); if (s == "vazio") { history.Clear(); reports[0] = reports[1] = null; ExportStage("ask"); } if (s == "lendo") { OpenSide("Export"); ExportStage("build"); return null; }
                if (s == "ler" || s == "salvo") { ExportReady("{\n  \"leiaMe\": \"Dados de teste do RAGE CLIENT. O app não enviou nada: você escolhe se quer mandar este arquivo. Confira antes de publicar.\",\n  \"formato\": 1,\n  \"versaoDoApp\": \"1.5.0\",\n  \"pc\": {\n    \"processador\": {\n      \"modelo\": \"AMD Ryzen 7 5800X\",\n      \"nucleos\": 8,\n      \"threads\": 16\n    }\n  },\n  \"medicoes\": [\n    { \"haHoras\": 3.1, \"corridas\": 4, \"sem\": 476, \"com\": 521 }\n  ]\n}"); if (s == "salvo") { saved = @"D:\Documentos\rage-client-dados-2026-12-30-1430.json"; ExportStage("saved"); } }
                return () => OpenSide("Export");
            }
            if (p == "medir")
            {
                if (s == "") return null; if (s == "usar") return UseBest; if (s == "aplicar") { UseBest(); return ApplyBest; } if (s == "fechado") { More("Medir"); Pick("Win"); More("Medir"); return null; } if (s == "melhor") { DemoBest(); return null; } if (s == "metade") { DemoHalf(); return null; } if (s == "metadeusar") { DemoHalf(); El<CheckBox>("Affinity").IsChecked = false; return UseBest; } if (s == "avancado") { More("Medir"); return null; }
                if (s != "win" && s != "cada" && s != "nunca" && s != "meio") Pick("Quick");
                if (s == "vazio") { history.Clear(); shown.Clear(); Refresh(); return null; } if (s == "precisa") { Pick("Full"); return null; } if (s == "partidas") { Pick("Games"); return null; } if (s == "sempartidas") { games.Clear(); Pick("Games"); return null; }
                if (s == "win") { Pick("Win"); return null; } if (s == "cada") { Pick("Each"); return null; } if (s == "nunca") { reports[0] = reports[1] = null; history.Clear(); Pick("Each"); Refresh(); return null; }
                if (s == "piorou" || s == "empate") { history.RemoveRange(0, s == "empate" ? 1 : 2); shown.Clear(); Refresh(); return null; }
                if (s == "meio") { var t = Engine.Trials(true, true, true, true); report = Pretend(t.Take(3).ToList(), 480, 160, new[] { 1.036, 1.063, 0.97 }); trials = t; total = 16; done = 8; trying = t[3].Name; busy = true; fresh = report.Items.Select(i => i.Id).ToList(); Refresh(); return null; }
                if (s == "rodando") { runs = new Score[4]; runs[0] = new Score { Avg = 478, Low = 159 }; runs[1] = new Score { Avg = 527, Low = 181 }; current = 2; busy = true; Refresh(); return null; }
                if (s == "aquecendo") { runs = new Score[4]; warming = true; current = 0; busy = true; Refresh(); return null; }
                if (s == "fim") { runs = new Score[2]; current = 0; busy = true; Refresh(); return () => { runs[0] = new Score { Avg = 478, Low = 159 }; runs[1] = new Score { Avg = 527, Low = 181 }; EndBench(); }; }
                return null;
            }
            if (p != "jogar") return null;
            if (s != "falta" && s != "primeira" && s != "usar") DemoBest(); if (s == "usar") return UseBest; if (s == "primeira") { history.Clear(); reports[0] = reports[1] = null; Refresh(); } if (s == "metade") DemoHalf(); if (s == "mudar") { Pick("competitivo"); More("Jogar"); }
            if (s == "reiniciar" || s == "medir") { pack = new Deep.State { At = DateTime.UtcNow.AddYears(s == "medir" ? -1 : 1).ToString("o"), Ids = new List<string> { "PkHags" }, Before = { score(1), score(1.004), score(.997) } }; Refresh(); return null; }
            if (s == "vazio") { history.Clear(); Refresh(); } if (s == "ip") { Pick("Ip"); El<TextBox>("Address").Text = "1.2.3.4:27015"; } if (s == "ipruim") Pick("Ip"); if (s == "esticada") { Pick("TelaEsticada"); Pick("Ip"); }
            if (s != "run" && s != "faceit" && s != "jogo" && s != "fim" && s != "entra") return null;
            Pick("competitivo"); Pick("Cor80"); foreach (var m in Modules) El<CheckBox>(m[0]).IsChecked = Said.ContainsKey(m[0]) && m[0] != "Services"; if (s == "faceit") Pick("Faceit"); busy = true; Action begin = () => { BeginSteps(Read()); Say("Headline", "Preparando"); Text("Sub", "O CS2 abre sozinho em seguida."); Refresh(); }; if (s == "entra") return begin; begin();
            foreach (var k in s == "run" ? new[] { "Power" } : steps.Keys.Where(k => k != "Launch" && !After.Contains(k)).ToArray()) Paint(k, "ok", Said[k]); if (s == "run") { Paint("Nvidia", "run", ""); Bars(); return () => OnStep("Nvidia", "ok", Said["Nvidia"]); }
            if (s == "faceit") { return () => OnStep("Launch", "run", "Esperando você abrir"); }
            foreach (var k in steps.Keys.ToList()) OnStep(k, k == "Background" && s == "fim" ? "fail" : k == "Vibrance" ? "skip" : "ok", k == "Vibrance" ? "já estava assim" : k == "Background" && s == "fim" ? "O Windows não deixou" : Said[k]); if (s == "fim") { playing = DateTime.Now.AddMinutes(-41); return EndPlay; }
            return null;
        }
        static void Shot(string[] a)
        {
            var named = a.Skip(3).Where(x => x.Contains("=")).ToDictionary(x => x.Split('=')[0], x => x.Split('=')[1]); string state = a.Skip(3).FirstOrDefault(x => !x.Contains("=")) ?? "", v; bool open = a[2] == "abertura"; var c = CultureInfo.InvariantCulture;
            if (named.TryGetValue("tam", out v)) { w.Width = double.Parse(v.Split('x')[0], c); w.Height = double.Parse(v.Split('x')[1], c); }
            w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -9000; w.ShowInTaskbar = false; w.ShowActivated = false; var last = Demo(a[2], open ? "" : state); w.Show(); Settle();
            if (named.TryGetValue("quadro", out v)) { Move.Still = double.Parse(v, c); }
            if (last != null) last(); if (open) { Open(); Settle(); Aim(); opening.SetValue(Opening.TProperty, double.Parse(state, c)); } Settle();
            double dpi = named.TryGetValue("dpi", out v) ? double.Parse(v, c) : 96; var e = El<Grid>("Root"); Visual all = e;
            if (named.TryGetValue("foco", out v)) // contorno de quem navega pelo teclado
            {
                typeof(System.Windows.Input.KeyboardNavigation).GetProperty("AlwaysShowFocusVisual", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).SetValue(null, true, null);
                w.Activate(); El<Control>(v).Focus(); Settle(); all = (Visual)VisualTreeHelper.GetChild(w, 0);
            }
            var b = new RenderTargetBitmap((int)(e.ActualWidth * dpi / 96), (int)(e.ActualHeight * dpi / 96), dpi, dpi, PixelFormats.Pbgra32); b.Render(all);
            var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(a[1])) png.Save(f); w.Close();
        }
        static void Settle() { w.Dispatcher.Invoke(new Action(() => { }), DispatcherPriority.ApplicationIdle); }
    }
}
