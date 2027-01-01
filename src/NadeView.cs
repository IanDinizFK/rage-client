using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Rage
{
    /// Aba Granadas: escolhe o mapa e o tipo, ve no radar onde cai e de onde se joga, e o CS2 abre no lugar com a mira marcada.
    static partial class App
    {
        static Nades.Book nades; static readonly Dictionary<string, Radar.Pictures> charts = new Dictionary<string, Radar.Pictures>(); static readonly Dictionary<string, List<Nades.Nade>> lineups = new Dictionary<string, List<Nades.Nade>>(); static readonly HashSet<string> chartAsked = new HashSet<string>();
        static string nadeKind = "exec", nadePick = "", nadeShown = ""; static Nades.Nade nadeWay; // nadePick: nome do exec ou Id da primeira granada do alvo
        static readonly string[][] NadeKinds = { new[] { "exec", "Execs" }, new[] { "smoke", "Smokes" }, new[] { "flash", "Flashes" }, new[] { "molotov", "Molotovs" }, new[] { "he", "HE" }, new[] { "roubada", "Roubadas" } };
        static readonly string[][] NadeMapNames = { new[] { "de_mirage", "Mirage" }, new[] { "de_inferno", "Inferno" }, new[] { "de_dust2", "Dust II" }, new[] { "de_nuke", "Nuke" }, new[] { "de_ancient", "Ancient" }, new[] { "de_anubis", "Anubis" }, new[] { "de_cache", "Cache" }, new[] { "de_overpass", "Overpass" }, new[] { "de_train", "Train" }, new[] { "de_vertigo", "Vertigo" } };
        static string NadeMapName() { return NadeMapNames.First(m => m[0] == nadeMap)[1]; }
        static string Pak() { return System.IO.Path.Combine(Game.CfgDir(), @"..\pak01_dir.vpk"); }
        static List<Nades.Nade> MapNades() { List<Nades.Nade> l; return lineups.TryGetValue(nadeMap, out l) ? l : nades.Maps.TryGetValue(nadeMap, out l) ? l : new List<Nades.Nade>(); }
        static List<Nades.Target> Targets() { return Nades.Group(MapNades().Where(n => nadeKind == "exec" || n.Type == nadeKind || nadeKind == "roubada" && n.Tags.Contains("roubada"))); }
        static List<Nades.Exec> Execs() { return nades.Execs.Where(e => e.Map == nadeMap).ToList(); }
        static List<Nades.Nade> Of(Nades.Exec e) { var l = MapNades(); return e.Ids.Select(i => l.First(n => n.Id == i)).ToList(); }

        static void BuildNades()
        {
            nades = Nades.Load(); nadeMap = "de_mirage";
            foreach (var m in NadeMapNames)
            {
                var x = m; var s = new Scene { Radius = 8 }; Draw(s, "", x[0]); photoTiles["Na" + x[0]] = s; var g = new Grid { Height = 46 }; g.Children.Add(s); var n = Line(x[1], 13, "Bone", true); n.Margin = new Thickness(8, 0, 4, 5); n.VerticalAlignment = VerticalAlignment.Bottom; n.TextWrapping = TextWrapping.NoWrap; n.IsHitTestVisible = false; g.Children.Add(n);
                var c = new RadioButton { Style = Look("Tile"), GroupName = "nademap", Content = g, IsChecked = x[0] == nadeMap }; AutomationProperties.SetName(c, x[1]); w.RegisterName("Nade" + x[0], c); c.Checked += delegate { nadeMap = x[0]; nadePick = ""; copied = false; Refresh(); }; El<Panel>("NadeMaps").Children.Add(c);
            }
            foreach (var k in NadeKinds)
            {
                var x = k; var g = new Grid { Height = 40, Background = Br_("S900") }; var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(11, 0, 0, 0), IsHitTestVisible = false };
                foreach (string t in x[0] == "exec" ? new[] { "smoke", "flash" } : x[0] == "roubada" ? new string[0] : new[] { x[0] }) row.Children.Add(new NadeIcon { Type = t, Width = 15, Height = 15, Margin = new Thickness(0, 0, x[0] == "exec" && t == "smoke" ? 1 : 7, 0) }); if (x[0] == "roubada") row.Children.Add(new Viewbox { Width = 15, Height = 15, Margin = new Thickness(0, 0, 7, 0), Child = new System.Windows.Shapes.Path { Data = Geometry.Parse("M8,0.8 L10,5.6 L15.2,6 L11.3,9.4 L12.5,14.5 L8,11.8 L3.5,14.5 L4.7,9.4 L0.8,6 L6,5.6 Z"), Fill = Br_("C4") } });
                var n = Line(x[1], 14, "Bone", true); n.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(n); g.Children.Add(row); var count = Line("", 13, "S400"); count.HorizontalAlignment = HorizontalAlignment.Right; count.VerticalAlignment = VerticalAlignment.Center; count.Margin = new Thickness(0, 0, 10, 0); g.Children.Add(count); w.RegisterName("Count" + x[0], count);
                var c = new RadioButton { Style = Look("Tile"), GroupName = "nadekind", Content = g, IsChecked = x[0] == nadeKind }; AutomationProperties.SetName(c, x[1]); w.RegisterName("Kind" + x[0], c); c.Checked += delegate { nadeKind = x[0]; nadePick = ""; copied = false; Refresh(); }; El<Panel>("NadeKinds").Children.Add(c);
            }
            var r = El<Radar>("NadeRadar"); r.Picked += t => { copied = false; if (nadeKind == "exec") Pick("Kind" + t.Type); var same = Targets().FirstOrDefault(x => x.Ways.Contains(t.Ways[0])); if (same != null) { nadePick = same.Ways[0].Id; nadeWay = same.Ways[0]; Refresh(); ShowCard(); } }; r.Aimed += (t, n) => { nadeWay = n; copied = false; Refresh(); };
            Click("WayPrev", () => Turn(-1)); Click("WayNext", () => Turn(1)); Click("NadeFloor", () => { r.Under = !r.Under; r.InvalidateVisual(); FloorName(); });
        }
        static void Turn(int by) { var t = Targets().FirstOrDefault(x => x.Ways[0].Id == nadePick); if (t == null) return; int i = t.Ways.IndexOf(nadeWay); nadeWay = t.Ways[(i + by + t.Ways.Count) % t.Ways.Count]; copied = false; Refresh(); }
        static void FloorName() { El<Button>("NadeFloor").Content = El<Radar>("NadeRadar").Under ? "Ver andar de cima" : "Ver andar de baixo"; }
        /// Radar e guias da Valve saem do CS2 instalado, em segundo plano, um mapa por vez.
        static void AskChart()
        {
            string map = nadeMap; if (!chartAsked.Add(map)) return; Action work_ = () => { }; Radar.Pictures p = null; var l = new List<Nades.Nade>(); string pak = Pak();
            work_ = () => { p = Radar.Paint(Chart.Load(pak, map)); l = Nades.Official(pak, map, nades.Official); }; Action done = () => { charts[map] = p; List<Nades.Nade> mine; nades.Maps.TryGetValue(map, out mine); lineups[map] = (mine ?? new List<Nades.Nade>()).Concat(l.Where(x => x.Name != "Sem nome")).ToList(); nadeShown = ""; };
            if (offline) { work_(); done(); return; } Task.Run(work_).ContinueWith(t => Ui(() => { if (t.IsFaulted) { p = null; l.Clear(); } done(); if (page == "Treinar") Refresh(); }));
        }

        static Train.Plan NadePlan()
        {
            var p = new Train.Plan { Kind = "granadas", Map = nadeMap, Name = "Granadas na " + NadeMapName() }; if (nadeKind == "exec") { var e = Execs().FirstOrDefault(x => x.Name == nadePick); if (e != null) { p.Nades = Of(e); p.Name = e.Name + " na " + NadeMapName(); } return p; }
            if (nadeWay != null) { p.Nades = new[] { nadeWay }.Concat(MapNades().Where(n => n != nadeWay)).ToList(); p.Name = NadeTitle(nadeWay) + " na " + NadeMapName(); } return p;
        }
        static string NadeTitle(Nades.Nade n) { return (n.Type == "smoke" ? "Smoke" : n.Type == "flash" ? "Flash" : n.Type == "he" ? "HE" : "Molotov") + ": " + n.Name; }
        /// Com o CS2 ja aberto nesse mapa: troca o guia e leva ao lugar. O jogador cola no console.
        static string NadeLine(Train.Plan p) { return p.Nades.Count == 0 ? "" : "annotation_load " + Nades.File_ + "; " + Nades.Go(p.Nades[0]); }

        static void NadeView(bool open)
        {
            bool on = Is("TabNade"); Show("NadeStage", on); foreach (string n in new[] { "StageBack", "StageFront", "StageWords" }) Show(n, !on); if (!on) return; StageSeal(null); AskChart(); var execs = Execs(); var targets = Targets();
            foreach (var k in NadeKinds) { int c = k[0] == "exec" ? execs.Count : Nades.Group(MapNades().Where(n => n.Type == k[0] || k[0] == "roubada" && n.Tags.Contains("roubada"))).Count; Text("Count" + k[0], c.ToString()); El<RadioButton>("Kind" + k[0]).IsEnabled = c > 0; if (c == 0 && nadeKind == k[0]) { Pick("Kindsmoke"); return; } }
            if (nadeKind == "exec" ? execs.All(e => e.Name != nadePick) : targets.All(t => t.Ways[0].Id != nadePick)) { nadePick = nadeKind == "exec" ? execs[0].Name : targets[0].Ways[0].Id; nadeWay = null; }
            var box = El<Panel>("NadeRows"); string list = nadeMap + nadeKind + lineups.ContainsKey(nadeMap); Radar.Pictures map; charts.TryGetValue(nadeMap, out map); var r = El<Radar>("NadeRadar"); bool fresh = nadeShown != list;
            if (fresh)
            {
                nadeShown = list; box.Children.Clear(); if (nadeKind == "exec") foreach (var e in execs) { var x = e; box.Children.Add(NadeCard(x.Name, x.Name, x.Ids.Count + " granadas", Nades.Group(Of(x)), map, () => { })); }
                else foreach (var t in targets) { var x = t; box.Children.Add(NadeCard(x.Ways[0].Id, x.Name, x.Ways.Count == 1 ? x.Ways[0].From == "" ? x.Ways[0].How : x.Ways[0].From : x.Ways.Count + " jeitos", new List<Nades.Target> { x }, map, () => { nadeWay = x.Ways[0]; })); }
                for (int i = 0; i < Math.Min(8, box.Children.Count); i++) Move.Enter((FrameworkElement)box.Children[i], 0, 14, Move.Base, i * 24);
            }
            foreach (RadioButton c in box.Children) if ((string)c.Tag == nadePick && c.IsChecked != true) c.IsChecked = true;
            var exec = nadeKind == "exec" ? execs.First(e => e.Name == nadePick) : null; var chosen = exec != null ? Nades.Group(Of(exec)) : targets.Where(t => t.Ways[0].Id == nadePick).ToList(); if (exec == null && (nadeWay == null || !chosen[0].Ways.Contains(nadeWay))) nadeWay = chosen[0].Ways[0];
            string sig = nadeMap + nadeKind + nadePick + (nadeWay == null || exec != null ? "" : nadeWay.Id) + (map != null); if ((string)r.Tag != sig)
            {
                r.Tag = sig; r.Map = map; r.Targets = exec != null ? chosen : targets; r.Chosen = chosen; r.Way = exec == null ? nadeWay : null; r.Under = map != null && map.Chart.Under(chosen[0].To); r.InvalidateVisual(); r.Play(); FloorName();
                Text("NadeName", exec != null ? exec.Name : chosen[0].Name); Text("NadeText", exec != null ? exec.Text + "." : (nadeWay.From == "" ? "" : nadeWay.From + ". ") + nadeWay.How + (nadeWay.Valve ? ". Guia da Valve." : ".")); Move.Enter(El<FrameworkElement>("NadeWords"), 20, 0, Move.Base);
            }
            bool many = exec == null && chosen[0].Ways.Count > 1; Show("NadeWays", many); if (many) Text("WayText", (chosen[0].Ways.IndexOf(nadeWay) + 1) + " de " + chosen[0].Ways.Count); Show("NadeFloor", map != null && map.Low != null); Show("NadeWait", map == null); Text("NadeWait", charts.ContainsKey(nadeMap) ? "Não achei o radar no seu CS2. As granadas funcionam mesmo assim." : "Abrindo o radar");
        }
        static RadioButton NadeCard(string id, string name, string sub, List<Nades.Target> t, Radar.Pictures map, Action pick)
        {
            var r = new Radar { Mini = true, Map = map, Targets = t }; var g = new Grid { Height = 118 }; g.Children.Add(r); var words = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(12, 0, 8, 8), IsHitTestVisible = false }; foreach (var l in new[] { Line(name, 15, "Bone", true), Line(sub, 13, "S400") }) { l.TextWrapping = TextWrapping.NoWrap; l.TextTrimming = TextTrimming.CharacterEllipsis; words.Children.Add(l); } g.Children.Add(words);
            var c = new RadioButton { Style = Look("Tile"), GroupName = "nade", Content = g, Tag = id, IsChecked = id == nadePick }; AutomationProperties.SetName(c, name + ". " + sub); c.Checked += delegate { if (nadePick == id) return; nadePick = id; pick(); copied = false; Refresh(); }; c.MouseEnter += delegate { r.Play(); }; return c;
        }
        static void ShowCard() { foreach (RadioButton c in El<Panel>("NadeRows").Children) if ((string)c.Tag == nadePick) c.BringIntoView(); }
    }
}
