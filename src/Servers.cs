using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Rage
{
    /// Servidores da comunidade ao vivo. A Steam diz quais existem em cada IP conhecido, e cada servidor diz o mapa e quantos jogam.
    /// E a mesma pergunta que a lista de servidores da Steam faz. Vai so a pergunta: nada do PC nem do jogador.
    public static class Servers
    {
        /// Uma rede. Words: o que o nome do servidor precisa ter. Look: o desenho e a cor (fps ou skins). Perk: o forte dela, em poucas palavras. Kind: a parte do nome que diz o modo. Known: enderecos conferidos, que valem mesmo sem a Steam.
        public class Network { public string Id, Tab, Name, Kind, Note, Look, Perk; public List<string> Words = new List<string>(), Known = new List<string>(); }
        public class Live { public string Address, Net, Host, Map; public int People, Max, Ping; public bool Locked; public bool Full { get { return People >= Max; } } }
        /// O que a busca achou, guardado para a proxima vez.
        public class Memory { public string At = ""; public List<string> Found = new List<string>(); }

        public static bool Valid(string address)
        {
            var m = Regex.Match(address ?? "", @"^(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3}):(\d{1,5})\z"); if (!m.Success) return false;
            for (int i = 1; i < 5; i++) if (int.Parse(m.Groups[i].Value) > 255) return false; int port = int.Parse(m.Groups[5].Value); return port > 0 && port < 65536;
        }
        public static bool Valid(Network n)
        {
            if (string.IsNullOrEmpty(n.Id) || string.IsNullOrEmpty(n.Name) || n.Tab != "dm" && n.Tab != "retake" || n.Look != "fps" && n.Look != "skins" || string.IsNullOrEmpty(n.Perk) || n.Words.Count == 0 || n.Words.Any(string.IsNullOrEmpty) || n.Known.Count == 0 || !n.Known.All(Valid)) return false;
            try { return new Regex(n.Kind).GetGroupNumbers().Length == 2; } catch (ArgumentException) { return false; }
        }
        static string Ip(string address) { return address.Substring(0, address.IndexOf(':')); }
        public static Network Of(string host, IEnumerable<Network> all) { return all.FirstOrDefault(n => n.Words.All(x => (host ?? "").IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0)); }

        // ------------------------------------------------------------ Texto
        /// "de_dust2" vira "Dust II" se for mapa conhecido, senao "Dust2".
        public static string MapName(string map, IEnumerable<Train.Place> places)
        {
            var p = places.FirstOrDefault(x => x.Id == map); if (p != null) return p.Name;
            string s = Regex.Replace(map ?? "", "^(de|cs|aim|am|awp)_", "").Replace('_', ' ').Trim(); return s == "" ? "Mapa desconhecido" : char.ToUpper(s[0]) + s.Substring(1);
        }
        /// O modo, tirado do nome: "★ FIREGAMES ★ RETAKE RIFLE ★" vira "Retake rifle". O nome do mapa sai, porque ja esta no card.
        public static string KindName(Live l, Network n)
        {
            var m = Regex.Match(l.Host, n.Kind, RegexOptions.IgnoreCase); if (!m.Success) return n.Name;
            string map = Regex.Replace(l.Map, "^[a-z]+_", ""); var words = m.Groups[1].Value.ToLower().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Where(x => x != map).Select(x => x == "dm" || x == "ffa" || x == "awp" ? x.ToUpper() : x).ToList();
            if (words.Count == 0) return n.Name; string s = string.Join(" ", words); return char.ToUpper(s[0]) + s.Substring(1);
        }
        /// Primeiro onde da para entrar e tem gente, depois os vazios, por fim os cheios e os com senha.
        public static List<Live> Order(IEnumerable<Live> all) { return all.OrderBy(l => l.Full || l.Locked ? 2 : l.People == 0 ? 1 : 0).ThenByDescending(l => l.People).ThenBy(l => l.Ping).ThenBy(l => l.Address, StringComparer.Ordinal).ToList(); }

        /// O que ja vem escolhido: com gente e duas vagas ou mais, porque a ultima some em segundos. Vazio: nao da para entrar em nenhum.
        public static string Best(IEnumerable<Live> all) { var l = Order(all).Where(x => !x.Full && !x.Locked).ToList(); var b = l.FirstOrDefault(x => x.People > 0 && x.Max - x.People > 1) ?? l.FirstOrDefault(); return b == null ? "" : b.Address; }

        // ------------------------------------------------------------ Pergunta ao servidor (A2S_INFO)
        static readonly byte[] Ask_ = new byte[] { 255, 255, 255, 255, 0x54 }.Concat(Encoding.ASCII.GetBytes("Source Engine Query\0")).ToArray();
        /// Resposta de um servidor de CS2. Nulo: outra coisa, ou cortada.
        public static Live Read(byte[] b)
        {
            try
            {
                if (b.Length < 6 || BitConverter.ToInt32(b, 0) != -1 || b[4] != 0x49) return null; int p = 6;
                Func<string> text = () => { int e = Array.IndexOf(b, (byte)0, p); var x = Encoding.UTF8.GetString(b, p, e - p); p = e + 1; return x; };
                string host = Regex.Replace(text(), @"[\p{C}]", ""), map = text(); text(); text(); if (BitConverter.ToUInt16(b, p) != 730) return null;
                int people = b[p + 2], max = b[p + 3], bots = b[p + 4]; bool locked = b[p + 7] != 0; if (max == 0 || host == "") return null;
                return new Live { Host = host.Length > 120 ? host.Substring(0, 120) : host, Map = Regex.IsMatch(map, @"^[a-z0-9_]{1,60}\z") ? map : "", People = Math.Max(0, people - bots), Max = max, Locked = locked };
            }
            catch (ArgumentException) { return null; } catch (IndexOutOfRangeException) { return null; }
        }
        class Wait { public int Tries; public long At; public IPEndPoint To; }
        /// Pergunta a todos por uma porta so, poucos por vez: muitas de uma vez so se perdem no caminho. Quem nao responde em tres tentativas fica de fora.
        public static List<Live> Query(IEnumerable<string> addresses, int together = 10, int wait = 700)
        {
            var got = new List<Live>(); var next = new Queue<Wait>(addresses.Where(Valid).Distinct().Select(a => new Wait { To = new IPEndPoint(IPAddress.Parse(Ip(a)), int.Parse(a.Substring(a.IndexOf(':') + 1))) })); var asked = new Dictionary<string, Wait>(); var clock = Stopwatch.StartNew();
            using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
            {
                s.Bind(new IPEndPoint(IPAddress.Any, 0)); s.IOControl(-1744830452, new byte[4], null); // um servidor fechado nao derruba a consulta aos outros
                var buffer = new byte[4096];
                while (next.Count > 0 || asked.Count > 0)
                {
                    while (next.Count > 0 && asked.Count < together) { var x = next.Dequeue(); x.Tries++; x.At = clock.ElapsedMilliseconds; asked[x.To.ToString()] = x; try { s.SendTo(Ask_, x.To); } catch (SocketException) { x.Tries = 3; } }
                    if (s.Poll(20000, SelectMode.SelectRead))
                    {
                        EndPoint from = new IPEndPoint(IPAddress.Any, 0); int n; try { n = s.ReceiveFrom(buffer, ref from); } catch (SocketException) { continue; } Wait x; if (!asked.TryGetValue(from.ToString(), out x)) continue; // so vale resposta de quem foi perguntado
                        if (n == 9 && buffer[4] == 0x41) { x.At = clock.ElapsedMilliseconds; try { s.SendTo(Ask_.Concat(buffer.Skip(5).Take(4)).ToArray(), x.To); } catch (SocketException) { } continue; }
                        asked.Remove(from.ToString()); var l = Read(buffer.Take(n).ToArray()); if (l != null) { l.Address = from.ToString(); l.Ping = (int)Math.Max(1, clock.ElapsedMilliseconds - x.At); got.Add(l); }
                    }
                    foreach (var k in asked.Where(a => clock.ElapsedMilliseconds - a.Value.At > wait).ToList()) { asked.Remove(k.Key); if (k.Value.Tries < 3) next.Enqueue(k.Value); }
                }
            }
            return got;
        }

        // ------------------------------------------------------------ Busca na Steam
        /// Servidores de CS2 registrados nesse IP. So aceita endereco do proprio IP perguntado.
        public static List<string> Listed(string json, string ip)
        {
            var l = new List<string>(); var root = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>; object r, all; if (root == null || !root.TryGetValue("response", out r) || !(r is Dictionary<string, object>) || !((Dictionary<string, object>)r).TryGetValue("servers", out all) || !(all is object[])) return l;
            foreach (var s in ((object[])all).OfType<Dictionary<string, object>>()) { object a, id; if (s.TryGetValue("addr", out a) && s.TryGetValue("appid", out id) && Convert.ToString(id) == "730" && Valid(a as string) && Ip((string)a) == ip) l.Add((string)a); }
            return l.Distinct().Take(100).ToList();
        }
        static string Get(string url)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            var q = (HttpWebRequest)WebRequest.Create(url); q.Timeout = q.ReadWriteTimeout = 8000; q.AllowAutoRedirect = false;
            using (var a = q.GetResponse()) using (var r = new StreamReader(a.GetResponseStream())) { var b = new char[500000]; int n = r.ReadBlock(b, 0, b.Length); return new string(b, 0, n); }
        }
        public static bool Old(Memory m, DateTime now) { DateTime at; return !DateTime.TryParse(m.At, null, System.Globalization.DateTimeStyles.RoundtripKind, out at) || now - at > TimeSpan.FromHours(12) || at > now; }
        /// Todos os que respondem agora, ja com a rede. search: antes, procura servidores novos nos mesmos IPs.
        public static List<Live> Now(List<Network> nets, Memory memory, bool search, Func<string, string> get = null, Func<IEnumerable<string>, List<Live>> query = null)
        {
            get = get ?? Get; query = query ?? (a => Query(a)); var known = nets.SelectMany(n => n.Known).Concat(memory.Found.Where(Valid)).Distinct().ToList(); var all = known;
            if (search)
            {
                bool any = false; var extra = new List<string>(); foreach (string ip in known.Select(Ip).Distinct()) try { extra.AddRange(Listed(get("https://api.steampowered.com/ISteamApps/GetServersAtAddress/v1/?addr=" + ip), ip)); any = true; } catch (Exception) { } // sem a Steam, valem os conhecidos
                all = known.Union(extra).ToList(); if (any) memory.At = DateTime.UtcNow.ToString("o");
            }
            var got = new List<Live>(); foreach (var l in query(all)) { var n = Of(l.Host, nets); if (n != null) { l.Net = n.Id; got.Add(l); } }
            if (search) memory.Found = got.Select(l => l.Address).Except(nets.SelectMany(n => n.Known)).Union(memory.Found.Where(Valid)).Take(60).ToList(); return got;
        }
    }
}
