using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("RAGE CLIENT")]
[assembly: AssemblyProduct("RAGE CLIENT")]
[assembly: AssemblyVersion("0.6.0.0")]

namespace Rage
{
    /// Janela e fluxo. Desenho das listas em Views.cs, paineis por cima em Panels.cs, previa em Preview.cs, movimento em Move.cs.
    static partial class App
    {
        const string SettingsKey = @"HKEY_CURRENT_USER\Software\RageClient";
        static readonly CultureInfo Br = new CultureInfo("pt-BR");
        static readonly string[] Pages = { "Jogar", "Treinar", "Otim", "Pacote", "Medir", "Raio" }; // na ordem do topo. Otim e Pacote sao abas da mesma pagina
        static readonly string[][] Presets = {
            new[] { "manter", "Não mexe nos seus gráficos." },
            new[] { "competitivo", "MSAA 4x e sombras altas para ver o inimigo, resto no mínimo." },
            new[] { "desempenho", "Tudo no mínimo. Para PC fraco." },
            new[] { "equilibrado", "Texturas, partículas e oclusão no médio." } };
        // id, nome, o que faz
        static readonly string[][] Modules = {
            new[] { "Power", "Energia no máximo", "CPU sem economia, e nada de poupar em USB, PCIe e disco" },
            new[] { "Nvidia", "Driver NVIDIA", "Desempenho máximo só no CS2, sem G-SYNC e sem limite de FPS" },
            new[] { "Affinity", "Núcleos só para o jogo", "Um thread por núcleo, longe do núcleo 0, onde o Windows trabalha" },
            new[] { "Background", "Afastar outros programas", "Discord e navegador vão para os núcleos que o CS2 menos usa" },
            new[] { "Windows", "Placa de vídeo e DPI", "O CS2 sempre na placa principal, sem o Windows redimensionar a tela" },
            new[] { "Services", "Pausar serviços", "Busca do Windows, SysMain e telemetria param enquanto você joga" },
            new[] { "Calm", "Outros programas com menos prioridade", "O CS2 passa na frente deles. Discord, voz e música ficam de fora" },
            new[] { "Dvr", "Sem gravação da Game Bar", "O Windows não grava clipes enquanto você joga" },
            new[] { "Fso", "Sem otimizações de tela cheia", "Só faz diferença com o CS2 em tela cheia" } };
        const int Proven = 5; // dali em diante, so vale ligar se ajudou na medicao
        static readonly string[][] Screens = {
            new[] { "TelaManter", "manter", "Não mexe na resolução nem no modo de tela." },
            new[] { "TelaCheia", "cheia", "O CS2 abre em tela cheia, na sua resolução." },
            new[] { "TelaEsticada", "esticada", "O CS2 abre em 1280 x 960, tela cheia. Se você já joga em 4:3 menor, a sua resolução fica. Se aparecerem barras pretas, escolha Tela inteira em Ajustar tamanho e posição, no painel da placa de vídeo." } };
        static readonly string[][] Colors = {
            new[] { "CorManter", "0", "Não mexe nas cores. As outras opções pedem placa NVIDIA." }, new[] { "Cor65", "65", "Um pouco mais vivas. Só em placa NVIDIA." }, new[] { "Cor80", "80", "Bem vivas, os inimigos destacam mais. Só em placa NVIDIA." }, new[] { "Cor100", "100", "No máximo da placa. Só em placa NVIDIA." } };

        static Window w; static readonly Engine engine = new Engine();
        static List<Measure> history = new List<Measure>();
        static Score[] runs; static int current = -1; static bool warming; static Options used; // medicao em andamento
        static readonly Engine.Report[] reports = new Engine.Report[2]; static int set; // 0 = nossas otimizacoes (Each), 1 = tela e Windows (Win)
        static Engine.Report report { get { return reports[set]; } set { reports[set] = value; } }
        static List<GameMatch> games = new List<GameMatch>(); static int winRuns = 14;
        static List<Engine.Trial> trials; static int done, total; static string trying; // uma por uma
        static bool cap, flat; // energia: segurar a CPU em PC sem placa dedicada, tambem escolhido pela medicao
        static bool soft, threads = true; // como prender os nucleos: escolhido pela medicao
        static bool busy; static DateTime playing; static string page = "Jogar", rivals = "";
        static string work = ""; // o que esta sendo feito fora da partida e da medicao
        static Func<bool> gameOpen = () => Game.Find() != null; // a foto responde por conta propria, com ou sem o CS2 aberto neste PC
        static bool preview; // --shot e --preview: nada e aplicado, medido nem salvo
        class Score { public double Avg, Low; }

        static T El<T>(string n) where T : class { return w.FindName(n) as T; }
        static Brush Br_(string n) { return (Brush)w.FindResource(n); }
        static void Text(string n, string s) { El<TextBlock>(n).Text = s; }
        static void Show(string n, bool on) { El<FrameworkElement>(n).Visibility = on ? Visibility.Visible : Visibility.Collapsed; }
        static bool Seen(string n) { return El<FrameworkElement>(n).Visibility == Visibility.Visible; }
        static bool Is(string radio) { return El<RadioButton>(radio).IsChecked == true; }
        static void Pick(string radio) { El<RadioButton>(radio).IsChecked = true; }
        static void Click(string n, Action a) { El<Button>(n).Click += delegate { a(); }; }
        static void Ui(Action a) { w.Dispatcher.BeginInvoke(a); }
        /// Texto que muda de estado: o novo sobe para o lugar.
        static void Say(string n, string s) { var t = El<TextBlock>(n); if (t.Text == s) return; bool first = t.Text == ""; Tell(n, s); if (!first) Move.Enter(t, 0, 14); }
        /// Muda o texto e avisa o leitor de tela.
        static void Tell(string n, string s)
        {
            var t = El<TextBlock>(n); if (t.Text == s) return; t.Text = s; AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite);
            var p = System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(t); if (p != null) p.RaiseAutomationEvent(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged);
        }

        [STAThread]
        static void Main(string[] args)
        {
            bool shot = args.Length >= 3 && args[0] == "--shot"; preview = shot || args.Contains("--preview");
            bool first; if (Application.ResourceAssembly == null) Application.ResourceAssembly = Assembly.GetExecutingAssembly();
            using (new Mutex(true, preview ? @"Local\RageClientPreview" : @"Local\RageClient", out first))
            {
                if (!first && !preview) { MessageBox.Show("O RAGE CLIENT já está aberto.", "RAGE CLIENT"); return; }
                // As pecas de Controls.cs sao achadas pelo nome do .exe, que muda na previa
                using (var s = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))) w = (Window)XamlReader.Parse(s.ReadToEnd().Replace("assembly=RageClient", "assembly=" + Assembly.GetExecutingAssembly().GetName().Name));
                w.Icon = BitmapFrame.Create(new Uri("pack://application:,,,/favicon-64.png"));
                w.Width = Math.Min(w.Width, SystemParameters.WorkArea.Width); w.Height = Math.Min(w.Height, SystemParameters.WorkArea.Height);
                BuildRows(); BuildPack(); BuildTrain(); Load(); LoadServers();
                Text("Hardware", Cpu.Model().Replace(" 8-Core Processor", "").Replace("(R)", "").Replace("(TM)", ""));
                engine.Log += s => Ui(() => { var t = El<TextBlock>("LogText"); t.Text += (t.Text == "" ? "" : "\n") + DateTime.Now.ToString("HH:mm:ss") + "   " + Friendly(s); El<ScrollViewer>("Scroll").ScrollToEnd(); });
                engine.Progress += (id, state, detail) => Ui(() => OnStep(id, state, detail));
                engine.Played += m => Ui(() => { games.Insert(0, m); if (games.Count > 30) games.RemoveAt(30); Save(); Refresh(); });
                Wire(); Move.Off = offline = shot; Refresh();
                if (shot) { Shot(args); return; }

                var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                clock.Tick += delegate { Tick(); }; clock.Start();
                bool open = Game.Find() != null; Move.Quiet = open; if (Move.On) Open();
                if (preview) DemoData(); else w.Loaded += delegate { if (engine.LoadJournal()) Work("Desfazendo a última sessão", engine.Restore); };
                w.Loaded += delegate { Peek(); El<Button>("Go").Focus(); if (!preview) Task.Run(() => Deep.Load()).ContinueWith(t => { if (!t.IsFaulted) Ui(() => { if (pack == null) pack = t.Result; Refresh(); }); }); }; // o pacote pode estar esperando reinicio ou medicao
                w.Closing += delegate { if (preview) return; Save(); engine.Cancel = true; for (int i = 0; i < 300 && engine.Active; i++) Thread.Sleep(100); };
                new Application().Run(w);
            }
        }

        // ------------------------------------------------------------ Abertura
        static Opening opening;
        static void Open()
        {
            var b = El<TextBlock>("Brand"); opening = new Opening(b.Text, new Typeface(b.FontFamily, b.FontStyle, b.FontWeight, b.FontStretch), b.FontSize) { Mascot = El<Image>("Mascot").Source };
            RenderOptions.SetBitmapScalingMode(opening, BitmapScalingMode.HighQuality); System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(opening, true); El<Grid>("Root").Children.Add(opening); b.Opacity = 0;
            w.ContentRendered += delegate { if (opening != null) { Aim(); opening.Start(EndOpening); } };
            w.PreviewMouseDown += (s, e) => { if (opening != null) { EndOpening(); e.Handled = true; } };
            w.PreviewKeyDown += (s, e) => { if (opening != null) { EndOpening(); e.Handled = true; } };
            w.SizeChanged += delegate { if (opening != null && opening.Button.Width > 0) Aim(); };
        }
        /// Onde o botao, o nome e o mascote ficam agora.
        static void Aim()
        {
            var root = El<Grid>("Root"); Func<string, Rect> at = n => { var e = El<FrameworkElement>(n); return e.TransformToAncestor(root).TransformBounds(new Rect(e.RenderSize)); };
            opening.Button = at("Go"); opening.Word = at("Brand"); opening.Art = at("Mascot"); opening.InvalidateVisual();
        }
        static void EndOpening() { if (opening == null) return; var o = opening; opening = null; o.BeginAnimation(Opening.TProperty, null); El<Grid>("Root").Children.Remove(o); El<TextBlock>("Brand").Opacity = 1; }

        static void Wire()
        {
            foreach (string n in new[] { "Jogar", "Treinar", "Medir", "Raio" }) { string id = n; El<RadioButton>("Nav" + n).Checked += delegate { Go(id); }; }
            El<RadioButton>("NavOtim").Checked += delegate { Go(Is("TabWin") ? "Pacote" : "Otim"); };
            El<RadioButton>("TabGame").Checked += delegate { if (Is("NavOtim")) Go("Otim"); }; El<RadioButton>("TabWin").Checked += delegate { if (Is("NavOtim")) Go("Pacote"); };
            foreach (string n in Presets.Select(p => p[0]).Concat(Screens.Concat(Colors).Select(x => x[0])).Concat(new[] { "Quick", "Full", "Games", "Steam", "Faceit" })) El<RadioButton>(n).Checked += delegate { Refresh(); };
            El<RadioButton>("Each").Checked += delegate { set = 0; Refresh(); };
            El<RadioButton>("Win").Checked += delegate { set = 1; if (!preview) Task.Run(() => Engine.TrialsWindowsHere().Count * 2 + 2).ContinueWith(t => { if (!t.IsFaulted) Ui(() => { winRuns = t.Result; Refresh(); }); }); Refresh(); };
            El<RadioButton>("Ip").Checked += delegate { Refresh(); El<TextBox>("Address").Focus(); }; El<TextBox>("Address").TextChanged += delegate { Refresh(); };
            Click("PackGo", PackGo); Click("PackAlt", PackAlt); Click("Point", () => Work("Criando o ponto de restauração", engine.RestorePoint));
            Click("UseBest", UseBest); Click("Retest", Bench); Click("Again", () => EachBench(true)); Click("RaioAgain", XRay);
            Click("MoreJogar", () => More("Jogar")); Click("MoreOtim", () => More("Otim")); Click("MoreMedir", () => More("Medir"));
            Click("ToOtim", () => Nav("Otim")); Click("ToMedir", () => { Pick("Quick"); Nav("Medir"); }); Click("Go", () => { training = null; Play(); });
            Click("Stop", () => { if (engine.Active) { engine.Cancel = true; El<Button>("Stop").IsEnabled = false; Say("Headline", "Desfazendo"); Refresh(); } else { Show("RunPanel", false); Show("IdlePanel", true); if (training != null) { training = null; Nav("Treinar"); return; } Refresh(); Move.Enter(El<FrameworkElement>("IdlePanel"), -20, 0); } });
            Click("OpenGame", () => { El<Button>("OpenGame").IsEnabled = false; Text("Sub", "A Steam está abrindo o CS2."); if (!preview) Task.Run(() => Game.Launch("")); });
            Click("Bench", () => { if (engine.Active) { engine.Cancel = true; El<Button>("Bench").IsEnabled = false; } else Bench(); });
            Click("Undo", () => Work("Desfazendo", () => { engine.LoadJournal(); engine.Restore(); })); Click("Shaders", () => Work("Limpando shaders", engine.ClearShaders));
            Click("Copy", () => { try { Clipboard.SetText(El<TextBlock>("LogText").Text); El<Button>("Copy").Content = "Copiado"; } catch { } });
            Click("WinMin", () => w.WindowState = WindowState.Minimized); Click("WinMax", () => w.WindowState = w.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized); Click("WinClose", w.Close);
            // Maximizada, a janela sem borda passa 7 px da tela
            w.StateChanged += delegate { El<Grid>("Root").Margin = new Thickness(w.WindowState == WindowState.Maximized ? 7 : 0); Hush(gameOpen()); if (w.WindowState != WindowState.Minimized) Tick(); };
            El<Grid>("Root").SizeChanged += (s, e) => Fit(e.NewSize);
            WirePanels(); WireMotion();
        }
        /// Resposta do clique nos botoes e nas chaves. O resto do movimento sai de quem muda o estado.
        static void WireMotion()
        {
            Action<object, bool> press = (o, down) => { var b = Up<Button>(o as DependencyObject); if (b != null && b.IsEnabled && b.Style != w.FindResource("Chrome")) Move.Press(b, down); };
            w.PreviewMouseLeftButtonDown += (s, e) => press(e.OriginalSource, true); w.AddHandler(UIElement.LostMouseCaptureEvent, new System.Windows.Input.MouseEventHandler((s, e) => press(e.OriginalSource, false)));
            w.AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, new RoutedEventHandler((s, e) =>
            {
                var c = e.OriginalSource as CheckBox; var k = c == null ? null : c.Template.FindName("k", c) as FrameworkElement; if (k == null || !Move.On) return;
                var t = new TranslateTransform(); k.RenderTransform = t; Move.Play(t, TranslateTransform.XProperty, c.IsChecked == true ? -20 : 20, 0, Move.Fast + 40, Move.Out);
            }));
        }
        /// Janela grande: paginas e barra crescem juntas, e a margem esquerda continua a do nome no topo. O mascote nao cobre as opcoes.
        static void Fit(Size z)
        {
            double k = Math.Max(1, Math.Min(1.3, Math.Min(z.Width / 1160, z.Height / 760))); k = Math.Round(k, 2); var t = new ScaleTransform(k, k); t.Freeze();
            El<Grid>("Pages").LayoutTransform = t; El<Border>("Bar").LayoutTransform = t; El<Grid>("Pages").Margin = new Thickness(40 - 40 * k, 0, 40 - 40 * k, 0);
            El<Image>("Mascot").Height = Math.Min(640, Math.Min(z.Height * .64, (z.Width - 580 * k) * .95));
        }
        static T Up<T>(DependencyObject d) where T : DependencyObject { while (d != null && !(d is T)) d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d); return d as T; }

        /// Com jogo aberto ou janela minimizada, nada anima.
        static void Hush(bool open) { Move.Quiet = open || w.WindowState == WindowState.Minimized; }
        static void Nav(string id) { if (id == "Otim" || id == "Pacote") Pick(id == "Otim" ? "TabGame" : "TabWin"); Pick("Nav" + (id == "Pacote" ? "Otim" : id)); }
        static void Go(string id)
        {
            if (id == "Pacote") more.Add("Otim");
            string from = page; page = id; bool tab = (id == "Otim" || id == "Pacote") && (from == "Otim" || from == "Pacote") && from != id;
            Show("PageJogar", id == "Jogar"); Show("PageTreinar", id == "Treinar"); Show("PageOtim", id == "Otim" || id == "Pacote"); Show("PageMedir", id == "Medir"); Show("PageRaio", id == "Raio"); OtimPane();
            if (from != id)
            {
                double side = Array.IndexOf(Pages, id) > Array.IndexOf(Pages, from) ? 32 : -32; // vem do lado para onde o marcador andou
                Move.Enter(El<FrameworkElement>(tab ? (id == "Pacote" ? "PanePack" : more.Contains("Otim") ? "PaneGame" : "PaneSimple") : id == "Pacote" ? "PageOtim" : "Page" + id), side, 0);
                var stage = El<Grid>("Stage"); stage.Visibility = Visibility.Visible; stage.Opacity = 1;
                if (id == "Jogar") Move.Play(stage, UIElement.OpacityProperty, 0, 1, Move.Slow, Move.Out);
                else if (from == "Jogar") Move.Play(stage, UIElement.OpacityProperty, 1, 0, Move.Fast, Move.Out, 0, () => { if (page != "Jogar") stage.Visibility = Visibility.Collapsed; }); else stage.Visibility = Visibility.Collapsed;
            }
            armed = false; Refresh(); if (preview) return;
            if (id == "Otim" && !busy && !engine.Active) Peek();
            if (id == "Raio") XRay();
            if (id == "Pacote" && !busy) PackPeek();
            if (id == "Medir") Task.Run(() => Checkup.Running(System.Diagnostics.Process.GetProcesses().Select(p => p.ProcessName))).ContinueWith(t => Ui(() => { rivals = t.IsFaulted ? "" : string.Join(", ", t.Result); Refresh(); }));
        }

        // ------------------------------------------------------------ Jogar
        static void Play()
        {
            Save(); var o = Read(); if (training != null) { o.Plan = training; o.Server = training.Kind == "servidor" ? Game.Connect(training.Map) ?? "" : ""; }
            BeginSteps(o); busy = true; engine.Active = true; playing = DateTime.MinValue;
            Say("Headline", "Preparando"); Text("Sub", training != null ? "O CS2 abre sozinho em " + training.Name + "." : o.Faceit ? "Falta pouco para abrir o jogo." : "O CS2 abre sozinho em seguida.");
            Refresh(); if (preview) { DemoPlay(o); return; }
            Task.Run(() => engine.Run(o)).ContinueWith(t => Ui(EndPlay));
        }
        static readonly string[] After = { "Affinity", "Background", "Calm" }; // entram com o jogo ja aberto
        static void BeginSteps(Options o)
        {
            var box = El<StackPanel>("Steps"); box.Children.Clear(); steps.Clear();
            foreach (var m in Modules.Where(m => !After.Contains(m[0]) && On(m[0]))) AddStep(box, m[0], m[1]);
            if (o.Preset != "manter" || o.Screen != "manter") AddStep(box, "Video", o.Preset == "manter" ? "Tela do CS2" : "Gráficos: " + ((string)El<RadioButton>(o.Preset).Content).ToLower());
            if (o.Vibrance > 0) AddStep(box, "Vibrance", "Vibrance");
            AddStep(box, "Launch", "Abrir o CS2");
            foreach (var m in Modules.Where(m => After.Contains(m[0]) && !(m[0] == "Affinity" && o.Faceit) && On(m[0]))) AddStep(box, m[0], m[1]);
            Show("IdlePanel", false); Show("RunPanel", true);
            for (int i = 0; i < box.Children.Count; i++) Move.Enter((FrameworkElement)box.Children[i], 0, 12, Move.Base, Math.Min(i, 7) * 28);
            var b = El<Button>("Stop"); b.IsEnabled = true; b.Content = "Desligar e desfazer";
        }
        static void OnStep(string id, string state, string detail)
        {
            if (runs != null || trying != null || packRun != null) return; // passos de uma medicao, nao de uma partida
            Paint(id, state, detail);
            if (id == "Launch")
            {
                bool wait = state == "run" && current < 0 && Is("Faceit") && training == null;
                Show("OpenGame", wait); El<Button>("OpenGame").IsEnabled = true;
                if (wait) { Say("Headline", "Agora abra o CS2"); Text("Sub", "Tudo pronto. Entre na partida pelo FACEIT ou abra o jogo aqui, com o anti-cheat já ligado."); }
            }
            if (id == "Launch" && state == "ok" && current < 0) { playing = DateTime.Now; Text("Headline", training == null ? "Em jogo" : "Treinando"); Text("Sub", "Deixe o app aberto. Pode minimizar."); Hush(!preview); if (!preview) w.WindowState = WindowState.Minimized; }
            Bars();
        }
        static void EndPlay()
        {
            bool played = playing != DateTime.MinValue; var time = DateTime.Now - playing; busy = false; playing = DateTime.MinValue;
            bool left = !preview && engine.LoadJournal(); Hush(gameOpen());
            Show("OpenGame", false); bool train = training != null; if (train) TrainEnd(played); Say("Headline", left ? "Faltou desfazer" : played ? train ? "Treino encerrado" : "Partida encerrada" : "O jogo não abriu");
            Text("Sub", left ? "Feche o CS2 e clique em Desfazer tudo, em Otimizações." : (played ? (train ? "Você treinou por " : "Você jogou por ") + Math.Max(1, (int)time.TotalMinutes) + " min. " : "") + (played && !train && games.Count > 0 && DateTime.Parse(games[0].When) > DateTime.Now.AddMinutes(-1) ? Math.Round(games[0].Avg) + " FPS de média, " + games[0].Big + " engasgos grandes. " : "") + "Seu PC voltou ao que era.");
            var b = El<Button>("Stop"); b.IsEnabled = true; b.Content = train ? "Voltar ao treino" : "Voltar"; Refresh();
        }

        // ------------------------------------------------------------ Otimizacoes
        static void Peek()
        {
            Task.Run(() => { foreach (var m in Modules) { string id = m[0]; var p = Engine.Peek(id); Ui(() => { if (id == "Nvidia" && nvidia == (p[1] == "Não se aplica")) { nvidia = !nvidia; Refresh(); } Text(id + "Now", p[0]); Text(id + "Then", p[1] + (id == "Affinity" && soft && p[1].Contains("exclusivos") ? ", flexível" : id == "Power" && flat ? ", CPU sem turbo" : id == "Power" && cap ? ", CPU até 3 GHz" : "")); }); } });
        }
        static bool On(string id) { return El<CheckBox>(id).IsChecked == true; }
        static void Work(string status, Action a)
        {
            busy = true; work = status + "…"; Refresh(); Text("ToolHint", work);
            Task.Run(() => { try { if (preview) Thread.Sleep(900); else a(); } catch (Exception e) { Ui(() => Text("ToolHint", e.Message)); } }).ContinueWith(t => Ui(() => { busy = false; work = ""; Text("ToolHint", "Pronto. Os detalhes estão em Atividade."); Refresh(); Peek(); }));
        }

        // ------------------------------------------------------------ Pacote Windows
        static Dictionary<string, Deep.Status> looks = new Dictionary<string, Deep.Status>(); static Deep.State pack; static string packRun, packError = "", peekError = ""; static int packAt; static bool armed; const int PackRuns = 3;
        static void PackPeek()
        {
            Task.Run(() => { var s = Deep.Load(); var d = Deep.All.ToDictionary(t => t.Id, Deep.Look); return Tuple.Create(s, d); }).ContinueWith(t => Ui(() =>
            {
                peekError = t.IsFaulted ? t.Exception.InnerException.Message : ""; if (t.IsFaulted) { Refresh(); return; }
                bool first = looks.Count == 0; pack = t.Result.Item1; looks = t.Result.Item2;
                if (first) foreach (var x in Deep.All) El<CheckBox>(x.Id).IsChecked = x.Proven && x.Warn == null && looks[x.Id].Can; // com aviso, nunca vem marcado
                Refresh();
            }));
        }
        static List<string> Picked() { return Deep.All.Where(t => On(t.Id) && looks.ContainsKey(t.Id) && looks[t.Id].Can).Select(t => t.Id).ToList(); }
        static void PackWork(Action a)
        {
            busy = true; armed = false; packError = ""; work = packRun == null ? "Mudando o Windows…" : ""; Refresh();
            Task.Run(a).ContinueWith(t => Ui(() => { packRun = null; work = ""; busy = false; if (t.IsFaulted) { string e = t.Exception.InnerException.Message; packError = "Não deu certo: " + e + "."; engine.Say("✕ Pacote Windows: " + e); } PackPeek(); }));
        }
        static List<Engine.Score> PackSample() { return engine.Sample(PackRuns, i => Ui(() => { packAt = i; packRun = i == 0 ? "Aquecendo, não conta" : "Corrida " + i + " de " + PackRuns; Refresh(); })); }
        static void PackGo()
        {
            if (packRun != null) { engine.Cancel = true; Refresh(); return; }
            string stage = Deep.Stage(pack, Deep.Boot()); var ids = Picked();
            if (stage == "reiniciar" || stage == "voltando") { if (!armed) { armed = true; Refresh(); return; } if (preview) return; Save(); Deep.Restart(); return; }
            if (preview) { if (stage == "livre") Confirm(ids, "Entendi, medir e aplicar", () => { }); return; }
            if (!Game.BenchReady()) { Nav("Medir"); Bench(); return; } // abre a pagina do mapa
            Action<Action> go = a => { if (busy || engine.Active) return; packAt = -1; packRun = "Preparando"; engine.Active = true; PackWork(a); };
            if (stage == "medir") go(() => { var l = PackSample(); if (l == null) throw new Exception("a medição não terminou"); Deep.Measured(l); });
            else Confirm(ids, "Entendi, medir e aplicar", () => go(() => { var l = PackSample(); if (l == null) throw new Exception("a medição não terminou e nada foi mudado"); Deep.Apply(ids, l, engine.Say); }));
        }
        static void PackAlt()
        {
            var ids = Picked(); bool free = Deep.Stage(pack, Deep.Boot()) == "livre";
            if (free) Confirm(ids, "Entendi, aplicar", () => { if (!busy && !preview) PackWork(() => Deep.Apply(ids, null, engine.Say)); }); else if (!preview) PackWork(() => Deep.UndoAll(engine.Say));
        }
        /// Ajuste com aviso pede um segundo sim, na propria janela, repetindo o que se perde.
        static void Confirm(List<string> ids, string yes, Action go)
        {
            var risky = Deep.All.Where(t => ids.Contains(t.Id) && t.Warn != null).ToList(); if (risky.Count == 0) { go(); return; }
            Ask(string.Join(" e ", risky.Select((t, i) => i == 0 ? t.Name : t.Name.ToLower())) + "?", string.Join("\n", risky.Select(t => t.Warn)), yes, go);
        }

        // ------------------------------------------------------------ Medir
        static bool mapAsked; // a pagina do mapa ja foi aberta
        static void Bench()
        {
            if (preview) { DemoBench(); return; }
            if (!Game.BenchReady())
            {
                System.Diagnostics.Process.Start("explorer.exe", "steam://url/CommunityFilePage/" + Game.BenchMap);
                mapAsked = true; Refresh(); return;
            }
            if (Trying()) { EachBench(false); return; }
            Save(); var o = used = Read(); int n = Is("Full") ? 4 : 2;
            runs = new Score[n]; current = 0; busy = true; engine.Active = true; Refresh();
            Task.Run(() => engine.Benchmark(o, n, i => Ui(() => { warming = i < 0; current = Math.Max(0, i); Refresh(); }), (i, s) => Ui(() => { runs[i] = new Score { Avg = s.Avg, Low = s.Low }; Refresh(); })))
                .ContinueWith(t => Ui(EndBench));
        }
        static void EndBench()
        {
            var m = Total(runs);
            if (runs.All(r => r != null)) { m.When = DateTime.Now.ToString("s"); m.Runs = runs.Length; if (used != null) used.Server = ""; m.O = used; history.Insert(0, m); if (history.Count > 20) history.RemoveAt(20); }
            runs = null; used = null; current = -1; warming = false; busy = false; Save(); Hush(gameOpen()); Refresh();
        }
        /// again: so os finalistas da medicao anterior
        static void EachBench(bool again)
        {
            if (preview) return;
            Save(); busy = true; engine.Active = true; var old = again ? report : null; report = old; done = 0; trying = "Preparando"; Refresh();
            Task.Run(() =>
            {
                var all = set == 0 ? Engine.TrialsHere() : Engine.TrialsWindowsHere(); var t = again ? Engine.Finalists(all, old) : all;
                Ui(() => { trials = t; total = t.Count * 2 + 2; Refresh(); });
                engine.Suite(t, (n, sum, name) => Ui(() => { done = n; total = sum; trying = name; Refresh(); }), r => Ui(() => { r.When = DateTime.Now.ToString("s"); fresh = r.Items.Select(i => i.Id).ToList(); report = Engine.Merge(old, r, all); SaveReport(); Refresh(); }));
            }).ContinueWith(t => Ui(() => { trials = null; trying = null; fresh.Clear(); busy = false; if (report == null) report = Get<Engine.Report>(Keys[set], null); Refresh(); }));
        }
        static readonly string[] Keys = { "Each", "EachWindows" };
        static bool Trying() { return Is("Each") || Is("Win"); }
        static List<string> fresh = new List<string>(); // ja medidos nesta rodada
        static int Finalists() { return Engine.Finalists(set == 0 ? Engine.Trials(true, true, true, true, true) : Engine.TrialsWindows(!report.Items.Any(i => i.Id == "Full"), true, true, true), report).Count; }
        static string Signed(double d) { return Math.Abs(d) < 0.05 ? "0%" : d.ToString("+0.0;-0.0", Br) + "%"; }
        static Measure Total(Score[] r)
        {
            var order = Engine.Order(r.Length); var m = new Measure();
            foreach (bool tuned in new[] { false, true })
            {
                var x = r.Where((s, i) => s != null && order[i] == tuned).ToList(); if (x.Count == 0) continue;
                double a = x.Average(s => s.Avg), l = x.Average(s => s.Low); if (tuned) { m.On = a; m.OnLow = l; } else { m.Off = a; m.OffLow = l; }
            }
            return m;
        }
        static double Gain(Measure m) { return m.Off > 0 && m.On > 0 ? (m.On / m.Off - 1) * 100 : 0; }
        static string Percent(double d) { return Math.Abs(d) < 3 ? "Empate" : d.ToString("+0;-0", Br) + "%"; }

        // ------------------------------------------------------------ Raio-X
        static bool looking;
        static void XRay()
        {
            if (looking) return; looking = true; El<Button>("RaioAgain").IsEnabled = false; Text("RaioSub", "Conferindo. Só leitura, nada muda no PC.");
            Task.Run(() => Checkup.Run()).ContinueWith(t => Ui(() => { looking = false; El<Button>("RaioAgain").IsEnabled = true; if (t.IsFaulted) Text("RaioSub", t.Exception.InnerException.Message); else XRayView(t.Result); }));
        }

        // ------------------------------------------------------------ Relogio
        static string ticked = "";
        static void Tick()
        {
            bool open = gameOpen(); Hush(open || playing != DateTime.MinValue);
            Text("GameState", open ? "CS2 aberto" : "CS2 fechado"); El<Rectangle>("Dot").Fill = Br_(open ? "Gain" : "S500");
            if (playing != DateTime.MinValue && !engine.Cancel) { int min = (int)(DateTime.Now - playing).TotalMinutes; Text("Sub", (min > 0 ? "Há " + min + " min. " : "") + "Deixe o app aberto. Pode minimizar."); Bars(); }
            LiveTick(); if (busy || w.WindowState == WindowState.Minimized) return; // minimizada, so olha se o CS2 abriu
            string now = open + "|" + Game.BenchReady() + "|" + Deep.Stage(pack, Deep.Boot()) + (page == "Treinar" ? "|" + string.Join(",", book.Maps.Where(m => has(m.Id)).Select(m => m.Id)) : ""); if (now == ticked) return; // so redesenha se algo mudou la fora
            ticked = now; Refresh();
        }
        static string Friendly(string s) { foreach (var m in Modules) s = s.Replace(m[0] + ":", m[1] + ":"); return s.Replace("Launch:", "CS2:").Replace("Video:", "Imagem do CS2:"); }

        // ------------------------------------------------------------ Preferencias
        static Options Read()
        {
            var o = new Options { Preset = Presets.First(p => Is(p[0]))[0], Faceit = Is("Faceit") };
            foreach (var m in Modules) typeof(Options).GetField(m[0]).SetValue(o, On(m[0]));
            o.Cap = cap && o.Power; o.Flat = flat && o.Power; o.Soft = soft; o.Threads = threads && o.Affinity; o.Screen = Screens.First(x => Is(x[0]))[1]; o.Vibrance = int.Parse(Colors.First(x => Is(x[0]))[1]);
            o.Server = Is("Ip") ? Game.Connect(El<TextBox>("Address").Text) ?? "" : ""; o.Meter = On("Meter");
            return o;
        }
        static T Get<T>(string name, T fallback) where T : class
        {
            try { return new JavaScriptSerializer().Deserialize<T>(Registry.GetValue(SettingsKey, name, null) as string ?? "null") ?? fallback; } catch { return fallback; }
        }
        static void Load()
        {
            var o = Get("Options", new Options());
            Pick(Presets.Any(p => p[0] == o.Preset) ? o.Preset : "manter");
            foreach (var m in Modules) El<CheckBox>(m[0]).IsChecked = (bool)typeof(Options).GetField(m[0]).GetValue(o);
            Pick(o.Faceit ? "Faceit" : "Steam");
            cap = o.Cap; flat = o.Flat; soft = o.Soft; threads = Get("Threads", "1") != "0"; for (int i = 0; i < 2; i++) reports[i] = Get<Engine.Report>(Keys[i], null);
            Pick((Screens.FirstOrDefault(x => x[1] == o.Screen) ?? Screens[0])[0]); Pick((Colors.FirstOrDefault(x => x[1] == o.Vibrance.ToString()) ?? Colors[0])[0]);
            El<CheckBox>("Meter").IsChecked = o.Meter; El<TextBox>("Address").Text = Get("Address", ""); games = Get("Games", new List<GameMatch>());
            history = Get<List<Measure>>("History", null);
            if (history != null) return;
            history = new List<Measure>(); var s = Get<double[]>("Score", null); // versao 1.0
            if (s != null && s.Length == 4 && s[0] > 0 && s[2] > 0) history.Add(new Measure { Runs = 2, Off = s[0], OffLow = s[1], On = s[2], OnLow = s[3] });
        }
        static void SaveReport() { if (report != null && !preview) Registry.SetValue(SettingsKey, Keys[set], new JavaScriptSerializer().Serialize(report)); }
        static void Save()
        {
            if (preview) return;
            var o = Read(); o.Server = ""; Registry.SetValue(SettingsKey, "Options", new JavaScriptSerializer().Serialize(o));
            Registry.SetValue(SettingsKey, "Address", new JavaScriptSerializer().Serialize(System.Text.RegularExpressions.Regex.Replace(El<TextBox>("Address").Text, @"[;\s]*password.*|(?<=:\d+)/.*", ""))); // a senha nao e guardada
            Registry.SetValue(SettingsKey, "Games", new JavaScriptSerializer().Serialize(games));
            Registry.SetValue(SettingsKey, "Threads", threads ? "\"1\"" : "\"0\"");
            SaveReport();
            Registry.SetValue(SettingsKey, "History", new JavaScriptSerializer().Serialize(history));
        }
    }
}
