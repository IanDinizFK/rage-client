using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Rage
{
    /// O que cada pagina desenha a partir do estado. Nada aqui aplica nem mede.
    static partial class App
    {
        // ------------------------------------------------------------ Pecas
        static Style Look(string n) { return (Style)w.FindResource(n); }
        static TextBlock Line(string text, double size = 14, string color = "Bone", bool strong = false)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = Br_(color), FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        }
        static T At<T>(T e, int column) where T : UIElement { Grid.SetColumn(e, column); return e; }
        static readonly Dictionary<string, string> Icons = new Dictionary<string, string> { { "ok", "M2.5,8.5 L6,12 L13.5,4" }, { "fail", "M3.5,3.5 L12.5,12.5 M12.5,3.5 L3.5,12.5" }, { "warn", "M8,1.5 L8,9.5 M8,12.4 L8,14.2" }, { "skip", "M3.5,8 L12.5,8" }, { "then", "M5.5,3.5 L10.5,8 L5.5,12.5" }, { "wait", "M4.5,4.5 L11.5,4.5 L11.5,11.5 L4.5,11.5 Z" }, { "run", "M4.5,4.5 L11.5,4.5 L11.5,11.5 L4.5,11.5 Z" } };
        static Path Icon(string kind, string color, string spoken = null)
        {
            var p = new Path { Width = 16, Height = 16, Stroke = Br_(color), StrokeThickness = 2, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
            Draw(p, kind, color); if (spoken != null) AutomationProperties.SetName(p, spoken); return p;
        }
        static void Draw(Path p, string kind, string color) { p.Data = Geometry.Parse(Icons[kind]); p.Stroke = Br_(color); p.Fill = kind == "run" ? Br_(color) : null; }
        static string Tone(string state) { return state == "ok" ? "Gain" : state == "fail" ? "Blood" : state == "run" ? "Ember" : "S500"; }

        /// Pente: cada bala e uma coisa que entra. Osso = pronta, laranja = entrou, amarela = entrando, apagada = desligada.
        /// l = (nome, estado). Estados: off, on, wait, run, ok, skip, fail.
        static void Magazine(string box, List<string[]> l)
        {
            var p = El<StackPanel>(box); if (p.Children.Count != l.Count) p.Children.Clear();
            for (int i = 0; i < l.Count; i++)
            {
                string state = l[i][1]; bool made = p.Children.Count <= i;
                if (made) p.Children.Add(new Path { Data = Geometry.Parse("M1,34 L10,34 L10,31 L9,30 L9,13 C9,7.5 7.6,3.4 5.5,1 C3.4,3.4 2,7.5 2,13 L2,30 L1,31 Z M2.6,14.5 L8.4,14.5"), Width = 11, Height = 35, Margin = new Thickness(3, 0, 3, 0), StrokeThickness = 1.2 });
                var b = (Path)p.Children[i]; bool same = !made && (string)b.Tag == state; b.ToolTip = l[i][0]; if (same) continue;
                bool hollow = state == "off" || state == "skip"; string c = state == "ok" ? "C4" : state == "on" ? "Bone" : state == "wait" ? "S500" : state == "run" ? "Ember" : state == "fail" ? "Blood" : "S600";
                b.Tag = state; b.Fill = hollow ? Brushes.Transparent : Br_(c); b.Stroke = hollow ? Br_(c) : Br_("S950");
                if (!made) { var t = new TranslateTransform(); b.RenderTransform = t; Move.Play(t, TranslateTransform.YProperty, state == "off" ? 8 : -12, 0, Move.Base, Move.Out); }
            }
            int on = l.Count(x => x[1] == "on" || x[1] == "ok"); AutomationProperties.SetName(p, on + " de " + l.Count);
        }
        static StackPanel Head(string title, string sub)
        {
            var s = new StackPanel { Margin = new Thickness(0, 0, 0, 10) }; s.Children.Add(new TextBlock { Text = title, Style = Look("H2") }); s.Children.Add(new TextBlock { Text = sub, Style = Look("Soft"), FontSize = 13, Margin = new Thickness(0, 2, 0, 0) }); return s;
        }

        // ------------------------------------------------------------ Otimizacoes
        static void BuildRows()
        {
            var a = new StackPanel(); var b = new StackPanel(); a.Children.Add(Head("Recomendadas", "Já vêm ligadas. Achar o melhor, em Medir FPS, testa quase todas.")); b.Children.Add(Head("Ligue só se ajudou neste PC", "Tela e Windows, em Medir FPS, Avançado, testa cada uma."));
            for (int i = 0; i < Modules.Length; i++) (i < Proven ? a : b).Children.Add(Tile(Modules[i][0], Modules[i][1], Modules[i][2], true, null));
            advancedBox = b; El<Panel>("Rows").Children.Add(a); El<Panel>("Rows").Children.Add(b);
        }
        static void BuildPack()
        {
            var a = new StackPanel(); var b = new StackPanel(); a.Children.Add(Head("Recomendadas", "Têm teste publicado ou indicação da Microsoft.")); b.Children.Add(Head("Só vale ficar se ajudar neste PC", "Meça antes e depois para saber."));
            foreach (var t in Deep.All) { (t.Proven ? a : b).Children.Add(Tile(t.Id, t.Name, t.Text + (t.Restart ? ". Pede reinício" : ""), false, t.Warn)); Text(t.Id + "Then", t.Proof); }
            El<Panel>("PackRows").Children.Add(a); El<Panel>("PackRows").Children.Add(b);
        }
        static readonly Dictionary<string, Border> tiles = new Dictionary<string, Border>();
        /// arrow: Now vira Then. Sem seta, Then e o que se sabe do ajuste.
        static Border Tile(string id, string name, string text, bool arrow, string warn)
        {
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; left.Children.Add(Line(name, 15, "Bone", true)); var about = Line(text, 13, "S400"); about.Margin = new Thickness(0, 4, 0, 0); left.Children.Add(about);
            var values = new WrapPanel { Margin = new Thickness(0, 5, 0, 0) }; var now = Line("", 13, "S400"); var then = Line("", 13, "Bone", true); values.Children.Add(now);
            if (arrow) { var i = Icon("then", "S500"); i.Width = i.Height = 12; i.Stretch = Stretch.Uniform; i.StrokeThickness = 1.5; i.Margin = new Thickness(8, 1, 8, 0); values.Children.Add(i); } else now.Margin = new Thickness(0, 0, 16, 0);
            values.Children.Add(then); left.Children.Add(values); w.RegisterName(id + "Now", now); w.RegisterName(id + "Then", then); g.Children.Add(left);
            var c = At(new CheckBox { Name = id, Margin = new Thickness(12, 0, 0, 0) }, 1); AutomationProperties.SetName(c, name); if (warn != null) AutomationProperties.SetHelpText(c, warn); w.RegisterName(id, c); c.Click += delegate { Refresh(); }; g.Children.Add(c);
            var all = new StackPanel(); all.Children.Add(g);
            if (warn != null)
            {
                var d = new DockPanel(); var i = Icon("warn", "Ember", "Aviso"); i.VerticalAlignment = VerticalAlignment.Top; i.Margin = new Thickness(0, 1, 8, 0); d.Children.Add(i); d.Children.Add(Line(warn, 13));
                all.Children.Add(new Border { Background = Br_("EmberSoft"), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 8, 12, 9), Margin = new Thickness(0, 10, 0, 4), Child = d });
            }
            var tile = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 9, 14, 10), Margin = new Thickness(0, 0, 0, 6), MinHeight = 78, Background = Br_("S900"), Child = all };
            tile.MouseLeftButtonUp += delegate { if (!c.IsEnabled || !c.IsVisible) return; c.IsChecked = !c.IsChecked; c.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, c)); }; // a linha toda liga e desliga
            return tiles[id] = tile;
        }

        // ------------------------------------------------------------ Passos da partida
        static readonly Dictionary<string, Grid> steps = new Dictionary<string, Grid>();
        static void AddStep(Panel box, string id, string name)
        {
            var g = new Grid { MinHeight = 36, Tag = new[] { name, "wait" } }; foreach (var x in new[] { new GridLength(30), new GridLength(306), new GridLength(1, GridUnitType.Star) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = x });
            g.Children.Add(Icon("wait", "S500")); var t = At(Line(name, 15, "S400", true), 1); var d = At(Line("", 14, "S400"), 2); t.Margin = new Thickness(0, 0, 12, 0); t.VerticalAlignment = d.VerticalAlignment = VerticalAlignment.Center; t.TextWrapping = d.TextWrapping = TextWrapping.NoWrap; d.TextTrimming = t.TextTrimming = TextTrimming.CharacterEllipsis;
            g.Children.Add(t); g.Children.Add(d); steps[id] = g; box.Children.Add(g);
        }
        static void Paint(string id, string state, string detail)
        {
            Grid g; if (!steps.TryGetValue(id, out g)) return; var was = (string[])g.Tag; g.Tag = new[] { was[0], state };
            var mark = (Path)g.Children[0]; var name = (TextBlock)g.Children[1]; var info = (TextBlock)g.Children[2]; Draw(mark, state, Tone(state));
            AutomationProperties.SetName(mark, state == "ok" ? "Pronto" : state == "fail" ? "Falhou" : state == "run" ? "Aplicando" : state == "skip" ? "Não precisou" : "Na fila");
            name.Foreground = Br_(state == "wait" ? "S400" : "Bone"); info.Foreground = Br_(state == "fail" ? "Blood" : "S400");
            info.Text = detail != "" ? detail : state == "run" ? "Aplicando" : ""; info.ToolTip = info.Text == "" ? null : info.Text;
            if (was[1] != state && state != "run") { Move.Pop(mark, 1.6); if (state != "wait") Move.Enter(info, 10, 0); }
        }

        // ------------------------------------------------------------ Barra de baixo
        static string bar = "Play";
        static void Bars()
        {
            bool playing_ = Seen("RunPanel"), session = playing_ && busy, measuring = runs != null || trying != null, best = page == "Medir" && Shown() && !playing_ && !Pending() && !Engine.Half(report); // ja usa o melhor: o proximo passo e jogar
            string to = packRun != null ? "Pack" : measuring ? "Medir" : session ? "Play" : page == "Pacote" ? "Pack" : page == "Treinar" ? "Train" : page == "Medir" && !best ? "Medir" : page == "Raio" ? "Raio" : "Play";
            foreach (string b in new[] { "Play", "Train", "Pack", "Medir", "Raio" }) Show("Bar" + b, b == to); if (to != bar) { bar = to; Move.Enter(El<FrameworkElement>("Bar" + to), 0, 10); }
            Show("Go", !playing_); Show("Stop", playing_); Show("ToOtim", !playing_ && page == "Jogar");
            if (playing_)
            {
                var l = steps.Values.Select(g => (string[])g.Tag).ToList(); Magazine("Clip", busy ? l : l.Select(x => new[] { x[0], x[1] == "ok" ? "on" : x[1] == "wait" ? "off" : x[1] }).ToList()); // no fim, o pente descarrega
                int ok = l.Count(x => x[1] != "wait" && x[1] != "run");
                Text("Summary", El<TextBlock>("Headline").Text); Text("SummaryHint", !busy ? "Os passos ficam aqui até você voltar." : playing != DateTime.MinValue ? "Ao fechar o CS2, tudo volta ao que era." : ok + " de " + l.Count + " prontas"); return;
            }
            bool faceit = Is("Faceit"); int on = Modules.Count(m => On(m[0]) && !(faceit && m[0] == "Affinity"));
            Magazine("Clip", Modules.Select(m => new[] { m[1], On(m[0]) && !(faceit && m[0] == "Affinity") ? "on" : "off" }).ToList());
            if (work != "") { Text("Summary", work); Text("SummaryHint", "Leva alguns segundos."); return; }
            Text("Summary", on == 0 ? "Nenhuma otimização ligada" : on == 1 ? "1 otimização ligada" : on + " otimizações ligadas");
            if (best) Text("Summary", set == 0 ? "Usando o melhor para este PC" : "Usando o que o teste mostrou");
            Text("SummaryHint", best ? "O resultado do teste já está valendo. Agora é só jogar." : page == "Jogar" ? "Entram com o jogo e saem com ele." : "O clique em Jogar aplica o que está ligado.");
        }

        // ------------------------------------------------------------ Estado da tela
        /// Ha um resultado de teste na tela, e nenhum teste rodando.
        static bool Shown() { return Trying() && report != null && trying == null; }
        static bool Pending() { return PlanNow().Any(c => c.Changes); }
        static void Refresh()
        {
            bool open = gameOpen(), idle = Seen("IdlePanel"); Hush(open || playing != DateTime.MinValue);
            foreach (var n in Presets.Select(p => p[0]).Concat(Modules.Select(m => m[0])).Concat(new[] { "Steam", "Faceit", "Ip", "Address", "Undo", "Shaders", "Point", "Go", "Quick", "Full", "Each", "Win", "Games", "ToExport", "MoreMedir" }).Concat(Screens.Concat(Colors).Select(x => x[0]))) El<Control>(n).IsEnabled = !busy;
            if (idle)
            {
                Say("Headline", open ? "O CS2 já está aberto" : "Pronto para jogar");
                Text("Sub", open ? "Dá para otimizar agora. Os gráficos só mudam na próxima vez." : "As otimizações entram com o jogo e saem quando você fecha.");
                El<Button>("Go").Content = open ? "Otimizar agora" : Is("Faceit") ? "Preparar" : "Jogar";
            }
            Text("VideoHint", Presets.First(p => Is(p[0]))[1]); Text("TelaHint", Screens.First(x => Is(x[0]))[2]); Text("CorHint", Colors.First(x => Is(x[0]))[2]);
            bool image = more.Contains("Jogar"); Show("Image", image); Show("Ip", image || Is("Ip")); Show("CorName", nvidia || !Is("CorManter")); Show("CorBox", nvidia || !Is("CorManter")); El<Button>("MoreJogar").Content = image ? "Fechar" : "Mudar imagem ou servidor";
            var look = new List<string>(); if (!Is("manter")) look.Add((string)El<RadioButton>(Presets.First(p => Is(p[0]))[0]).Content); if (!Is("TelaManter")) look.Add(((string)El<RadioButton>(Screens.First(x => Is(x[0]))[0]).Content).ToLower()); if (!Is("CorManter")) look.Add("vibrance " + Colors.First(x => Is(x[0]))[1] + "%");
            string how = look.Count == 0 ? "Como está no seu CS2" : string.Join(", ", look); Text("ImageNow", char.ToUpper(how[0]) + how.Substring(1)); BestCard("BestJogar");
            bool ip = Is("Ip"), faceit = Is("Faceit"), known = !ip || open || Game.Connect(El<TextBox>("Address").Text) != null; Show("Address", ip); if (!known) El<Button>("Go").IsEnabled = false;
            Text("OpenHint", faceit ? "O app prepara o PC e espera você abrir o CS2 pelo FACEIT. Não mexe no processo do jogo." : ip ? (!known ? "Cole o endereço, com a senha se tiver: connect 1.2.3.4:27015; password abc" : open ? "O CS2 já está aberto. Feche para entrar direto no servidor." : "O CS2 abre e entra direto nesse servidor.") : "O app abre o CS2 com as suas opções da Steam.");
            foreach (var m in Modules) tiles[m[0]].Background = Br_(On(m[0]) ? "S850" : "S900");
            var last = history.FirstOrDefault(); bool scored = last != null && last.Off > 0 && last.On > 0;
            Text("HudOff", scored ? Move.Format(last.Off) : "–"); Text("HudOn", scored ? Move.Format(last.On) : "–"); El<TextBlock>("HudOn").Foreground = Br_(scored ? "C4" : "S400");
            Text("LastScore", last == null ? reports[0] == null ? "Este PC ainda não foi medido" : "Falta comparar com e sem" : Math.Abs(Gain(last)) < 3 ? "Empate com e sem otimização" : Percent(Gain(last)) + " com otimização");
            El<Button>("ToMedir").Content = last == null ? "Comparar" : "Ver medições"; Show("ToMedir", last != null || reports[0] != null); // sem teste, o caminho e o aviso ao lado
            Bars(); if (page == "Pacote" || packRun != null) PackView(open); else if (page == "Otim") { Text("OtimTitle", "Otimizações"); Text("OtimSub", "Só valem com o jogo aberto. Ao fechar o CS2, cada uma volta ao valor de agora."); if (!more.Contains("Otim")) OnView(); }
            if (page == "Otim" || page == "Pacote") OtimPane();
            BenchView(open, last); if (page == "Treinar") TrainView(open);
        }

        // ------------------------------------------------------------ Pacote Windows
        static void PackView(bool open)
        {
            string stage = Deep.Stage(pack, Deep.Boot()); bool free = stage == "livre"; int n = Picked().Count;
            foreach (var t in Deep.All)
            {
                Deep.Status s; bool mine = !free && stage != "voltando" && pack.Ids.Contains(t.Id); looks.TryGetValue(t.Id, out s);
                Text(t.Id + "Now", mine ? (stage == "reiniciar" && t.Restart ? "Falta reiniciar" : "Ligado pelo app") : s == null ? "Conferindo" : s.Now);
                El<TextBlock>(t.Id + "Now").Foreground = Br_(mine ? stage == "reiniciar" && t.Restart ? "Ember" : "Gain" : "S400");
                var c = El<CheckBox>(t.Id); c.Visibility = free && s != null && s.Can ? Visibility.Visible : Visibility.Collapsed; c.IsEnabled = !busy; tiles[t.Id].Background = Br_(mine || c.Visibility == Visibility.Visible && On(t.Id) ? "S850" : "S900");
            }
            var go = El<Button>("PackGo"); var alt = El<Button>("PackAlt"); string title = "Otimizações", sub = "Ficam ligadas até você desfazer, inclusive na FACEIT.", hint = "", line = n == 1 ? "1 ajuste escolhido" : n + " ajustes escolhidos"; Deep.State judged = null; Engine.Report verdict = null;
            bool none = looks.Count > 0 && looks.Values.All(s => !s.Can);
            go.Visibility = alt.Visibility = Visibility.Visible; go.IsEnabled = alt.IsEnabled = !busy && looks.Count > 0; alt.Content = "Desfazer";
            if (packRun != null) { title = "Medindo"; sub = "O CS2 abre e fecha sozinho. Não mexa no PC."; line = packRun; hint = "Vale a média de " + PackRuns + " corridas."; go.Content = "Parar"; go.IsEnabled = !engine.Cancel; alt.Visibility = Visibility.Collapsed; }
            else if (free)
            {
                go.Content = "Medir e aplicar"; alt.Content = "Só aplicar"; go.IsEnabled &= n > 0 && !open; alt.IsEnabled &= n > 0; if (looks.Count == 0) line = "Conferindo o Windows"; else if (none) line = "Nada para mudar"; else if (n == 0) line = "Nenhum ajuste escolhido";
                hint = none ? "Este PC já está com tudo ligado." : n == 0 ? "Escolha pelo menos um ajuste." : open ? "Feche o CS2 para medir." : "Medir leva uns 10 minutos, antes e depois. Assim você sabe se valeu.";
            }
            else if (stage == "reiniciar" || stage == "voltando")
            {
                title = "Falta reiniciar"; sub = stage == "voltando" ? "Os ajustes foram desfeitos. O Windows termina de voltar quando reiniciar." : "Os ajustes foram gravados e entram quando o PC reiniciar.";
                go.Content = armed ? "Clique de novo" : "Reiniciar agora"; go.IsEnabled &= !open; if (stage == "voltando") alt.Visibility = Visibility.Collapsed;
                line = armed ? "O próximo clique reinicia o PC" : "Falta reiniciar"; hint = open ? "Feche o CS2 primeiro." : armed ? "Salve o que estiver aberto." : "Use Reiniciar. Desligar e ligar pode não valer." + (stage == "reiniciar" && pack.Before.Count > 0 ? " Depois, abra o app nesta página para medir." : "");
            }
            else if (stage == "medir") { title = "Agora meça de novo"; sub = "O PC reiniciou com os ajustes. Falta saber se ajudaram."; line = "Falta a medição de depois"; go.Content = "Medir depois"; go.IsEnabled &= !open; hint = open ? "Feche o CS2 para medir." : "Leva uns 10 minutos."; }
            else
            {
                go.Visibility = Visibility.Collapsed; line = "Pacote ligado"; hint = "Desfaça antes de apagar o app.";
                if (pack.Before.Count > 0 && pack.After.Count > 0)
                {
                    judged = pack; verdict = Deep.Judge(pack.Before, pack.After); var v = verdict.Items[0];
                    title = v.Result == "ajuda" ? "O pacote ajudou" : v.Result == "piora" ? "O pacote piorou" : v.Result == "misto" ? "Ajudou e piorou" : "Não fez diferença";
                    sub = "FPS médio " + Signed(v.Avg) + ", 1% pior " + Signed(v.Low) + ". Só conta acima de " + verdict.Margin.ToString("0.0", Br) + "% e " + verdict.MarginLow.ToString("0.0", Br) + "%. " + (v.Result == "ajuda" ? "Pode deixar ligado." : "Melhor desfazer.");
                }
                else sub = "Ligado sem medir. Continua valendo depois de fechar o app.";
            }
            string wrong = packRun != null ? "" : packError != "" ? packError : peekError; if (work != "") { line = work; hint = "Leva alguns segundos."; } else if (wrong != "") { line = "Não terminou"; hint = wrong; }
            Say("OtimTitle", title); Text("OtimSub", sub); Tell("PackLine", line); Text("PackHint", hint); El<TextBlock>("PackHint").Foreground = Br_(wrong != "" ? "Blood" : "S400");
            Show("PackClipBox", packRun != null); if (packRun != null) Magazine("PackClip", Enumerable.Range(0, PackRuns + 1).Select(i => new[] { i == 0 ? "Aquecimento" : "Corrida " + i, i < packAt ? "ok" : i == packAt ? "run" : "wait" }).ToList());
            Track(stage); Show("PackTrack", judged == null && stage != "voltando"); Show("PackDuel", judged != null);
            if (judged != null)
            {
                double a = judged.Before.Average(s => s.Avg), b = judged.After.Average(s => s.Avg); string r = verdict.Items[0].Result; int side = r == "ajuda" ? 1 : r == "piora" ? -1 : 0; var duel = El<Duel>("PackDuel"); 
                Text("PackOff", Move.Format(a)); Text("PackOn", Move.Format(b)); Text("PackDelta", r == "igual" ? "Empate" : Signed(verdict.Items[0].Avg)); duel.Light(side, () => Ink(side, "PackOff", "PackOffName", "", "PackOn", "PackOnName", "", "PackDelta", ""));
            }
        }
        /// O caminho do pacote: medir, aplicar, reiniciar, medir. Aqui a ordem e de verdade.
        static void Track(string stage)
        {
            bool measured = pack != null && pack.Before.Count > 0, restart = pack == null ? Deep.All.Any(t => t.Restart && On(t.Id)) : pack.Ids.Any(i => Deep.All.Any(t => t.Id == i && t.Restart)), applied = stage != "livre";
            var l = new[] {
                new[] { "Medir antes", packRun != null && !applied ? "run" : !applied ? "wait" : measured ? "ok" : "skip" },
                new[] { "Aplicar", applied ? "ok" : "wait" },
                new[] { "Reiniciar", !restart ? "skip" : stage == "reiniciar" ? "run" : applied ? "ok" : "wait" },
                new[] { "Medir depois", stage == "medir" ? "run" : applied && !measured ? "skip" : "wait" } };
            var box = El<StackPanel>("PackTrack"); string sig = string.Join("|", l.Select(x => x[1])); if ((string)box.Tag == sig) return; box.Tag = sig; box.Children.Clear();
            foreach (var x in l)
            {
                if (box.Children.Count > 0) box.Children.Add(new Rectangle { Width = 40, Height = 2, Fill = Br_("S700"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 14, 0) });
                var i = Icon(x[1], Tone(x[1])); i.Margin = new Thickness(0, 0, 8, 0); box.Children.Add(i);
                var t = Line(x[0], 14, x[1] == "wait" || x[1] == "skip" ? "S400" : "Bone", true); t.VerticalAlignment = VerticalAlignment.Center; if (x[1] == "skip") t.Text += x[0] == "Reiniciar" ? ", não precisa" : ", pulado"; box.Children.Add(t);
            }
        }

        // ------------------------------------------------------------ Medir
        static void BenchView(bool open, Measure last)
        {
            bool running = runs != null; var m = running ? Total(runs) : last ?? new Measure(); double d = Gain(m); bool both = m.Off > 0 && m.On > 0;
            bool each = Trying(), eachRun = trying != null, live = Is("Games"); int side = running || !both || Math.Abs(d) < 3 ? 0 : d > 0 ? 1 : -1;
            Side("Off", m.Off, m.OffLow); Side("On", m.On, m.OnLow); El<Duel>("Versus").Light(side, () =>
            {
                Ink(side, "AvgOff", "NameOff", "LowOff", "AvgOn", "NameOn", "LowOn", "Delta", "DeltaHint");
                if (m.Off <= 0) El<TextBlock>("AvgOff").Foreground = Br_("S600"); if (m.On <= 0) El<TextBlock>("AvgOn").Foreground = Br_("S600");
            });
            bool all = more.Contains("Medir"); Show("Full", all || Is("Full")); Show("Win", all || Is("Win")); El<Button>("MoreMedir").Content = all ? "Fechar avançado" : "Avançado"; Show("ToExport", all || last != null || reports.Any(r => r != null));
            Text("MedirSub", live ? "O FPS das suas partidas, medido enquanto você joga pelo app." : Is("Win") ? "O modo de tela e os ajustes do Windows que outros otimizadores usam." : Shown() ? "O que cada otimização fez neste PC, testada sozinha." : each ? "Comece por aqui. O app testa cada otimização sozinha e mostra o que vale ligar neste PC." : Is("Full") ? "A mesma comparação, com o dobro de corridas e alternando a ordem." : "O PC sem nada contra o que está ligado agora.");
            Show("Versus", !each && !live); Show("EachPanel", each); Show("GamesPanel", live); Show("HistoryPanel", !each && !live); Show("MeterBox", live);
            Text("Delta", warming ? "Aquecendo" : running ? (current + 1) + " de " + runs.Length : both ? Percent(d) : "Sem dados"); El<TextBlock>("Delta").FontSize = warming || !running && !both ? 32 : 54;
            Text("DeltaHint", warming ? "não conta no resultado" : running ? (Engine.Order(runs.Length)[current] ? "agora com otimização" : "agora sem otimização") : !both ? "Meça uma vez" : Math.Abs(d) < 3 ? "variação normal" : d > 0 ? "de FPS médio" : "piorou neste PC");
            bool ready = Game.BenchReady() || preview, full = Is("Full"), use = Shown() && Pending(), half = Shown() && Engine.Half(report);
            string line = eachRun ? "Corrida " + Math.Min(done + 1, Math.Max(total, 1)) + " de " + Math.Max(total, 1) : running ? (warming ? "Aquecendo" : "Corrida " + (current + 1) + " de " + runs.Length) : !ready ? "Falta o mapa de teste" : each ? "Uns " + (set == 0 ? 40 : (int)Math.Ceiling(winRuns * 2.5 / 5) * 5) + " minutos, " + (set == 0 ? 16 : winRuns) + " corridas" : "Uns " + (full ? 13 : 5) + " minutos, " + (full ? 4 : 2) + " corridas";
            string hint = eachRun ? trying + ". O CS2 abre e fecha sozinho, não mexa no PC." : running ? "O CS2 abre e fecha sozinho. Não troque de janela." : !ready ? (mapAsked ? "Clique em Inscrever-se na página que abriu na Steam, espere baixar e volte aqui." : "É grátis, na Oficina da Steam.") : open ? "Feche o CS2 para medir." :
                each ? "Basta uma vez. O CS2 abre e fecha sozinho: deixe rodando quando não for usar o PC." : "O CS2 abre e fecha sozinho. Não mexa no PC enquanto isso.";
            if (use) { line = half ? "O teste parou no meio, " + report.Items.Count + " de " + report.Of : "O resultado ainda não está valendo"; hint = Brief(PlanNow()) + " Você vê a lista antes."; }
            else if (half) { line = "O teste parou no meio, " + report.Items.Count + " de " + report.Of; hint = (open ? "Feche o CS2 para medir. " : "") + "O que foi medido já está valendo. Testar de novo mede tudo, do começo."; }
            if (rivals != "" && !live && !running && !eachRun && !use) hint += " Feche antes: " + rivals + " pode mudar o resultado.";
            if (live) { line = "Partidas de verdade"; hint = "Contadas pelo próprio Windows enquanto você joga pelo app."; }
            Tell("BenchLine", line); Text("BenchHint", hint);
            var b = El<Button>("Bench"); bool any = running || eachRun; b.Content = any ? "Parar" : !ready ? "Instalar mapa" : each && report != null ? "Testar de novo" : "Começar"; Show("Bench", !live && !use); Show("UseBest", use); El<Button>("UseBest").IsEnabled = !busy; b.IsEnabled = any ? !engine.Cancel : !busy && (!open || !ready);
            bool shells = running || eachRun && total <= 24 && total > 0; Show("BenchClipBox", shells);
            if (running) Magazine("BenchClip", runs.Select((s, i) => new[] { "Corrida " + (i + 1), s != null ? "ok" : i == current && !warming ? "run" : "wait" }).ToList());
            else if (shells) Magazine("BenchClip", Enumerable.Range(0, total).Select(i => new[] { "Corrida " + (i + 1), i < done ? "ok" : i == done ? "run" : "wait" }).ToList());
            if (each) EachView(open); else if (live) GamesView(); else Hist();
        }
        /// Tinta de cada lado do placar: escura sobre o lado aceso.
        static void Ink(int side, string off, string offName, string offLow, string on, string onName, string onLow, string mid, string midHint)
        {
            Action<string, string> c = (n, k) => { if (n != "") El<TextBlock>(n).Foreground = Br_(k); }; string l = side < 0 ? "S950" : "Bone", r = side > 0 ? "S950" : "Bone";
            c(off, side < 0 ? "S950" : side > 0 ? "S400" : "Bone"); c(offName, l); c(offLow, side < 0 ? "S950" : "S400"); c(on, side > 0 ? "S950" : side < 0 ? "S400" : "C4"); c(onName, r); c(onLow, side > 0 ? "S950" : "S400"); c(mid, l); c(midHint, side < 0 ? "S950" : "S400");
        }
        static readonly Dictionary<string, double> shown = new Dictionary<string, double>();
        static void Side(string n, double avg, double low)
        {
            var t = El<TextBlock>("Avg" + n); double was; bool known = shown.TryGetValue(n, out was);
            if (!known || Math.Abs(was - avg) > .01) { shown[n] = avg; if (avg <= 0) t.Text = "–"; else if (known) Move.Count(t, 0, avg); else t.Text = Move.Format(avg); } // so conta quando chega um numero novo
            Text("Low" + n, avg > 0 ? "1% pior: " + Math.Round(low) + " FPS" : "Sem medição");
        }
        static readonly Dictionary<string, string> drawn = new Dictionary<string, string>();
        /// true = o conteudo mudou e a lista precisa ser refeita.
        static bool Changed(string list, string sig) { string s; if (drawn.TryGetValue(list, out s) && s == sig) return false; drawn[list] = sig; El<StackPanel>(list).Children.Clear(); return true; }
        static Border Row(double[] wide, double height, params UIElement[] cells)
        {
            var g = new Grid { MinHeight = height };
            for (int i = 0; i < cells.Length; i++) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = wide[i] < 0 ? new GridLength(-wide[i]) : new GridLength(wide[i], GridUnitType.Star) }); var e = cells[i] as FrameworkElement; if (e == null) continue; if (!(e is Gauge)) e.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(e, i); g.Children.Add(e); }
            return new Border { BorderBrush = Br_("S800"), BorderThickness = new Thickness(0, 0, 0, 1), Child = g };
        }
        static TextBlock Cell(string text, string color = "Bone", double size = 14, bool strong = false, bool right = false)
        {
            var t = Line(text, size, color, strong); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.Margin = new Thickness(0, 0, right ? 0 : 12, 0); if (right) t.TextAlignment = TextAlignment.Right; if (text.Length > 14) t.ToolTip = text; return t;
        }
        static TextBlock Big(string text, string color = "Bone") { return new TextBlock { Text = text, FontFamily = (FontFamily)w.FindResource("Display"), FontWeight = FontWeights.Black, FontSize = 28, Foreground = Br_(color) }; }

        static StackPanel Empty(string title, string text)
        {
            var s = new StackPanel { Margin = new Thickness(0, 30, 0, 0), MaxWidth = 560, HorizontalAlignment = HorizontalAlignment.Left }; s.Children.Add(new TextBlock { Text = title, Style = Look("H1"), FontSize = 40 }); s.Children.Add(new TextBlock { Text = text, Style = Look("Soft"), FontSize = 16, LineHeight = 24, Margin = new Thickness(0, 10, 0, 0) }); return s;
        }
        static void Hist()
        {
            Show("HistoryTitle", history.Count > 0); if (!Changed("History", history.Count + "|" + (history.Count > 0 ? history[0].When + history[0].On : ""))) return;
            foreach (var m in history)
            {
                double d = Gain(m); DateTime when;
                El<StackPanel>("History").Children.Add(Row(new[] { 1.5, 0.8, 1.3, 0.6 }, 46, Cell(DateTime.TryParse(m.When, out when) ? when.ToString("ddd, d 'de' MMM, HH:mm", Br) : "Primeira medição"), Cell(m.Runs + " corridas", "S400"),
                    Cell(Math.Round(m.Off) + " para " + Math.Round(m.On) + " FPS"), Cell(Percent(d), d >= 3 ? "Gain" : d <= -3 ? "Blood" : "Bone", 15, true, true)));
            }
        }
        static readonly double[] EachWide = { 2.1, 2.4, -74, -84, -150 };
        static HashSet<string> grown = new HashSet<string>();
        static void EachView(bool open)
        {
            var names = trials != null ? trials.Select(t => new[] { t.Id, t.Name }).ToList() : report != null ? (more.Contains("Medir") ? report.Items : Engine.Short(report)).Select(v => new[] { v.Id, v.Name }).ToList() : new List<string[]>();
            string sig = set + "|" + more.Contains("Medir") + "|" + trying + "|" + string.Join(",", names.Select(n => n[0])) + "|" + string.Join(",", fresh) + "|" + (report == null ? "" : report.When + report.Base);
            if (Changed("EachRows", sig) && names.Count > 0)
            {
                var box = El<StackPanel>("EachRows"); double band = report == null ? 1.5 : report.Margin, max = Math.Max(band * 2.5, report == null ? 5 : report.Items.Select(i => Math.Abs(i.Avg)).DefaultIfEmpty(5).Max() * 1.1); int late = 0;
                box.Children.Add(Row(EachWide, 30, Cell("Sozinha, contra o PC sem nenhuma", "S400", 13), At(new TextBlock { Text = "Faixa clara: variação normal", FontSize = 13, Foreground = Br_("S400"), TextAlignment = TextAlignment.Center }, 1), Cell("FPS", "S400", 13, false, true), Cell("1% pior", "S400", 13, false, true), Cell("Resultado", "S400", 13, false, true)));
                foreach (var n in names)
                {
                    var v = report == null || trials != null && !fresh.Contains(n[0]) ? null : report.Items.FirstOrDefault(i => i.Id == n[0]); bool now = trials != null && trying == n[1];
                    if (v == null) { box.Children.Add(Row(EachWide, 44, Cell(n[1], now ? "Bone" : "S400", 14, true), null, null, null, Cell(now ? "Medindo" : trials != null ? "Na fila" : "", now ? "Ember" : "S400", 14, true, true))); continue; }
                    string color = v.Result == "ajuda" ? "Gain" : v.Result == "piora" ? "Blood" : v.Result == "misto" ? "Ember" : "S400";
                    var g = new Gauge { Value = v.Avg, Margin_ = band, Max = max, Fill = Br_(color == "Ember" ? (v.Avg < 0 ? "Blood" : "Gain") : color), Band = Br_("S800"), Zero = Br_("S500"), Margin = new Thickness(8, 0, 8, 0), ToolTip = n[1] + ": " + Signed(v.Avg) + " de FPS médio. Variação normal: " + band.ToString("0.0", Br) + "%" };
                    var r = Badge(v.Result, v.Result == "ajuda" ? "Ajuda" : v.Result == "piora" ? "Piora" : v.Result == "misto" ? "Ajuda e piora" : "Sem diferença");
                    box.Children.Add(Row(EachWide, 44, Cell(n[1], "Bone", 14, true), g, Cell(Signed(v.Avg), "Bone", 14, true, true), Cell(Signed(v.Low), "S400", 14, false, true), r));
                    if (grown.Add(set + v.Id + report.When) && trials != null) g.Grow(late++ * 40);
                }
            }
            if (names.Count == 0) { if (El<StackPanel>("EachRows").Children.Count == 0) El<StackPanel>("EachRows").Children.Add(Empty("Nada testado ainda", set == 0 ? "No fim, aparece aqui o que ajuda, o que não muda nada e o que piora neste PC. Aí é só clicar em Usar o melhor: você vê a lista antes de mudar." : "Cada ajuste roda sozinho, e tudo volta ao normal entre as corridas. No fim, você vê o que valeu neste PC.")); Text("EachNote", ""); Show("EachButtons", false); return; }
            DateTime when; string date = report != null && DateTime.TryParse(report.When, out when) ? when.ToString("d 'de' MMMM, HH:mm", Br) + ". " : "";
            Text("EachNote", report == null || trials != null && fresh.Count == 0 ? "As diferenças aparecem conforme as corridas terminam." : date + "Sem nada: " + Math.Round(report.Base) + " FPS, 1% pior " + Math.Round(report.BaseLow) + ". Só conta diferença maior que a variação normal: " + report.Margin.ToString("0.0", Br) + "% no FPS médio e " + report.MarginLow.ToString("0.0", Br) + "% no 1% pior." + (set == 1 ? StretchNote() : ""));
            bool again_ = more.Contains("Medir"), ready = Game.BenchReady() || preview; int again = report == null || trials != null || !again_ ? 0 : Finalists(); if (!ready && mapAsked && Shown()) Text("EachNote", "Clique em Inscrever-se na página que abriu na Steam, espere baixar e volte aqui.");
            var old = El<Button>("Retest"); old.Content = ready ? "Testar de novo" : "Instalar mapa de teste"; old.IsEnabled = !busy && (!open || !ready); bool main = !Pending() && Engine.Half(report); // com o teste pela metade, testar de novo e o botao laranja
            Show("EachButtons", trials == null && report != null && (!main || again > 0)); Show("Retest", !main); Show("Again", again > 0); El<Button>("Again").IsEnabled = !busy && !open;
            El<Button>("Again").Content = "Confirmar os melhores, " + (again * 2 + 2) + " corridas";
        }
        static void GamesView()
        {
            Text("GamesNote", games.Count == 0 ? "" : "Sem contar menu, carregamento e o tempo fora do jogo. O suspeito é quem mais gastou CPU na hora dos engasgos: é um indício, não uma prova.");
            if (!Changed("GameRows", games.Count + "|" + (games.Count > 0 ? games[0].When : ""))) return;
            if (games.Count == 0) { El<StackPanel>("GameRows").Children.Add(Empty("Nenhuma partida ainda", "Jogue pelo app, fora da FACEIT, e a partida aparece aqui: FPS de verdade, 1% pior, engasgos e o provável culpado.")); return; }
            var wide = new[] { 1.4, 0.7, 0.7, 0.7, 1.7, 1.7 }; var box = El<StackPanel>("GameRows"); box.Children.Add(Row(wide, 30, Cell("Partida", "S400", 13), Cell("Tempo", "S400", 13), Cell("FPS", "S400", 13), Cell("1% pior", "S400", 13), Cell("Engasgos", "S400", 13), Cell("Na hora deles", "S400", 13)));
            foreach (var m in games)
            {
                DateTime when; bool clean = m.Big + m.Small == 0;
                box.Children.Add(Row(wide, 54, Cell(DateTime.TryParse(m.When, out when) ? when.ToString("d 'de' MMM, HH:mm", Br) : ""), Cell(m.Minutes + " min", "S400"), Big(Math.Round(m.Avg).ToString()), Big(Math.Round(m.Low).ToString(), "S400"), Cell(clean ? "Nenhum" : m.Big + " grandes, " + m.Small + " pequenos", m.Big > 0 ? "Ember" : "Bone"), Cell(clean ? "–" : FrameMeter.Explain(m.Suspect), "S400")));
            }
        }

        // ------------------------------------------------------------ Raio-X
        static void XRayView(List<Check> l)
        {
            int bad = l.Count(c => c.State == "bad"), warn = l.Count(c => c.State == "warn"), ok = l.Count(c => c.State == "ok");
            Say("RaioTitle", bad > 0 ? (bad == 1 ? "1 coisa para arrumar" : bad + " coisas para arrumar") : warn > 0 ? (warn == 1 ? "1 coisa para melhorar" : warn + " coisas para melhorar") : "Tudo certo por aqui");
            Text("RaioSub", (bad > 0 && warn > 0 ? "E mais " + warn + (warn == 1 ? " que dá" : " que dão") + " para melhorar. " : "") + "O app só confere. Quem muda é você.");
            var side = El<StackPanel>("RaioTally"); side.Children.Clear();
            foreach (var x in new[] { new object[] { bad, "para arrumar", "Blood" }, new object[] { warn, "para melhorar", "Ember" }, new object[] { ok, ok == 1 ? "certa" : "certas", "Gain" } })
            {
                int n = (int)x[0]; var t = new TextBlock { FontFamily = (FontFamily)w.FindResource("Display"), FontWeight = FontWeights.Black, FontSize = 72, LineHeight = 66, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, Foreground = Br_(n > 0 ? (string)x[2] : "S500") };
                Move.Count(t, 0, n); side.Children.Add(t); var u = Line((string)x[1], 14, "S400", true); u.Margin = new Thickness(2, 0, 0, 20); side.Children.Add(u);
            }
            var box = El<StackPanel>("RaioRows"); box.Children.Clear(); int k = 0;
            foreach (var c in l.Where(c => c.State == "bad" || c.State == "warn").OrderBy(c => c.State == "bad" ? 0 : 1)) { var r = Trouble(c); box.Children.Add(r); Move.Enter(r, 0, 16, Move.Base, Math.Min(k++, 6) * 35); }
            var rest = l.Where(c => c.State != "bad" && c.State != "warn").GroupBy(c => c.Group).ToList(); if (rest.Count == 0) return;
            var cols = new Columns { Gap = 28, MinColumn = 330, Margin = new Thickness(0, k > 0 ? 18 : 0, 0, 0) }; box.Children.Add(cols);
            foreach (var g in rest) { var s = new StackPanel(); var h = new TextBlock { Text = g.Key, Style = Look("H2"), Margin = new Thickness(0, 0, 0, 4) }; s.Children.Add(h); foreach (var c in g) s.Children.Add(Fine(c)); cols.Children.Add(s); }
            Move.Enter(cols, 0, 16, Move.Base, Math.Min(k, 6) * 35);
        }
        static Button Fix(Check c)
        {
            var b = new Button { Content = c.LinkText, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) }; string link = c.Link; AutomationProperties.SetName(b, c.LinkText + ": " + c.Title);
            b.Click += delegate { try { System.Diagnostics.Process.Start("explorer.exe", "\"" + link + "\""); } catch (Exception e) { Text("RaioSub", e.Message); } }; return b;
        }
        /// O que pede atencao: linha grande, com o caminho.
        static Border Trouble(Check c)
        {
            bool bad = c.State == "bad"; var g = new Grid(); foreach (var x in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = x });
            var i = Icon(bad ? "fail" : "warn", bad ? "Blood" : "Ember", bad ? "Arrumar" : "Dá para melhorar"); i.VerticalAlignment = VerticalAlignment.Top; i.Margin = new Thickness(0, 2, 14, 0); g.Children.Add(i);
            var s = At(new StackPanel(), 1); s.Children.Add(Line(c.Title + ": " + c.Now, 15, "Bone", true)); if (c.Fix != "") { var f = Line(c.Fix, 14, "S400"); f.Margin = new Thickness(0, 4, 0, 0); f.LineHeight = 20; s.Children.Add(f); } g.Children.Add(s);
            if (c.Link != null) g.Children.Add(At(Fix(c), 2));
            return new Border { Background = Br_("S850"), CornerRadius = new CornerRadius(10), Padding = new Thickness(18, 14, 16, 15), Margin = new Thickness(0, 0, 0, 6), Child = g };
        }
        static Border Fine(Check c)
        {
            var g = new Grid { MinHeight = 38 }; foreach (var x in new[] { new GridLength(26), new GridLength(1, GridUnitType.Star), new GridLength(1.1, GridUnitType.Star) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = x }); bool ok = c.State == "ok";
            var i = Icon(ok ? "ok" : "skip", ok ? "Gain" : "S500", ok ? "Certo" : "Aviso"); i.VerticalAlignment = VerticalAlignment.Top; i.Margin = new Thickness(0, 10, 0, 0); g.Children.Add(i);
            var t = At(Line(c.Title, 14, "Bone", true), 1); t.Margin = new Thickness(0, 9, 12, 9); g.Children.Add(t); var s = At(new StackPanel { Margin = new Thickness(0, 9, 0, 9) }, 2); s.Children.Add(Line(c.Now, 14, "S400")); g.Children.Add(s);
            if (c.Fix != "") { var f = Line(c.Fix, 13, "S400"); f.Margin = new Thickness(0, 3, 0, 0); s.Children.Add(f); }
            if (c.Link != null) { var b = Fix(c); b.Style = Look("Link"); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(b); }
            return new Border { BorderBrush = Br_("S800"), BorderThickness = new Thickness(0, 0, 0, 1), Child = g };
        }
    }
}
