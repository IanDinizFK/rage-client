using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace Rage
{
    /// O que abre por cima da pagina: Atividade, exportar os dados e a confirmacao de um ajuste com aviso.
    static partial class App
    {
        static IInputElement before; static Action yes; static bool closing;
        static void WirePanels()
        {
            Click("ToAtiv", () => OpenSide("Log")); Click("ToExport", () => { ExportStage("ask"); OpenSide("Export"); }); Click("SideClose", CloseOver);
            Click("BestNo", CloseOver); Click("BestYes", ApplyBest); Click("AskNo", CloseOver); Click("AskYes", () => { var a = yes; CloseOver(); if (a != null) a(); });
            Click("ExportBuild", ExportBuild); Click("ExportBack", () => ExportStage("ask")); Click("ExportSave", ExportSave);
            Click("ExportShow", () => { try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + saved + "\""); } catch (Exception e) { Text("ExportError", e.Message); } });
            El<FrameworkElement>("Shade").MouseLeftButtonDown += delegate { CloseOver(); };
            w.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape && Seen("Over")) { CloseOver(); e.Handled = true; } };
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(El<Grid>("Over"), true);
        }
        static void OpenOver(string what)
        {
            closing = false; before = Keyboard.FocusedElement; Show("Ask", what == "Ask"); Show("Best", what == "Best"); Show("Side", what != "Ask" && what != "Best"); Show("Over", true);
            KeyboardNavigation.SetTabNavigation(El<Grid>("Shell"), KeyboardNavigationMode.None); Move.Play(El<FrameworkElement>("Shade"), UIElement.OpacityProperty, 0, 1, Move.Base, Move.Out);
        }
        static void OpenSide(string what)
        {
            OpenOver(what); Show("SideLog", what == "Log"); Show("SideExport", what == "Export"); var side = El<Border>("Side");
            if (what == "Log") { El<Button>("Copy").Content = "Copiar tudo"; Show("LogEmpty", El<TextBlock>("LogText").Text == ""); El<ScrollViewer>("Scroll").ScrollToEnd(); }
            var t = new TranslateTransform(); side.RenderTransform = t; Move.Play(t, TranslateTransform.XProperty, side.Width, 0, Move.Slow, Move.Panel);
            Ui(() => El<Control>(what == "Export" && Seen("ExportAsk") ? "Note" : "SideClose").Focus());
        }
        static void Ask(string title, string text, string yesText, Action go)
        {
            Text("AskTitle", title); Text("AskText", text); El<Button>("AskYes").Content = yesText; yes = go; OpenOver("Ask"); Move.Enter(El<FrameworkElement>("Ask"), 0, 24);
            Ui(() => El<Button>("AskNo").Focus()); // Enter sem ler nao confirma
        }
        static void CloseOver()
        {
            if (closing || !Seen("Over")) return; closing = true; yes = null; var side = El<Border>("Side"); KeyboardNavigation.SetTabNavigation(El<Grid>("Shell"), KeyboardNavigationMode.Continue);
            Action end = () => { if (!closing) return; closing = false; Show("Over", false); if (before != null) before.Focus(); before = null; };
            if (Seen("Side")) { var t = new TranslateTransform(Move.On ? side.Width : 0, 0); side.RenderTransform = t; Move.Play(t, TranslateTransform.XProperty, 0, side.Width, Move.Base, Move.Out); }
            else Move.Play(El<FrameworkElement>(Seen("Best") ? "Best" : "Ask"), UIElement.OpacityProperty, 1, 0, Move.Base, Move.Out);
            Move.Play(El<FrameworkElement>("Shade"), UIElement.OpacityProperty, 1, 0, Move.Base, Move.Out, 0, end);
        }

        // ------------------------------------------------------------ Exportar
        static string saved = "", content = ""; static int exportTurn; const string Lead = "É só isto que vai no arquivo. Leia antes de salvar.";
        /// ask: recado. build: lendo o PC. read: o jogador le tudo antes de salvar. saved: ja esta no disco.
        static void ExportStage(string s)
        {
            bool ask = s == "ask" || s == "build"; if (s == "ask") exportTurn++; Show("ExportAsk", ask); Show("ExportRead", !ask); Text("ExportError", "");
            Show("ExportEmpty", ask && history.Count == 0 && reports.All(r => r == null)); El<Control>("Note").IsEnabled = s == "ask"; var b = El<Button>("ExportBuild"); b.IsEnabled = s == "ask"; b.Content = s == "build" ? "Lendo o PC, uns 6 segundos" : "Montar o arquivo";
            Show("ExportSub", ask); Show("ExportShow", s == "saved"); El<Button>("ExportSave").Content = s == "saved" ? "Salvar outra cópia" : "Salvar o arquivo"; Text("ExportNote", s == "saved" ? "Salvo em " + saved : Lead);
        }
        static void ExportBuild()
        {
            if (busy || engine.Active) { Text("ExportError", "Espere o jogo ou a medição terminar. Agora os ajustes estão mudados."); return; }
            var o = Read(); o.Server = Game.Connect(El<TextBox>("Address").Text) ?? ""; // so para apagar o endereco do recado
            var i = new Export.Input { Version = Assembly.GetExecutingAssembly().GetName().Version.ToString(3), Options = o, History = history.ToList(), Each = reports[0], EachWindows = reports[1], Games = games.ToList(), Package = pack, Note = El<TextBox>("Note").Text };
            ExportStage("build"); int turn = ++exportTurn;
            Task.Run(() => { if (i.Package == null && !preview) try { i.Package = Deep.Load(); } catch { } return Export.Build(i); }).ContinueWith(t => Ui(() =>
            {
                if (turn != exportTurn) return; if (t.IsFaulted) { ExportStage("ask"); Text("ExportError", "Não deu para montar o arquivo: " + t.Exception.InnerException.Message); return; }
                ExportReady(t.Result);
            }));
        }
        static void ExportReady(string text) { content = text; El<TextBox>("ExportText").Text = text; El<TextBox>("ExportText").ScrollToHome(); ExportStage("read"); Move.Enter(El<FrameworkElement>("ExportRead"), 24, 0); El<Button>("ExportSave").Focus(); }
        static void ExportSave()
        {
            var d = new SaveFileDialog { FileName = Export.FileName(DateTime.Now), Filter = "Dados do teste (*.json)|*.json", DefaultExt = ".json", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Title = "Salvar os dados do teste" };
            if (d.ShowDialog(w) != true) return;
            try { File.WriteAllText(d.FileName, content, new UTF8Encoding(false)); saved = d.FileName; ExportStage("saved"); El<Button>("ExportShow").Focus(); } catch (Exception e) { Text("ExportError", "Não deu para salvar: " + e.Message); }
        }
    }
}
