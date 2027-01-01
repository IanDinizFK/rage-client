using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Rage
{
    /// O melhor para este PC: o aviso em Jogar e Otimizacoes, a lista antes de aplicar, o resumo do que esta ligado e o que fica em Avancado.
    /// O que ligar e desligar e decidido em Engine.Best e Engine.Plan.
    static partial class App
    {
        // ------------------------------------------------------------ Avancado
        static readonly HashSet<string> more = new HashSet<string>(); // paginas com as opcoes avancadas abertas. Cada abertura do app comeca simples
        static bool nvidia = true; static Panel simpleBox, advancedBox; // onde ficam os botoes de Otimizacoes
        static void More(string p)
        {
            bool open = !more.Contains(p); if (open) more.Add(p); else more.Remove(p);
            if (p == "Medir" && !open) { if (Is("Full")) Pick("Quick"); if (Is("Win")) Pick("Each"); } // a escolhida nao pode sumir
            if (p == "Otim" && page == "Pacote") { Nav("Otim"); return; }
            Refresh(); if (p == "Otim") { OtimPane(); Move.Enter(El<FrameworkElement>(open ? "PaneGame" : "PaneSimple"), 0, 16); } if (p == "Jogar" && open) Move.Enter(El<FrameworkElement>("Image"), 0, 16);
        }
        static void OtimPane()
        {
            bool all = more.Contains("Otim"); Show("PaneSimple", page == "Otim" && !all); Show("PaneGame", page == "Otim" && all); Show("PanePack", page == "Pacote");
            Show("Tabs", all || pack != null); El<Button>("MoreOtim").Content = all ? "Fechar avançado" : "Avançado"; Show("Shaders", all); Show("Point", all);
            var tools = El<StackPanel>("Tools"); if (simpleBox == null) simpleBox = (Panel)tools.Parent; var home = all ? advancedBox : simpleBox;
            if (tools.Parent != home || El<TextBlock>("ToolHint").Text == "") Text("ToolHint", all ? "Limpe os shaders depois de atualizar o driver. A primeira partida pode engasgar." : "Só precisa se algo ficou ligado depois de fechar o jogo.");
            if (tools.Parent != home) { ((Panel)tools.Parent).Children.Remove(tools); home.Children.Add(tools); }
        }

        // ------------------------------------------------------------ O melhor
        static List<Engine.Choice> PlanNow() { return Engine.Plan(Read(), reports[0], reports[1]); }
        static string Called(string id) { return id == "Screen" ? "Tela cheia" : Modules.First(m => m[0] == id)[1]; }
        /// "Liga 1 e desliga 4."
        static string Brief(List<Engine.Choice> plan)
        {
            var c = plan.Where(x => x.Changes).ToList(); var l = new List<string>(); Action<string, int> add = (verb, n) => { if (n > 0) l.Add(verb + " " + n); };
            add("liga", c.Count(x => x.On && !x.Tuned)); add("ajusta", c.Count(x => x.Tuned)); add("desliga", c.Count(x => !x.On)); if (l.Count == 0) return "";
            string s = l.Count == 1 ? l[0] : string.Join(", ", l.Take(l.Count - 1)) + " e " + l.Last(); return char.ToUpper(s[0]) + s.Substring(1) + ".";
        }
        static string Day(string when) { DateTime d; return DateTime.TryParse(when, out d) ? d.ToString("d 'de' MMMM", Br) : ""; }
        static void ToTest() { Pick("Each"); Nav("Medir"); }

        /// Responde "o app ja esta com o melhor para mim?" e leva ao proximo passo.
        static void BestCard(string box)
        {
            var plan = PlanNow(); string next = Engine.Next(reports[0], plan), stage = Deep.Stage(pack, Deep.Boot()); if (stage == "reiniciar" || stage == "medir") next = stage;
            bool hide = trying != null || runs != null || packRun != null || box == "BestJogar" && more.Contains("Jogar"); Show(box, !hide);
            if (hide || !Changed(box, next + busy + Brief(plan) + (reports[0] == null ? "" : reports[0].When + reports[0].Items.Count))) return;
            string icon = "warn", tint = "Ember", title, text, go = ""; Action a = ToTest;
            if (next == "reiniciar") { title = "Falta reiniciar o PC"; text = "Os ajustes fixos no Windows entram quando ele reiniciar."; go = "Abrir"; a = () => Nav("Pacote"); }
            else if (next == "medir") { title = "Falta medir os ajustes do Windows"; text = "O PC já reiniciou. A medição mostra se valeram."; go = "Abrir"; a = () => Nav("Pacote"); }
            else if (next == "usar") { title = "O resultado do teste não está valendo"; text = Brief(plan) + " Você vê a lista antes."; go = "Ver e usar"; a = UseBest; }
            else if (next == "terminar") { title = "O teste parou no meio, " + reports[0].Items.Count + " de " + reports[0].Of; text = "O que foi medido já está valendo. Para o resto, teste de novo."; go = "Fazer o teste"; }
            else if (next == "testar") { icon = "then"; tint = "Bone"; title = "Descubra o melhor para este PC"; text = "Um teste só, uns 40 minutos sem usar o PC. Até lá, jogue com o que já está ligado."; go = "Fazer o teste"; }
            else { icon = "ok"; tint = "Gain"; title = "Usando o melhor para este PC"; text = "Pelo teste de " + Day(reports[0].When) + (box == "BestJogar" ? "." : ". Se trocar uma peça ou o driver, teste de novo."); }
            var g = new Grid(); foreach (var x in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = x });
            var i = Icon(icon, tint, icon == "ok" ? "Certo" : icon == "warn" ? "Falta um passo" : "Próximo passo"); i.Margin = new Thickness(0, 0, 14, 0); g.Children.Add(i);
            var s = At(new StackPanel { VerticalAlignment = VerticalAlignment.Center }, 1); s.Children.Add(Line(title, 15, "Bone", true)); var t = Line(text, 13, "S400"); t.Margin = new Thickness(0, 3, 0, 0); s.Children.Add(t); g.Children.Add(s);
            if (go != "") { var b = At(new Button { Content = go, IsEnabled = !busy, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) }, 2); AutomationProperties.SetHelpText(b, title); b.Click += delegate { a(); }; g.Children.Add(b); }
            El<StackPanel>(box).Children.Add(new Border { Background = Br_("S850"), CornerRadius = new CornerRadius(10), Padding = new Thickness(18, 12, 14, 13), Margin = new Thickness(0, 0, 0, 18), Child = g });
        }

        /// Mostra o que vai ligar e desligar. So muda depois do sim.
        static void UseBest()
        {
            var plan = PlanNow(); if (busy || !plan.Any(c => c.Changes)) return; var box = El<StackPanel>("BestRows"); box.Children.Clear();
            Action<string, bool, IEnumerable<Engine.Choice>> group = (title, on, items) =>
            {
                var l = items.ToList(); if (l.Count == 0) return; box.Children.Add(new TextBlock { Text = title, Style = Look("H2"), Margin = new Thickness(0, 14, 0, 0) });
                foreach (var c in l) box.Children.Add(Row(new[] { -28.0, 1.5, 1 }, 36, Icon(on ? "ok" : "skip", on ? "Gain" : "S400"), Line(Called(c.Id), 14, "Bone", true), Cell(Why(c.V), "S400", 14, false, true)));
            };
            group("Vai ligar", true, plan.Where(c => c.On && !c.Was)); group("Continua ligada, de um jeito melhor", true, plan.Where(c => c.Tuned)); group("Vai desligar", false, plan.Where(c => !c.On && c.Was));
            var same = Modules.Where(m => On(m[0]) && !plan.Any(c => c.Id == m[0] && c.Changes)).Select(m => m[1]).ToList();
            if (same.Count > 0) { var t = Line((same.Count == 1 ? "Continua ligada: " : "Continuam ligadas: ") + string.Join(", ", same) + ".", 13, "S400"); t.LineHeight = 19; t.Margin = new Thickness(0, 12, 0, 0); box.Children.Add(t); }
            Text("BestLead", "Fica ligado só o que ajudou no teste." + (reports.Any(Engine.Half) ? " Ele parou no meio: o que não foi medido continua igual." : ""));
            Text("BestFoot", "Vale a partir da próxima partida. Para mudar depois: Otimizações, Avançado." + StretchNote()); OpenOver("Best"); Move.Enter(El<FrameworkElement>("Best"), 0, 24);
            Ui(() => El<Button>("BestNo").Focus()); // Enter sem ler nao confirma
        }
        /// A tela esticada muda a imagem: o app conta, e quem escolhe e o jogador.
        static string StretchNote()
        {
            var v = reports[1] == null || Is("TelaEsticada") ? null : reports[1].Items.FirstOrDefault(i => i.Id == "Stretch" && i.Result == "ajuda");
            return v == null ? "" : " 4:3 esticada também ajudou, " + Signed(v.Avg) + ". Como muda a imagem, a escolha é sua, em Jogar, Imagem.";
        }
        static void ApplyBest()
        {
            CloseOver(); if (busy) return; var o = Engine.Best(Read(), reports[0], reports[1]);
            foreach (var m in Modules) El<CheckBox>(m[0]).IsChecked = (bool)typeof(Options).GetField(m[0]).GetValue(o);
            if (o.Power) { cap = o.Cap; flat = o.Flat; } if (o.Affinity) { soft = o.Soft; threads = o.Threads; } Pick(Screens.First(x => x[1] == o.Screen)[0]); Save(); Refresh(); if (!preview) Peek(); Ui(() => El<Button>("Go").Focus());
        }

        // ------------------------------------------------------------ Resultado em palavras
        static string Why(Engine.Verdict v)
        {
            if (v == null) return "Ainda não testada"; if (v.Result == "igual") return "Sem diferença"; if (v.Result == "misto") return "Ajudou e piorou";
            var r = reports.First(x => x != null && x.Items.Contains(v)); bool avg = Math.Abs(v.Avg) > r.Margin; return (v.Result == "ajuda" ? "Ajudou, " : "Piorou, ") + (avg ? Signed(v.Avg) + " de FPS" : Signed(v.Low) + " no 1% pior");
        }
        static StackPanel Badge(string result, string text)
        {
            string color = result == "ajuda" ? "Gain" : result == "piora" ? "Blood" : result == "misto" ? "Ember" : "S400";
            var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; var i = Icon(result == "ajuda" ? "ok" : result == "piora" ? "fail" : result == "misto" ? "warn" : "skip", color); i.Margin = new Thickness(0, 0, 7, 0); r.Children.Add(i);
            r.Children.Add(Line(text, 14, result == "igual" || result == "" ? "S400" : "Bone", true)); return r;
        }

        // ------------------------------------------------------------ Resumo de Otimizacoes
        static void OnView()
        {
            BestCard("BestOtim"); var plan = PlanNow(); bool faceit = Is("Faceit"); var on = Modules.Where(m => On(m[0])).ToList();
            Text("OffLine", on.Count == Modules.Length ? "" : "Não entram: " + string.Join(", ", Modules.Where(m => !On(m[0])).Select(m => m[1])) + ".");
            if (!Changed("OnRows", string.Join(",", on.Select(m => m[0])) + faceit + nvidia + string.Join(",", reports.Select(r => r == null ? "" : r.When)))) return;
            var box = El<StackPanel>("OnRows"); var wide = new[] { 1.5, 2.4, 1.2 }; if (on.Count == 0) { box.Children.Add(Line("Nenhuma otimização ligada.", 15, "Bone", true)); return; }
            box.Children.Add(Row(wide, 30, Cell("Entram com o jogo", "S400", 13), null, Cell("No teste deste PC", "S400", 13, false, true)));
            foreach (var m in on)
            {
                var c = plan.FirstOrDefault(x => x.Id == m[0]); bool never = m[0] == "Windows", off = faceit && m[0] == "Affinity", card = m[0] == "Nvidia" && !nvidia; // Windows: nenhum teste mede
                var about = Line(m[2], 13, "S400"); about.Margin = new Thickness(0, 5, 12, 5);
                box.Children.Add(Row(wide, 46, Line(m[1], 14, "Bone", true), about, off ? Badge("", "Fica fora na FACEIT") : card ? Badge("", "Sem placa NVIDIA") : Badge(c == null ? "" : c.V.Result, never ? "O teste não mede" : Why(c == null ? null : c.V))));
            }
        }
    }
}
