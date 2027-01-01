using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace Rage
{
    /// Servidores ao vivo em Treinar: DM e Retake. A lista se atualiza sozinha enquanto a aba esta na frente, e nunca durante a partida.
    static partial class App
    {
        class Card { public Servers.Live L; public RadioButton Button; public Scene S; public TextBlock Name, Sub, Count; }
        static List<Servers.Live> lives; static readonly List<Card> cards = new List<Card>(); static Servers.Memory memory = new Servers.Memory(); // lives nulo: ainda nao perguntou
        static readonly Dictionary<string, string> chosen = new Dictionary<string, string> { { "dm", "" }, { "retake", "" } }; static bool asking, offline; static DateTime askedAt; // offline: a foto da tela usa dados de exemplo
        static readonly HashSet<string> own = new HashSet<string>(); static bool picking; // own: abas em que o jogador escolheu. Nelas o app nao troca o servidor
        static string LiveTab() { return Is("TabRetake") ? "retake" : Is("TabDm") && !Is("DmBots") ? "dm" : ""; } // vazio: a aba nao tem servidor
        static Servers.Network Net(Servers.Live l) { return book.Networks.First(n => n.Id == l.Net); }
        static Servers.Live Now_(string address) { return lives == null ? null : lives.FirstOrDefault(l => l.Address == address); }
        static Panel LiveBox(string tab) { return El<Panel>(tab == "dm" ? "LiveDm" : "LiveRetake"); }

        // ------------------------------------------------------------ Identidade de cada rede. Desenhos nossos: nenhum logo de fora vai no app
        static System.Windows.Media.Brush Hue(Servers.Network n) { return Br_(n.Look == "fps" ? "Ice" : "Fade"); }
        /// Velocimetro para a rede boa de FPS, chama para a Fire Games.
        static FrameworkElement Emblem(Servers.Network n, double size)
        {
            bool fps = n.Look == "fps"; var p = new System.Windows.Shapes.Path { Data = System.Windows.Media.Geometry.Parse(fps ? "M3,13 A6.6,6.6 0 1 1 13,13 M8,9.4 L11.2,5.6" : "M8.4,0.8 C8.8,4 13,5.6 13,10.2 A5,5 0 0 1 3,10.2 C3,8 4,6.6 5,5.6 C5.2,7 5.8,7.8 6.6,7.8 C7.6,5.8 6.9,3.2 8.4,0.8 Z") };
            if (fps) { p.Stroke = Hue(n); p.StrokeThickness = 2; p.StrokeStartLineCap = p.StrokeEndLineCap = System.Windows.Media.PenLineCap.Round; } else p.Fill = Hue(n);
            var c = new Canvas { Width = 16, Height = 16 }; c.Children.Add(p); return new Viewbox { Width = size, Height = size, Child = c, VerticalAlignment = VerticalAlignment.Center };
        }
        static TextBlock Big(string s, double size) { var t = Line(s, size, "Bone"); t.FontFamily = (System.Windows.Media.FontFamily)w.FindResource("Display"); t.FontWeight = FontWeights.Black; t.LineHeight = size; t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; return t; }
        /// Selo: simbolo, nome e o forte da rede.
        static StackPanel Seal(Servers.Network n, double icon, double name, double perk)
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal, IsHitTestVisible = false }; var e = Emblem(n, icon); e.Margin = new Thickness(0, 0, icon * .32, 0); r.Children.Add(e);
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(Big(n.Name, name)); var k = Line(n.Perk, perk, "Bone", true); k.Foreground = Hue(n); k.Margin = new Thickness(0, 2, 0, 0); t.Children.Add(k); r.Children.Add(t); return r;
        }
        static void Banner(string box, string tab)
        {
            var n = book.Networks.First(x => x.Tab == tab); var g = El<Grid>(box); var s = new Scene { Kind = n.Look, Radius = 12, Flag = true }; g.Children.Add(s); var words = Seal(n, 40, 42, 16); words.HorizontalAlignment = HorizontalAlignment.Left; words.VerticalAlignment = VerticalAlignment.Center; words.Margin = new Thickness(16, 0, 0, 0); g.Children.Add(words);
            g.MouseEnter += delegate { s.Play(0, 900); }; g.IsVisibleChanged += delegate { if (g.IsVisible) s.Play(120); };
        }
        static string sealed_ = "";
        /// Selo grande no palco. Nulo: o que esta no palco nao e de nenhuma rede.
        static void StageSeal(Servers.Network n)
        {
            string id = n == null ? "" : n.Id; if (sealed_ == id) return; sealed_ = id; Show("StageNet", n != null); if (n == null) return; var b = El<Border>("StageNet"); b.Child = Seal(n, 38, 34, 15); Move.Enter(b, -20, 0, Move.Slow, 160);
        }

        static void BuildLive()
        {
            Banner("NetDm", "dm"); Banner("NetRetake", "retake");
            foreach (string n in new[] { "DmBots", "DmLive" }) El<RadioButton>(n).Checked += delegate { copied = false; Refresh(); LiveTick(); };
            foreach (string n in new[] { "LiveAgain", "LiveAgain2" }) Click(n, () => AskLive(true, true));
        }
        /// Chamado pelo relogio e ao abrir a aba. Com a janela atras do jogo, nao pergunta nada.
        static void LiveTick()
        {
            if (busy || page != "Treinar" || LiveTab() == "" || !w.IsActive || DateTime.Now - askedAt < TimeSpan.FromSeconds(15)) return;
            AskLive(lives == null, lives == null && Servers.Old(memory, DateTime.UtcNow));
        }
        /// sort: refaz os cards na ordem certa. Sem isso, so os numeros mudam e os novos entram no fim, para nenhum card fugir do mouse.
        /// search: depois, procura servidores novos na Steam. Leva uns 12 s, entao roda por tras com a lista ja na tela.
        static void AskLive(bool sort, bool search)
        {
            if (asking || offline) return; asking = true; askedAt = DateTime.Now; if (sort) Refresh(); var m = new Servers.Memory { At = memory.At, Found = memory.Found.ToList() }; 
            bool find = search && !sort; Task.Run(() => Servers.Now(book.Networks, m, find)).ContinueWith(t => Ui(() =>
            {
                asking = false; askedAt = DateTime.Now; if (!t.IsFaulted) { memory = m; if (find && !preview) Microsoft.Win32.Registry.SetValue(SettingsKey, "Found", new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(m)); GiveLive(t.Result, sort); } else if (lives == null) GiveLive(new List<Servers.Live>(), true); if (search && !find && !busy) AskLive(false, true); Refresh();
            }));
        }
        static void GiveLive(List<Servers.Live> got, bool sort)
        {
            lives = got; 
            if (!sort)
            {
                foreach (var c in cards) Fill(c, Now_(c.L.Address));
                foreach (var x in Servers.Order(got.Where(g => cards.All(c => c.L.Address != g.Address)))) { string tab = Net(x).Tab; var c = LiveCard(x, tab); cards.Add(c); LiveBox(tab).Children.Add(c.Button); Move.Enter(c.Button, 0, 14, Move.Base); }
                foreach (string tab in new[] { "dm", "retake" }) { var now = Now_(chosen[tab]); if (!own.Contains(tab) && (now == null || now.Full || now.Locked)) PickLive(tab); } return;
            }
            cards.Clear();
            foreach (string tab in new[] { "dm", "retake" })
            {
                var box = LiveBox(tab); box.Children.Clear(); var l = Servers.Order(got.Where(x => Net(x).Tab == tab)); string now = chosen[tab];
                if (l.All(x => x.Address != now) && (tab != "dm" || AllServers().All(s => s.Address != now))) { chosen[tab] = Servers.Best(l); own.Remove(tab); }
                foreach (var x in l) { var c = LiveCard(x, tab); cards.Add(c); picking = true; c.Button.IsChecked = x.Address == chosen[tab]; picking = false; box.Children.Add(c.Button); }
                if (LiveTab() == tab) for (int i = 0; i < box.Children.Count; i++) Move.Enter((FrameworkElement)box.Children[i], 0, 14, Move.Base, i * 24);
            }
            ServerRows();
        }
        /// Escolhe pelo jogador, enquanto ele nao escolheu.
        static void PickLive(string tab)
        {
            string best = Servers.Best(lives.Where(l => Net(l).Tab == tab)); own.Remove(tab); picking = true; foreach (var c in cards) if (Net(c.L).Tab == tab) c.Button.IsChecked = c.L.Address == best; picking = false; chosen[tab] = best;
        }
        static Card LiveCard(Servers.Live l, string tab)
        {
            var c = new Card { L = l, S = new Scene(), Name = Line("", 15, "Bone", true), Sub = Line("", 13, "S400"), Count = Line("", 13, "Bone", true) }; foreach (var t in new[] { c.Name, c.Sub }) { t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; }
            var g = new Grid { Height = 96 }; g.Children.Add(c.S); var words = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(12, 0, 8, 8), IsHitTestVisible = false }; words.Children.Add(c.Name); words.Children.Add(c.Sub); g.Children.Add(words);
            var mark = new StackPanel { Orientation = Orientation.Horizontal }; var em = Emblem(Net(l), 14); em.Margin = new Thickness(0, 0, 5, 0); mark.Children.Add(em); mark.Children.Add(Line(Net(l).Name, 13, "Bone", true));
            g.Children.Add(new Border { Background = Br_("S950"), CornerRadius = new CornerRadius(6), Padding = new Thickness(6, 2, 8, 3), Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Child = mark });
            // Quantos jogam fica sobre a foto, com fundo, para dar para ler em qualquer mapa
            g.Children.Add(new Border { Background = Br_("S950"), CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 2, 7, 3), Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Child = c.Count });
            c.Button = new RadioButton { Style = Look("Tile"), GroupName = "live" + tab, Content = g }; Fill(c, l);
            c.Button.Checked += delegate { if (picking) return; own.Add(tab); chosen[tab] = c.L.Address; copied = false; if (tab == "dm") Rows(null); Refresh(); };
            c.Button.MouseEnter += delegate { c.S.ZoomTo(1.08); c.S.Play(0, 900); }; c.Button.MouseLeave += delegate { c.S.ZoomTo(1); }; c.Button.GotKeyboardFocus += (o, e) => { if (e.KeyboardDevice.IsKeyDown(Key.Tab) || e.KeyboardDevice.IsKeyDown(Key.Left) || e.KeyboardDevice.IsKeyDown(Key.Right)) c.S.Play(0, 900); }; return c;
        }
        /// now nulo: o servidor nao respondeu desta vez.
        static void Fill(Card c, Servers.Live now)
        {
            string old = c.L.Map; if (now != null) c.L = now; var l = c.L; var n = Net(l); bool can = now != null && !l.Full && !l.Locked; string count = now == null ? "Sem sinal" : l.Locked ? "Com senha" : l.Full ? "Cheio" : l.People + " de " + l.Max;
            c.Name.Text = Servers.MapName(l.Map, book.Places); c.Sub.Text = Servers.KindName(l, n); c.Count.Text = count; c.Count.Foreground = Br_(can && l.People > 0 ? "Bone" : "S400"); c.S.Opacity = can ? 1 : .45;
            if (c.S.Kind == "" || old != l.Map) { Draw(c.S, "dm", PhotoOf(l.Map)); c.S.InvalidateVisual(); } AutomationProperties.SetName(c.Button, c.Sub.Text + " na " + c.Name.Text + ", " + n.Name + ", " + count);
        }
        /// O mapa oficial da foto. "de_mirage_fps" usa a da Mirage. Desconhecido fica com o mural.
        static string PhotoOf(string map) { return PhotoMaps().FirstOrDefault(x => map == x || map.StartsWith(x + "_")) ?? ""; }
        static IEnumerable<string> PhotoMaps() { return book.Places.Select(p => p.Id).Concat(new[] { "de_overpass", "de_vertigo", "de_train" }); } // os servidores jogam mais mapas do que os do app
        static void Rows(RadioButton keep) { foreach (var o in El<StackPanel>("SrvRows").Children.OfType<DockPanel>()) foreach (var r in o.Children.OfType<RadioButton>()) if (r != keep) r.IsChecked = false; }

        static Train.Plan LivePlan(string tab)
        {
            string a = chosen[tab]; var l = Now_(a); if (l == null) { var c = cards.FirstOrDefault(x => x.L.Address == a); if (c != null) l = c.L; } var s = l == null && tab == "dm" ? AllServers().FirstOrDefault(x => x.Address == a) : null;
            return new Train.Plan { Kind = "servidor", Map = l != null || s != null ? a : "", Name = l != null ? Servers.KindName(l, Net(l)) + ", " + Servers.MapName(l.Map, book.Places) : s != null ? s.Name : "" };
        }
        static void LiveStage(Train.Plan p)
        {
            var c = cards.FirstOrDefault(x => x.L.Address == p.Map); if (c != null) { var l = c.L; var n = Net(l); OnStage("l" + l.Address + l.Map, s => Draw(s, "dm", PhotoOf(l.Map)), Servers.MapName(l.Map, book.Places), Servers.KindName(l, n) + ". " + l.People + " de " + l.Max + " jogando, " + l.Ping + " ms." + (n.Note == "" ? "" : " " + n.Note)); return; }
            Action<Scene> wall = s => { Draw(s, "", null); s.Photo = El<Image>("Mural").Source; }; if (p.Map != "") { OnStage("s" + p.Map, wall, p.Name, p.Map); return; }
            bool wait = asking || lives == null; bool some = !wait && cards.Any(x => Net(x.L).Tab == LiveTab()); OnStage("w" + wait + some, wall, wait ? "Procurando" : some ? "Tudo cheio" : "Sem resposta", wait ? "Vendo quais servidores estão no ar." : some ? "Nenhuma vaga agora. Os números mudam sozinhos a cada 15 segundos." : "Nenhum servidor respondeu. Confira a internet e clique em Atualizar.");
        }
        static void LiveView()
        {
            string tab = LiveTab(); bool dmTab = Is("TabDm"); Show("DmServers", dmTab && tab == "dm"); Show("DmMaps", dmTab && tab == ""); foreach (string n in new[] { "LiveAgain", "LiveAgain2" }) { El<Button>(n).IsEnabled = !asking && !busy; El<Button>(n).Content = asking ? "Atualizando" : "Atualizar"; }
            if (tab == "") return; int on = cards.Count(c => Net(c.L).Tab == tab), people = cards.Where(c => Net(c.L).Tab == tab).Sum(c => c.L.People); Text(tab == "dm" ? "LiveNote" : "LiveNote2", lives == null ? "Procurando servidores" : on == 0 ? "Nenhum servidor respondeu" : on + (on == 1 ? " servidor no ar, " : " servidores no ar, ") + people + " jogando");
        }
        /// Texto ao lado do botao laranja.
        static string LiveHint(Train.Plan p) { if (p.Map == "") return "Escolha um servidor para entrar."; var l = Now_(p.Map); return l != null && l.Full ? "Está cheio agora. Escolha outro ou espere abrir vaga." : l != null && l.Locked ? "Este servidor pede senha." : "O CS2 abre e entra direto nesse servidor."; }
    }
}
