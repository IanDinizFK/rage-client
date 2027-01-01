using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Rage
{
    /// Pagina Treinar: mapas da Oficina, DM e granadas. Escolher, clicar em Treinar e o CS2 abre pronto. Usa a mesma partida de Jogar.
    static partial class App
    {
        static Train.Book book; static string choice = "", routine = "", dmMap = "", nadeMap = ""; static int step; // o escolhido em cada aba. Servidores: chosen, em LiveView.cs
        static Train.Plan training; static bool copied; static List<Train.Server> servers = new List<Train.Server>(); // training = o que esta aberto agora
        static Func<string, bool> has = Game.MapReady; static readonly Dictionary<string, ImageSource> photos = new Dictionary<string, ImageSource>(); static bool photosAsked; static string staged = "";
        static readonly string[] Levels = { "Fáceis", "Médios", "Difíceis", "Muito difíceis" };
        static Train.Routine Routine() { return Is("TabPlan") ? book.Routines.First(r => r.Id == routine) : null; }
        static Train.Map Target() { var r = Routine(); return book.Find(r == null ? choice : r.Steps[Math.Min(step, r.Steps.Count - 1)].Map); }
        static Train.Place Spot(string id) { return book.Places.First(p => p.Id == id); }
        static int Level() { return Enumerable.Range(0, Levels.Length).First(i => Is("Bot" + i)); }

        /// O que o botao laranja abre agora.
        static Train.Plan Plan()
        {
            if (LiveTab() != "") return LivePlan(LiveTab());
            if (Is("TabDm"))
            {
                var p = Spot(dmMap); return new Train.Plan { Kind = "dm", Map = p.Id, Level = Level(), Head = On("DmHead"), Name = "DM na " + p.Name };
            }
            if (Is("TabNade")) return NadePlan();
            var m = Target(); return new Train.Plan { Kind = "mapa", Map = m.Id, Name = m.Name };
        }
        static IEnumerable<Train.Server> AllServers() { return book.Servers.Concat(servers); }

        static void BuildTrain()
        {
            book = Train.Load();
            foreach (var m in book.Maps) { var x = m; El<Panel>("TrainRows").Children.Add(Tile("M" + x.Id, "train", x.Name, x.Group, 80, s => Draw(s, x.Scene, null), () => { choice = x.Id; })); }
            foreach (var r in book.Routines) { var x = r; var t = Tile("R" + x.Id, "routine", x.Name, x.Minutes + " minutos", 94, s => s.Parts = Slices(x, -1), () => { routine = x.Id; step = 0; }); t.Margin = new Thickness(0, 0, 0, 10); El<Panel>("PlanRows").Children.Add(t); }
            foreach (var p in book.Places) { var x = p; El<Panel>("DmMaps").Children.Add(Tile("Dm" + x.Id, "dm", x.Name, null, 72, s => Draw(s, "dm", x.Id), () => { dmMap = x.Id; })); }
            for (int i = 0; i < Levels.Length; i++) { var c = new RadioButton { GroupName = "bot", Content = Levels[i] }; w.RegisterName("Bot" + i, c); c.Checked += delegate { Refresh(); }; El<Panel>("BotLevels").Children.Add(c); }
            Pick("Bot2"); Pick("M" + book.Maps[0].Id); Pick("R" + book.Routines[0].Id); Pick("Dm" + book.Places[0].Id);
            foreach (string t in new[] { "TabMaps", "TabPlan", "TabDm", "TabRetake", "TabNade" }) El<RadioButton>(t).Checked += delegate { copied = false; TrainTab(); Refresh(); LiveTick(); };
            El<CheckBox>("DmHead").Click += delegate { Refresh(); }; foreach (string n in new[] { "SrvName", "SrvAddress" }) El<TextBox>(n).TextChanged += delegate { ServerForm(); };
            // A foto do palco acompanha o mouse de leve
            foreach (string n in new[] { "StageBack", "StageFront" }) El<Scene>(n).ZoomTo(1.05); var stage = El<Scene>("StageFront"); stage.MouseMove += (s, e) => { if (!Move.On || stage.Photo == null) return; var at = e.GetPosition(stage); stage.ShiftX = (.5 - at.X / stage.ActualWidth) * 14; stage.ShiftY = (.5 - at.Y / stage.ActualHeight) * 10; stage.InvalidateVisual(); };
            stage.MouseLeftButtonUp += delegate { stage.Play(); }; BuildLive(); BuildNades(); Click("SrvAdd", ServerAdd); Click("TrainGo", TrainGo); Click("TrainAlt", TrainAlt);
        }
        // ------------------------------------------------------------ Imagem
        static readonly Dictionary<string, Scene> photoTiles = new Dictionary<string, Scene>(); // card -> mapa oficial, para receber a foto quando ela chegar
        static void Draw(Scene s, string kind, string map)
        {
            ImageSource i = null; if (map != null && !photos.TryGetValue(map, out i)) i = El<Image>("Mural").Source; s.Photo = i; s.Kind = kind;
            s.Parts = kind == "all" ? new[] { "aim", "spray", "prefire", "move" }.Select(k => new Scene.Part { Kind = k, Weight = 1 }).ToList() : null;
        }
        static List<Scene.Part> Slices(Train.Routine r, int now) { return r.Steps.Select((s, i) => new Scene.Part { Kind = book.Find(s.Map).Scene, Weight = s.Minutes, Label = s.Minutes + " min", State = now < 0 || i > now ? 0 : i == now ? 1 : 2 }).ToList(); }
        /// Card com a cena. Passar o mouse ou chegar pelo teclado roda a cena uma vez.
        static RadioButton Tile(string id, string group, string name, string sub, double height, Action<Scene> draw, Action pick)
        {
            var s = new Scene(); draw(s); foreach (var p in book.Places) if (id == "Dm" + p.Id) photoTiles[id] = s;
            var g = new Grid { Height = height }; g.Children.Add(s); var words = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(12, 0, 8, 8), IsHitTestVisible = false };
            var n = Line(name, 15, "Bone", true); n.TextWrapping = TextWrapping.NoWrap; n.TextTrimming = TextTrimming.CharacterEllipsis; words.Children.Add(n); if (sub != null) words.Children.Add(Line(sub, 13, "S400")); g.Children.Add(words);
            var state = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 10, 9), IsHitTestVisible = false }; g.Children.Add(state); w.RegisterName(id + "Has", state);
            var c = new RadioButton { Style = Look("Tile"), GroupName = group, Content = g }; AutomationProperties.SetName(c, name + (sub == null ? "" : ". " + sub)); w.RegisterName(id, c);
            c.Checked += delegate { pick(); copied = false; Refresh(); };
            c.MouseEnter += delegate { s.ZoomTo(1.08); s.Play(0, 900); }; c.MouseLeave += delegate { s.ZoomTo(1); }; c.GotKeyboardFocus += (o, e) => { if (e.KeyboardDevice.IsKeyDown(System.Windows.Input.Key.Tab) || e.KeyboardDevice.IsKeyDown(System.Windows.Input.Key.Left) || e.KeyboardDevice.IsKeyDown(System.Windows.Input.Key.Right)) s.Play(0, 900); }; return c;
        }
        /// As fotos dos mapas saem do CS2 instalado, em segundo plano. Ate chegarem, ou se nao existirem, fica o mural.
        static void AskPhotos()
        {
            if (photosAsked) return; photosAsked = true;
            System.Threading.Tasks.Task.Run(() => Photos.Load(System.IO.Path.Combine(Game.CfgDir(), @"..\pak01_dir.vpk"), PhotoMaps())).ContinueWith(t => { if (!t.IsFaulted) Ui(() => { GivePhotos(t.Result); }); });
        }
        static void GivePhotos(Dictionary<string, ImageSource> got)
        {
            foreach (var x in got) photos[x.Key] = x.Value; foreach (var x in photoTiles) { Draw(x.Value, x.Key.StartsWith("Dm") ? "dm" : "", x.Key.Substring(2)); x.Value.InvalidateVisual(); Move.Play(x.Value, UIElement.OpacityProperty, 0, 1, Move.Slow, Move.Out); } foreach (var c in cards) { Draw(c.S, "dm", PhotoOf(c.L.Map)); c.S.InvalidateVisual(); } staged = ""; if (page == "Treinar") Refresh();
        }
        /// Troca o que esta no palco: a cena nova varre por cima da antiga e roda uma vez.
        static void OnStage(string sig, Action<Scene> draw, string name, string text)
        {
            Text("StageText", text); if (staged == sig) return; bool first = staged == ""; staged = sig; var front = El<Scene>("StageFront"); El<Scene>("StageBack").Take(front);
            front.Parts = null; front.Photo = null; front.ShiftX = front.ShiftY = 0; draw(front); front.InvalidateVisual(); Text("StageName", name); if (first) front.Play(120); else front.Reveal(); Move.Enter(El<FrameworkElement>("StageWords"), 28, 0, Move.Slow, first ? 0 : 160);
        }
        static void StageNow(Train.Plan p)
        {
            var r = Routine(); var live = p.Kind == "servidor" ? cards.FirstOrDefault(x => x.L.Address == p.Map) : null; StageSeal(live == null ? null : Net(live.L));
            if (r != null) OnStage("r" + r.Id + step, s => s.Parts = Slices(r, step), r.Name, r.Text + ". " + string.Join(", ", r.Steps.Select(x => book.Find(x.Map).Name)) + ".");
            else if (p.Kind == "mapa") { var m = book.Find(p.Map); OnStage("m" + m.Id, s => Draw(s, m.Scene, null), m.Name, m.Text + "."); }
            else if (p.Kind == "dm") OnStage("d" + p.Map, s => Draw(s, "dm", p.Map), Spot(p.Map).Name, "9 bots " + Levels[p.Level].ToLower() + ", todos contra todos" + (p.Head ? ", só headshot." : "."));
            else if (p.Kind == "granadas") return;
            else LiveStage(p);
        }
        static RadioButton Choice(string id, string group, string name, string text, string more)
        {
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; left.Children.Add(Line(name, 15, "Bone", true)); var about = Line(text, 13, "S400"); about.Margin = new Thickness(0, 3, 0, 0); left.Children.Add(about);
            if (more != null) { var m = Line(more, 13, "Bone"); m.Margin = new Thickness(0, 5, 0, 0); left.Children.Add(m); }
            var state = At(Line("", 13, "S400", true), 1); state.VerticalAlignment = VerticalAlignment.Center; state.Margin = new Thickness(12, 0, 0, 0); g.Children.Add(left); g.Children.Add(state);
            var c = new RadioButton { Style = Look("Choice"), GroupName = group, Content = g }; AutomationProperties.SetName(c, name + ". " + text); if (id != null) { w.RegisterName(id + "Has", state); w.RegisterName(id, c); } return c;
        }

        // ------------------------------------------------------------ DM
        /// Os servidores que o jogador salvou, em linhas por causa do endereco.
        static void ServerRows()
        {
            var box = El<StackPanel>("SrvRows"); box.Children.Clear();
            foreach (var s in AllServers())
            {
                var x = s; var row = new DockPanel(); var c = Choice(null, "livedm", x.Name, x.Address, null); c.IsChecked = chosen["dm"] == x.Address; c.Checked += delegate { own.Add("dm"); chosen["dm"] = x.Address; copied = false; foreach (var k in cards) if (Net(k.L).Tab == "dm") k.Button.IsChecked = false; Refresh(); };
                if (servers.Contains(x)) { var del = new Button { Content = "Tirar", Style = Look("Link"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 4, 6) }; AutomationProperties.SetName(del, "Tirar " + x.Name); DockPanel.SetDock(del, Dock.Right); del.Click += delegate { if (busy) return; servers.Remove(x); SaveServers(); if (chosen["dm"] == x.Address) { chosen["dm"] = ""; own.Remove("dm"); if (lives != null) PickLive("dm"); } ServerRows(); Refresh(); }; row.Children.Add(del); }
                row.Children.Add(c); box.Children.Add(row);
            }
            Show("SrvEmpty", !AllServers().Any());
        }
        static void ServerForm()
        {
            string a = El<TextBox>("SrvAddress").Text, n = El<TextBox>("SrvName").Text.Trim(); bool ok = Game.Connect(a) != null; El<Button>("SrvAdd").IsEnabled = ok && n != "" && !busy;
            Text("SrvHint", a.Trim() != "" && !ok ? "Não entendi o endereço. Exemplo: 1.2.3.4:27015" : "Nome e endereço, como 1.2.3.4:27015. A senha não é guardada.");
        }
        static void ServerAdd()
        {
            string address = Game.Connect(El<TextBox>("SrvAddress").Text), name = El<TextBox>("SrvName").Text.Trim(); if (address == null || name == "") return;
            address = address.Substring(address.LastIndexOf("+connect ") + 9); servers.RemoveAll(s => s.Address == address); if (book.Servers.All(s => s.Address != address)) servers.Add(new Train.Server { Name = name, Address = address });
            own.Add("dm"); chosen["dm"] = address; foreach (var k in cards) if (Net(k.L).Tab == "dm") k.Button.IsChecked = k.L.Address == address; El<TextBox>("SrvName").Text = El<TextBox>("SrvAddress").Text = ""; SaveServers(); ServerRows(); Refresh();
        }
        static void LoadServers() { memory = Get("Found", memory); if (memory.Found == null) memory = new Servers.Memory(); servers = Get("Servers", new List<Train.Server>()).Where(s => s != null && !string.IsNullOrEmpty(s.Name) && Game.Connect(s.Address) != null).ToList(); ServerRows(); ServerForm(); }
        static void SaveServers() { if (!preview) Microsoft.Win32.Registry.SetValue(SettingsKey, "Servers", new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(servers)); }

        // ------------------------------------------------------------ Abrir
        static void TrainTab()
        {
            Show("PaneMaps", Is("TabMaps")); Show("PanePlan", Is("TabPlan")); Show("PaneDm", Is("TabDm")); Show("PaneRetake", Is("TabRetake")); Show("PaneNade", Is("TabNade"));
            // Os cards da aba entram em sequencia, uma vez
            var box = El<Panel>(Is("TabMaps") ? "TrainRows" : Is("TabPlan") ? "PlanRows" : Is("TabDm") ? (Is("DmBots") ? "DmMaps" : "LiveDm") : Is("TabRetake") ? "LiveRetake" : "NadeRows"); for (int i = 0; i < box.Children.Count; i++) Move.Enter((FrameworkElement)box.Children[i], 0, 14, Move.Base, i * 24);
        }
        static void TrainGo()
        {
            if (busy) return; if (Routine() != null && step >= Routine().Steps.Count) { step = 0; Refresh(); return; }
            var p = Plan(); if (p.Kind == "servidor" && p.Map == "") return;
            if (Game.Find() != null) { string line = Console_(p); if (line != "" && p.Kind == "granadas" && !preview) try { string g = System.IO.Path.Combine(Game.CfgDir(), Nades.GuidePath(p.Map)); System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(g)); System.IO.File.WriteAllText(g, Nades.Write(p.Map, p.Nades)); } catch (Exception) { line = ""; } if (line != "" && !preview) try { Clipboard.SetText(line); copied = true; } catch { } Refresh(); return; }
            if (p.Kind == "mapa" && !has(p.Map)) { TrainPage(p.Map); return; }
            training = p; Nav("Jogar"); Play();
        }
        /// Com o jogo aberto o app nao mexe nele: o jogador cola no console. Vazio = so da para abrir com o jogo fechado.
        static string Console_(Train.Plan p) { if (p.Kind == "mapa" && !preview) { var m = book.Find(p.Map); m.File = Game.MapFile(m.Id, m.File); } return p.Kind == "mapa" ? Train.Command(book.Find(p.Map)) : p.Kind == "servidor" ? "connect " + p.Map : p.Kind == "granadas" && training != null && training.Kind == "granadas" && training.Map == p.Map ? NadeLine(p) : ""; }
        static void TrainPage(string id) { if (!preview) System.Diagnostics.Process.Start("explorer.exe", Train.Page(id)); }
        static void TrainAlt() { var r = Routine(); if (r == null) TrainPage(Target().Id); else { step = step + 1 < r.Steps.Count ? step + 1 : 0; copied = false; Refresh(); } }
        /// O mapa fechou. Se jogou, a rotina anda.
        static void TrainEnd(bool played) { if (played && training.Kind == "mapa" && Routine() != null) step++; }

        /// Baixado: so o certo, para nao cobrir a imagem. Senao, quanto falta.
        static void Has(string id, bool ok, string missing)
        {
            var b = El<StackPanel>(id + "Has"); string sig = ok ? "ok" : missing; if ((string)b.Tag == sig) return; b.Tag = sig; b.Children.Clear();
            if (ok) { var i = Icon("ok", "Gain", "Baixado"); b.Children.Add(i); if (page == "Treinar") Move.Pop(i); } else b.Children.Add(Line(missing, 13, "Bone", true));
        }
        static void TrainView(bool open)
        {
            AskPhotos(); foreach (var x in book.Maps) Has("M" + x.Id, has(x.Id), x.Mb + " MB");
            foreach (var x in book.Routines) { int miss = x.Steps.Select(s => s.Map).Distinct().Count(i => !has(i)); Has("R" + x.Id, miss == 0, miss == 1 ? "Falta 1 mapa" : "Faltam " + miss + " mapas"); }
            foreach (string n in new[] { "PaneMaps", "PanePlan", "PaneDm", "PaneRetake", "PaneNade" }) El<FrameworkElement>(n).IsEnabled = !busy; Show("BotsMore", Is("TabDm") && Is("DmBots")); ServerForm(); LiveView(); NadeView(open);
            var go = El<Button>("TrainGo"); var alt = El<Button>("TrainAlt"); var p = Plan(); StageNow(p); bool maps = p.Kind == "mapa", ready = !maps || has(p.Map); var r = maps ? Routine() : null; bool done = r != null && step >= r.Steps.Count;
            go.IsEnabled = alt.IsEnabled = !busy; go.Content = !ready ? "Baixar na Steam" : p.Kind == "servidor" ? "Entrar" : "Treinar"; if (p.Kind == "servidor" && p.Map == "") go.IsEnabled = false; alt.Content = r == null ? "Ver na Steam" : step + 1 >= r.Steps.Count ? "Recomeçar" : "Pular"; alt.Visibility = !maps || done || (r != null ? r.Steps.Count == 1 : !ready && !open) ? Visibility.Collapsed : Visibility.Visible;
            string line = p.Name, hint = "As suas otimizações entram junto. Ao fechar o CS2, tudo volta.";
            if (p.Kind == "dm") { line += ", 9 bots " + Levels[p.Level].ToLower() + (p.Head ? ", só headshot" : ""); hint = "Todos contra todos por 30 minutos. O CS2 abre já no mapa."; }
            if (p.Kind == "servidor") hint = LiveHint(p);
            if (p.Kind == "granadas") hint = p.Nades.Count > 1 && nadeKind == "exec" ? "O CS2 abre no lugar da primeira. As outras ficam marcadas no mapa." : "O CS2 abre no lugar certo, com a mira marcada e a granada na mão.";
            if (!ready) hint = "A página do mapa abre na Steam. Clique em Inscrever-se e volte aqui quando baixar.";
            if (r != null && !done) line = r.Name + (r.Steps.Count > 1 ? ", " + (step + 1) + " de " + r.Steps.Count : "") + ": " + p.Name + ", " + r.Steps[step].Minutes + " min";
            if (open && (p.Kind != "servidor" || p.Map != "")) { string cmd = Console_(p); hint = cmd == "" ? "Feche o CS2 primeiro. Este treino precisa abrir o jogo do zero." : "O CS2 já está aberto. Cole no console do jogo: " + cmd; go.Content = cmd == "" ? "Treinar" : copied ? "Copiado" : "Copiar comando"; go.IsEnabled &= cmd != ""; }
            if (done) { line = r.Name + ": rotina completa"; hint = "Dá para repetir ou escolher outro treino."; go.Content = "Repetir"; go.IsEnabled = !busy; }
            if (work != "") { line = work; hint = "Leva alguns segundos."; }
            Tell("TrainLine", line); Text("TrainHint", hint);
        }
    }
}
