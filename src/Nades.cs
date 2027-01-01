using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Rage
{
    /// Arquivos de dentro do CS2 instalado. So le.
    public static class Vpk
    {
        static FileStream Open(string f) { return new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }
        /// Os arquivos pedidos, pelo nome completo ("resource/overviews/de_nuke.txt").
        public static Dictionary<string, byte[]> Read(string dir, Func<string, bool> want)
        {
            var got = new Dictionary<string, byte[]>(); if (!File.Exists(dir)) return got; byte[] b; long head;
            using (var s = Open(dir)) { var r = new BinaryReader(s); if (r.ReadUInt32() != 0x55aa1234) return got; uint v = r.ReadUInt32(); int tree = r.ReadInt32(); if (tree < 0 || tree > 200000000) return got; head = v == 2 ? 28 : 12; s.Position = head; b = r.ReadBytes(tree); head += tree; }
            int p = 0; Func<string> text = () => { int e = Array.IndexOf(b, (byte)0, p); var x = Encoding.UTF8.GetString(b, p, e - p); p = e + 1; return x; };
            for (string ext; (ext = text()) != "";) for (string f; (f = text()) != "";) for (string n; (n = text()) != "";)
            {
                int pre = BitConverter.ToUInt16(b, p + 4), pak = BitConverter.ToUInt16(b, p + 6), len = BitConverter.ToInt32(b, p + 12); long at = BitConverter.ToUInt32(b, p + 8); int data = p + 18; p = data + pre; string name = f + "/" + n + "." + ext; if (len < 0 || len > 20000000 || !want(name)) continue;
                try
                {
                    var all = new byte[pre + len]; Buffer.BlockCopy(b, data, all, 0, pre); if (len > 0) using (var s = Open(pak == 0x7fff ? dir : dir.Replace("_dir.vpk", "_" + pak.ToString("000") + ".vpk"))) { s.Position = at + (pak == 0x7fff ? head : 0); for (int i = pre, k; i < all.Length && (k = s.Read(all, i, all.Length - i)) > 0;) i += k; } got[name] = all;
                }
                catch (IOException) { }
            }
            return got;
        }
    }

    /// Radar de um mapa: a imagem do jogo e onde cada ponto do mundo cai nela (0 a 1024).
    public class Chart
    {
        public double X, Y, Scale = 1, Split = double.NegativeInfinity; public byte[] Top, Low; // BGRA 1024 x 1024. Low: andar de baixo, para quem esta abaixo de Split
        public double[] At(double[] p) { return new[] { (p[0] - X) / Scale, (Y - p[1]) / Scale }; }
        public bool Under(double[] p) { return Low != null && p[2] < Split; }
        public static Chart Load(string pak, string map)
        {
            string pic = "panorama/images/overheadmaps/" + map, txt = "resource/overviews/" + map + ".txt"; var f = Vpk.Read(pak, n => n == txt || n == pic + "_radar_psd.vtex_c" || n == pic + "_lower_radar_psd.vtex_c"); byte[] t, a, b; if (!f.TryGetValue(txt, out t) || !f.TryGetValue(pic + "_radar_psd.vtex_c", out a)) return null;
            f.TryGetValue(pic + "_lower_radar_psd.vtex_c", out b); var c = Words(Encoding.UTF8.GetString(t)); if (c == null) return null; c.Top = Pixels(a); c.Low = b == null || double.IsInfinity(c.Split) ? null : Pixels(b); return c.Top == null ? null : c;
        }
        public static Chart Words(string t)
        {
            Func<string, string, double> num = (s, k) => { var m = Regex.Match(s, "\"?" + k + "\"?\\s+\"(-?[0-9.]+)\""); return m.Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : double.NaN; };
            var c = new Chart { X = num(t, "pos_x"), Y = num(t, "pos_y"), Scale = num(t, "scale") }; if (double.IsNaN(c.X) || double.IsNaN(c.Y) || !(c.Scale > 0)) return null; var low = Regex.Match(t, "\"lower\"[^{]*\\{([^}]*)\\}"); if (low.Success) { double z = num(low.Groups[1].Value, "AltitudeMax"); if (!double.IsNaN(z)) c.Split = z; } return c;
        }
        /// Textura do jogo: BGRA comprimido em LZ4. Outro formato devolve nulo, e a tela fica sem a imagem.
        public static byte[] Pixels(byte[] r)
        {
            try
            {
                int file = BitConverter.ToInt32(r, 0), block = BitConverter.ToInt32(r, 8) + 8, n = BitConverter.ToInt32(r, 12), d = -1; for (int i = 0; i < n; i++) { int p = block + i * 12; if (Encoding.ASCII.GetString(r, p, 4) == "DATA") d = p + 4 + BitConverter.ToInt32(r, p + 4); }
                if (d < 0 || BitConverter.ToUInt16(r, d + 20) != 1024 || BitConverter.ToUInt16(r, d + 22) != 1024 || r[d + 26] != 28) return null; const int size = 1024 * 1024 * 4; var o = new byte[size]; if (r.Length - file == size) { Buffer.BlockCopy(r, file, o, 0, size); return o; } return Lz4(r, file, r.Length, o) == size ? o : null;
            }
            catch (ArgumentException) { return null; } catch (IndexOutOfRangeException) { return null; }
        }
        public static int Lz4(byte[] s, int i, int end, byte[] o)
        {
            int at = 0; while (i < end)
            {
                int token = s[i++], n = token >> 4; if (n == 15) for (int b = 255; b == 255;) n += b = s[i++]; Buffer.BlockCopy(s, i, o, at, n); i += n; at += n; if (i >= end) break;
                int back = s[i] | s[i + 1] << 8; i += 2; n = token & 15; if (n == 15) for (int b = 255; b == 255;) n += b = s[i++]; n += 4; if (back == 0 || back > at || at + n > o.Length) throw new ArgumentException("lz4"); for (; n > 0; n--, at++) o[at] = o[at - back];
            }
            return at;
        }
    }

    /// Biblioteca de granadas. nades.json traz as da comunidade (licenca MIT). As da Valve sao lidas do CS2 instalado.
    public static class Nades
    {
        public class Nade { public string Id, Type, Name, From = "", How = "", Stand = "", Aim = ""; public bool Jump, Valve; public List<string> Tags = new List<string>(); public double[] Pos, Look, AimAt, To; }
        public class Exec { public string Map, Name, Text; public List<string> Ids = new List<string>(); }
        public class Book { public string Credit = ""; public Dictionary<string, string> Official = new Dictionary<string, string>(); public List<Exec> Execs = new List<Exec>(); public Dictionary<string, List<Nade>> Maps = new Dictionary<string, List<Nade>>(); }
        /// Um alvo: granadas do mesmo tipo que caem no mesmo lugar. Ways: de onde da para jogar.
        public class Target { public string Type, Name; public List<Nade> Ways = new List<Nade>(); public double[] To { get { return Ways[0].To; } } }
        public static readonly string[] Types = { "smoke", "flash", "molotov", "he" }; public const string File_ = "rage_treino", After = "rage_granadas";
        static readonly CultureInfo C = CultureInfo.InvariantCulture;

        public static Book Load() { using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("nades.json"))) return Parse(r.ReadToEnd()); }
        public static Book Parse(string json)
        {
            var b = new JavaScriptSerializer { MaxJsonLength = 20000000 }.Deserialize<Book>(json);
            foreach (var m in b.Maps) { if (!Train.Official(m.Key)) throw new Exception("mapa inválido: " + m.Key); foreach (var n in m.Value) if (!Good(n)) throw new Exception("granada inválida: " + m.Key + " " + n.Id); if (m.Value.Select(n => n.Id).Distinct().Count() != m.Value.Count) throw new Exception("granada repetida em " + m.Key); }
            foreach (var e in b.Execs) if (string.IsNullOrEmpty(e.Name) || e.Ids.Count < 2 || !b.Maps.ContainsKey(e.Map) || e.Ids.Any(i => b.Maps[e.Map].All(n => n.Id != i))) throw new Exception("exec inválido: " + e.Name); return b;
        }
        static bool Point(double[] p, int n) { return p != null && p.Length == n && p.All(x => !double.IsNaN(x) && Math.Abs(x) < 40000); }
        public static bool Good(Nade n) { return Regex.IsMatch(n.Id ?? "", @"^[0-9a-f]{8}\z") && Types.Contains(n.Type) && !string.IsNullOrEmpty(n.Name) && Point(n.Pos, 3) && Point(n.Look, 2) && Point(n.AimAt, 3) && Point(n.To, 3); }

        public static List<Target> Group(IEnumerable<Nade> all)
        {
            var l = new List<Target>(); foreach (var n in all) { var t = l.FirstOrDefault(x => x.Type == n.Type && Math.Abs(x.To[2] - n.To[2]) < 220 && Math.Sqrt(Math.Pow(x.To[0] - n.To[0], 2) + Math.Pow(x.To[1] - n.To[1], 2)) < 150); if (t == null) l.Add(t = new Target { Type = n.Type, Name = n.Name }); t.Ways.Add(n); } return l;
        }

        // ------------------------------------------------------------ Guias da Valve (KV3 em texto)
        public static List<Nade> Official(string pak, string map, Dictionary<string, string> names)
        {
            var f = Vpk.Read(pak, n => n == "annotations/official/" + map + "/" + map + ".txt"); return f.Count == 0 ? new List<Nade>() : Guide(Encoding.UTF8.GetString(f.Values.First()), names);
        }
        public static List<Nade> Guide(string text, Dictionary<string, string> names)
        {
            var l = new List<Nade>(); Dictionary<string, object> root; try { int p = 0; text = Regex.Replace(text, @"^\s*<!--.*?-->", "", RegexOptions.Singleline); root = Kv(text, ref p) as Dictionary<string, object>; } catch (Exception) { return l; } if (root == null) return l;
            var nodes = root.Where(k => k.Key.StartsWith("MapAnnotationNode")).Select(k => k.Value).OfType<Dictionary<string, object>>().Where(n => S(n, "Type") == "grenade").ToList();
            foreach (var m in nodes.Where(n => S(n, "SubType") == "main"))
            {
                var kids = nodes.Where(n => S(n, "MasterNodeId") == S(m, "Id")).ToList(); var aim = kids.FirstOrDefault(n => S(n, "SubType") == "aim_target"); var to = kids.FirstOrDefault(n => S(n, "SubType") == "destination"); if (aim == null || to == null) continue; var look = D(aim, "Angles");
                string title = m.ContainsKey("Title") && m["Title"] is Dictionary<string, object> ? S((Dictionary<string, object>)m["Title"], "Text").Trim() : "", name, id = S(m, "Id"), type = S(m, "GrenadeType"); if (!names.TryGetValue(title, out name)) name = title == "" || title[0] == '#' ? "Sem nome" : title;
                var n_ = new Nade { Id = id.Length < 8 ? "" : id.Substring(0, 8), Type = type == "incendiary" ? "molotov" : type, Name = name, Jump = S(m, "JumpThrow") == "True", How = S(m, "JumpThrow") == "True" ? "Jumpthrow" : "Parado", Valve = true, Pos = D(m, "Position"), Look = look == null ? null : look.Take(2).ToArray(), AimAt = D(aim, "Position"), To = D(to, "Position") }; if (Good(n_) && l.All(x => x.Id != n_.Id)) l.Add(n_);
            }
            return l;
        }
        static string S(Dictionary<string, object> o, string k) { object v; return o.TryGetValue(k, out v) ? Convert.ToString(v, C) : ""; }
        static double[] D(Dictionary<string, object> o, string k) { object v; var l = o.TryGetValue(k, out v) ? v as List<object> : null; return l == null || l.Any(x => !(x is double)) ? null : l.Cast<double>().ToArray(); }
        static void Skip(string t, ref int p) { while (p < t.Length && (char.IsWhiteSpace(t[p]) || t[p] == ',')) p++; }
        static object Kv(string t, ref int p)
        {
            Skip(t, ref p); char c = t[p];
            if (c == '{') { p++; var o = new Dictionary<string, object>(); for (; ; ) { Skip(t, ref p); if (t[p] == '}') { p++; return o; } string k; if (t[p] == '"') k = Quote(t, ref p); else { int s = p; while (t[p] == '_' || t[p] == '.' || char.IsLetterOrDigit(t[p])) p++; if (p == s) throw new FormatException(); k = t.Substring(s, p - s); } Skip(t, ref p); if (t[p++] != '=') throw new FormatException(); o[k] = Kv(t, ref p); } }
            if (c == '[') { p++; var l = new List<object>(); for (; ; ) { Skip(t, ref p); if (t[p] == ']') { p++; return l; } l.Add(Kv(t, ref p)); } }
            if (c == '"') return Quote(t, ref p); int a = p; while (p < t.Length && !char.IsWhiteSpace(t[p]) && ",]}".IndexOf(t[p]) < 0) p++; string w = t.Substring(a, p - a); if (w == "") throw new FormatException(); double d; return w == "true" ? true : w == "false" ? (object)false : double.TryParse(w, NumberStyles.Float, C, out d) ? (object)d : w;
        }
        static string Quote(string t, ref int p)
        {
            if (string.CompareOrdinal(t, p, "\"\"\"", 0, 3) == 0) { int e = t.IndexOf("\"\"\"", p + 3, StringComparison.Ordinal); var x = t.Substring(p + 3, e - p - 3).Trim(); p = e + 3; return x; }
            var s = new StringBuilder(); for (p++; t[p] != '"'; p++) { if (t[p] == '\\') { p++; s.Append(t[p] == 'n' ? '\n' : t[p]); } else s.Append(t[p]); } p++; return s.ToString();
        }

        // ------------------------------------------------------------ Para dentro do jogo
        public static string GuidePath(string map) { if (!Train.Official(map)) throw new ArgumentException("mapa inválido"); return @"..\annotations\local\" + map + @"\" + File_ + ".txt"; }
        public static bool OurGuide(string name) { return Regex.IsMatch(name ?? "", @"^\.\.\\annotations\\local\\(de|cs)_[a-z0-9_]{2,30}\\" + File_ + @"\.txt\z"); }
        static string F(double v) { return v.ToString("0.0#####", C); }
        static string V(params double[] v) { return "[ " + string.Join(", ", v.Select(F)) + " ]"; }
        static string Q(string s) { return "\"" + (s ?? "").Replace("\\", "/").Replace("\"", "'").Replace("\r", "").Replace("\n", "\\n") + "\""; }
        /// Guia no formato do proprio CS2: onde pisar, onde mirar e onde cai.
        public static string Write(string map, IEnumerable<Nade> all)
        {
            var b = new StringBuilder("<!-- kv3 encoding:text:version{e21c7f3c-8a33-41c5-9977-a76d3a32aa0d} format:generic:version{7412167c-06e9-4698-aff2-e63eb59037e7} -->\n{\n\tMapName = " + Q(map) + "\n\tScreenText = \n\t{\n\t}\n"); int i = 0;
            Action<string, string, string, double[], double[], string, string, double[], double, string> node = (id, sub, master, pos, ang, title, desc, off, fade, more) =>
                b.Append("\tMapAnnotationNode" + i++ + " = \n\t{\n\t\tEnabled = true\n\t\tType = \"grenade\"\n\t\tId = " + Q(id) + "\n\t\tSubType = " + Q(sub) + "\n\t\tPosition = " + V(pos) + "\n\t\tAngles = " + V(ang) + "\n\t\tVisiblePfx = true\n" + (sub == "main" ? "\t\tColor = [ 255, 239, 111 ]\n" : "") + "\t\tTextPositionOffset = " + V(off) + "\n\t\tTextFacePlayer = " + (sub == "main" ? "true" : "false") + "\n\t\tTextHorizontalAlign = \"center\"\n\t\tRevealOnSuccess = false\n"
                    + "\t\tTitle = \n\t\t{\n\t\t\tText = " + Q(title) + "\n\t\t\tFontSize = 125\n\t\t\tFadeInDist = " + F(fade) + "\n\t\t\tFadeOutDist = " + (sub == "main" ? "40.0" : "-1.0") + "\n\t\t\tShowBackground = true\n\t\t}\n\t\tDesc = \n\t\t{\n\t\t\tText = " + Q(desc) + "\n\t\t\tFontSize = 75\n\t\t\tFadeInDist = " + F(Math.Min(fade, 300)) + "\n\t\t\tFadeOutDist = " + (sub == "main" ? "40.0" : "-1.0") + "\n\t\t\tShowBackground = true\n\t\t}\n" + (master == "" ? "" : "\t\tMasterNodeId = " + Q(master) + "\n") + more + "\t}\n");
            foreach (var n in all)
            {
                Func<int, string> id = k => n.Id + "-0000-4000-8000-00000000000" + k; string m = id(1); double pitch = n.Look[0], yaw = n.Look[1]; string how = n.How + (n.Aim == "" ? "" : "\n" + n.Aim);
                node(m, "main", "", n.Pos, new[] { 0, yaw, 0 }, n.Name, n.Stand, new double[] { 0, 0, 70 }, 600, "\t\tStreakLimitGuidesOn = 2\n\t\tStreakLimitGuidesOff = 2\n\t\tJumpThrow = " + (n.Jump ? "true" : "false") + "\n\t\tGrenadeType = " + Q(n.Type) + "\n");
                node(id(2), "aim_target", m, n.AimAt, new[] { pitch, yaw, 0 }, n.Name, how, new double[] { 0, 0, 30 }, 50, ""); node(id(3), "destination", m, n.To, new[] { pitch, yaw, 0 }, "", "", new double[] { 0, 0, 0 }, 50, "\t\tDistanceThreshold = 80.0\n");
            }
            return b.Append("}\n").ToString();
        }
        /// Leva o jogador ao lugar, ja olhando para a mira e com a granada na mao.
        public static string Go(Nade n) { string g = n.Type == "smoke" ? "smokegrenade" : n.Type == "flash" ? "flashbang" : n.Type == "he" ? "hegrenade" : "molotov", slot = n.Type == "smoke" ? "slot8" : n.Type == "flash" ? "slot7" : n.Type == "he" ? "slot6" : "slot10"; return "setpos_exact " + string.Join(" ", n.Pos.Select(F)) + "; setang_exact " + F(n.Look[0]) + " " + F(n.Look[1]) + " 0; noclip 0; give weapon_" + g + "; " + slot; }
        /// Roda aos poucos enquanto o mapa carrega: o guia so entra com o mapa pronto.
        public static string Later(Nade first) { return "sleep 4000\nannotation_load " + File_ + "\nsleep 3000\nannotation_load " + File_ + "\n" + Go(first).Replace("; ", "\n") + "\n"; }
    }
}
