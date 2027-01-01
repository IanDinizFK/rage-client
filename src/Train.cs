using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Rage
{
    /// Mapas, rotinas e redes de servidores. A lista esta em training.json, dentro do .exe. So os servidores consultam a internet (Servers.cs).
    public static class Train
    {
        public static readonly string[] Scenes = { "prefire", "util", "aim", "rush", "spray", "move", "all", "mix", "peek", "cross" }; // desenhos que existem em Scene.cs
        public class Map { public string Id, Scene, File, Name, Group, Text; public int Mb; }
        public class Place { public string Id, Name; }          // mapa oficial
        public class Server { public string Name, Address; }    // DM da comunidade. A senha nunca e guardada
        /// O que abrir. Kind: mapa (Oficina), dm (bots no PC), granadas, servidor.
        public class Plan { public string Kind, Map, Name; public int Level; public bool Head; public List<Nades.Nade> Nades = new List<Nades.Nade>(); }
        public class Step { public string Map; public int Minutes; }
        public class Routine { public string Id, Name, Text; public List<Step> Steps = new List<Step>(); public int Minutes { get { return Steps.Sum(s => s.Minutes); } } }
        public class Book
        {
            public List<Place> Places = new List<Place>(); public List<Servers.Network> Networks = new List<Servers.Network>(); public List<Server> Servers = new List<Server>(); public List<Map> Maps = new List<Map>(); public List<Routine> Routines = new List<Routine>();
            public Map Find(string id) { return Maps.FirstOrDefault(m => m.Id == id); }
        }
        public const string CfgName = "rage_treino";

        public static Book Load()
        {
            using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("training.json"))) return Parse(r.ReadToEnd());
        }
        /// O que estiver errado no arquivo aparece aqui, e nao na cara do jogador.
        public static Book Parse(string json)
        {
            var b = new JavaScriptSerializer().Deserialize<Book>(json);
            foreach (var m in b.Maps) if (!Valid(m.Id) || !Scenes.Contains(m.Scene) && m.Scene != null || !Regex.IsMatch(m.File ?? "", @"^[a-z0-9_]{0,60}\z") || string.IsNullOrEmpty(m.Name) || string.IsNullOrEmpty(m.Group)) throw new Exception("mapa de treino inválido: " + m.Name);
            if (b.Maps.Select(m => m.Id).Distinct().Count() != b.Maps.Count) throw new Exception("mapa de treino repetido");
            foreach (var r in b.Routines) if (string.IsNullOrEmpty(r.Id) || r.Steps.Count == 0 || r.Steps.Any(s => b.Find(s.Map) == null || s.Minutes < 1)) throw new Exception("rotina inválida: " + r.Name);
            foreach (var p in b.Places) if (!Official(p.Id) || string.IsNullOrEmpty(p.Name)) throw new Exception("mapa oficial inválido: " + p.Name);
            foreach (var s in b.Servers) if (string.IsNullOrEmpty(s.Name) || Game.Connect(s.Address) == null) throw new Exception("servidor inválido: " + s.Name);
            foreach (var n in b.Networks) if (!Rage.Servers.Valid(n)) throw new Exception("rede de servidores inválida: " + n.Name);
            return b;
        }
        public static bool Official(string id) { return Regex.IsMatch(id ?? "", @"^(de|cs)_[a-z0-9_]{2,30}\z"); }
        /// O jogo le este arquivo sozinho, depois das regras do modo. Nome vazio: o treino nao muda regra nenhuma.
        public static string RulesFile(Plan p) { return p.Kind == "dm" ? "gamemode_deathmatch_server.cfg" : p.Kind == "granadas" ? "gamemode_competitive_server.cfg" : ""; }
        public static bool OurFile(string name) { return name == CfgName + ".cfg" || name == "gamemode_deathmatch_server.cfg" || name == "gamemode_competitive_server.cfg" || name == Nades.After + ".cfg" || Nades.OurGuide(name); }
        /// O que o app executa ao abrir o jogo.
        public static string Start(Plan p, Book b)
        {
            if (p.Kind == "mapa") return Command(b.Find(p.Map)) + "\n";
            if ((p.Kind != "dm" && p.Kind != "granadas") || !Official(p.Map)) throw new ArgumentException("treino inválido");
            return "game_alias " + (p.Kind == "dm" ? "deathmatch" : "competitive") + "\nmap " + p.Map + "\n";
        }
        /// So valem no servidor deste PC, enquanto o mapa esta aberto.
        public static string Rules(Plan p)
        {
            if (p.Kind == "dm") return string.Join("\n", new[] { "bot_quota_mode normal", "bot_quota 9", "bot_difficulty " + Math.Max(0, Math.Min(3, p.Level)), "bot_autodifficulty_threshold_low -20", "bot_autodifficulty_threshold_high 20", "mp_teammates_are_enemies 1", "mp_timelimit 30", "mp_roundtime 30", "mp_force_pick_time 1", "mp_respawn_immunitytime 0", "mp_damage_headshot_only " + (p.Head ? 1 : 0) }) + "\n";
            if (p.Kind == "granadas") return string.Join("\n", new[] { "sv_cheats 1", "bot_quota 0", "mp_warmup_offline_enabled 1", "mp_warmup_pausetimer 1", "sv_infinite_ammo 1", "ammo_grenade_limit_total 5", "sv_grenade_trajectory_prac_pipreview 1", "sv_grenade_trajectory_prac_trailtime 8", "mp_buy_anywhere 1", "mp_buytime 9999", "mp_maxmoney 60000", "mp_startmoney 60000", "mp_freezetime 0", "mp_force_pick_time 1", "sv_allow_annotations_access_level 2" }) + "\n" + (p.Nades.Count > 0 ? "exec_async " + Nades.After + "\n" : "");
            return "";
        }
        /// So numeros: o ID vai para um .cfg e para um endereco steam://.
        public static bool Valid(string id) { return Regex.IsMatch(id ?? "", @"^[0-9]{6,12}\z"); }
        /// Mapas dentro de um .vpk da Steam, com o tamanho. So le o indice.
        public static List<KeyValuePair<string, long>> MapsIn(Stream s)
        {
            var l = new List<KeyValuePair<string, long>>(); var r = new BinaryReader(s); if (r.ReadUInt32() != 0x55aa1234) return l; uint v = r.ReadUInt32(); r.ReadUInt32(); if (v == 2) r.ReadBytes(16);
            Func<string> text = () => { var b = new List<byte>(); byte c; while ((c = r.ReadByte()) != 0) b.Add(c); return System.Text.Encoding.UTF8.GetString(b.ToArray()); };
            for (string ext; (ext = text()) != "";) for (string dir; (dir = text()) != "";) for (string name; (name = text()) != "";)
            {
                r.ReadUInt32(); int pre = r.ReadUInt16(); r.ReadBytes(6); long size = r.ReadUInt32(); r.ReadUInt16(); r.ReadBytes(pre);
                if (ext == "vpk" && dir == "maps" && Regex.IsMatch(name, @"^[a-z0-9_]{1,60}\z")) l.Add(new KeyValuePair<string, long>(name, size));
            }
            return l;
        }
        /// O nome conhecido, se ainda estiver la. Senao, o maior que nao for so o ceu do mapa.
        public static string Choose(List<KeyValuePair<string, long>> maps, string known)
        {
            if (maps.Any(m => m.Key == known)) return known;
            return maps.Where(m => !Regex.IsMatch(m.Key, "sky|spawn")).OrderByDescending(m => m.Value).Select(m => m.Key).FirstOrDefault() ?? "";
        }
        /// O jogo pede o nome do mapa junto (File = nome dentro do .vpk). Vazio: mapa que ainda nao foi conferido no disco.
        public static string Command(Map m) { if (m == null || !Valid(m.Id)) throw new ArgumentException("mapa inválido"); return ("map_workshop " + m.Id + " " + m.File).Trim(); }
        public static string Page(string id) { if (!Valid(id)) throw new ArgumentException("mapa inválido"); return "steam://url/CommunityFilePage/" + id; }
    }
}
