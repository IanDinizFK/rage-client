using System;using System.IO;using System.Linq;using System.Text.RegularExpressions;using Rage;
// Compile com todos os src\*.cs menos App.cs, Views, Panels, Controls, Move, Opening, Preview e TrainView. Argumento: src\training.json
static class T{
 static int fail;static void Eq(string n,object a,object b){bool ok=Equals(Convert.ToString(a),Convert.ToString(b));if(!ok)fail++;Console.WriteLine((ok?"PASS ":"FAIL ")+n+(ok?"":"  obtido="+a+" esperado="+b));}
 static bool Bad(Action a){try{a();return false;}catch(Exception){return true;}}
 static int Main(string[] a){
  var b=Train.Parse(File.ReadAllText(a[0]));Eq("tem mapas",b.Maps.Count>=8,true);Eq("tem rotinas",b.Routines.Count>=3,true);
  foreach(var m in b.Maps){Eq("mapa "+m.Name,Train.Valid(m.Id)&&m.Mb>0&&!string.IsNullOrEmpty(m.Text),true);Eq("comando "+m.Name,Regex.IsMatch(Train.Command(m),"^map_workshop [0-9]+( [a-z0-9_]+)?$"),true);}
  Eq("todo mapa tem desenho",b.Maps.All(m=>Train.Scenes.Contains(m.Scene)),true);foreach(var r in b.Routines)Eq("rotina "+r.Name,r.Steps.All(s=>b.Find(s.Map)!=null)&&r.Minutes>=5&&r.Minutes<=60,true);
  Eq("ids de rotina sem confundir com mapa",b.Routines.All(r=>Regex.IsMatch(r.Id,"^[a-z]+$")),true);
  foreach(var x in new[]{"","123",null,"3070244462; quit","3070244462\nquit","3070244462\n","../../x","+quit","30702444621234","３０７０２４４４６２"}){Eq("recusa "+(x??"null").Replace("\n","\\n"),Train.Valid(x),false);Eq("sem comando "+(x??"null").Replace("\n","\\n"),Bad(()=>Train.Command(new Train.Map{Id=x,File="a"}))&&Bad(()=>Train.Page(x)),true);}
  Eq("json com id ruim",Bad(()=>Train.Parse("{\"Maps\":[{\"Id\":\"1; quit\",\"Name\":\"x\",\"Group\":\"y\"}]}")),true);
  Eq("json com nome de mapa ruim",Bad(()=>Train.Parse("{\"Maps\":[{\"Id\":\"3070244462\",\"File\":\"a; quit\",\"Name\":\"x\",\"Group\":\"y\"}]}")),true);Eq("sem mapa",Bad(()=>Train.Command(null)),true);
  Eq("json com mapa repetido",Bad(()=>Train.Parse("{\"Maps\":[{\"Id\":\"3070244462\",\"Name\":\"x\",\"Group\":\"y\"},{\"Id\":\"3070244462\",\"Name\":\"z\",\"Group\":\"y\"}]}")),true);
  Eq("rotina sem mapa",Bad(()=>Train.Parse("{\"Maps\":[],\"Routines\":[{\"Id\":\"a\",\"Steps\":[{\"Map\":\"3070244462\",\"Minutes\":5}]}]}")),true);
  Eq("mapa que nao existe",Game.MapReady("999999999999"),false);Eq("mapa invalido",Game.MapReady("../730"),false);
  Func<string,string,int,bool,Train.Plan> P=(kind,map,lv,h)=>new Train.Plan{Kind=kind,Map=map,Level=lv,Head=h};
  Eq("sete mapas oficiais",b.Places.Count,7);Eq("dm abre",Train.Start(P("dm","de_mirage",3,false),b),"game_alias deathmatch\nmap de_mirage\n");Eq("granadas abre",Train.Start(P("granadas","de_nuke",0,false),b),"game_alias competitive\nmap de_nuke\n");Eq("mapa abre",Train.Start(P("mapa","3070244462",0,false),b),"map_workshop 3070244462 aim_botz\n");
  Eq("dm regras",Train.Rules(P("dm","de_mirage",3,true)).Contains("bot_difficulty 3\n")&&Train.Rules(P("dm","de_mirage",3,true)).Contains("mp_damage_headshot_only 1\n"),true);Eq("dificuldade presa",Train.Rules(P("dm","de_mirage",99,false)).Contains("bot_difficulty 3\n"),true);Eq("dm sem cheats",Train.Rules(P("dm","de_mirage",3,false)).Contains("sv_cheats"),false);Eq("mapa sem regras",Train.Rules(P("mapa","3070244462",0,false))+Train.RulesFile(P("mapa","3070244462",0,false)),"");
  foreach(var x in new[]{"","de_mirage; quit","de_mirage\nquit","../x","mirage",null})Eq("mapa oficial recusa "+(x??"null").Replace("\n","\\n"),Bad(()=>Train.Start(P("dm",x,1,false),b)),true);Eq("servidor nao gera cfg",Bad(()=>Train.Start(P("servidor","1.2.3.4:27015",0,false),b)),true);
  Eq("so os nossos arquivos",string.Join("|",new[]{"rage_treino.cfg","gamemode_deathmatch_server.cfg","autoexec.cfg","..\\x.cfg","gamemode_deathmatch.cfg"}.Select(Train.OurFile)),"True|True|False|False|False");
  foreach(var x in new[]{"dm","granadas"})foreach(var l in Train.Rules(P(x,"de_mirage",2,false)).Trim().Split('\n'))Eq("regra limpa "+l,Regex.IsMatch(l,"^[a-z_]+ (-?[0-9]+|normal)$"),true);
  Eq("json com servidor ruim",Bad(()=>Train.Parse("{\"Servers\":[{\"Name\":\"x\",\"Address\":\"1.2.3.4; quit\"}]}")),true);
  Func<string,string,string> C=(l,kn)=>Train.Choose(l.Split(' ').Where(x=>x!="").Select(x=>x.Split(':')).Select(x=>new System.Collections.Generic.KeyValuePair<string,long>(x[0],long.Parse(x[1]))).ToList(),kn);
  Eq("nome conhecido",C("aim_botz_3dsky:9 aim_botz:5","aim_botz"),"aim_botz");Eq("nome mudou",C("skybox_x:99 pregame:50 spawn:80",""),"pregame");Eq("nome velho some",C("novo:5","velho"),"novo");Eq("vpk sem mapa",C("",""),"");
  Eq("arquivo que nao e vpk",Train.MapsIn(new MemoryStream(new byte[64])).Count,0);foreach(var m in b.Maps.Where(m=>Game.MapReady(m.Id))){Eq("nome lido do disco "+m.Name,Game.MapFile(m.Id,m.File),m.File);Console.WriteLine("  sem saber o nome: "+m.File+" -> "+Game.MapFile(m.Id,""));}
  Console.WriteLine("baixados neste PC: "+string.Join(", ",b.Maps.Where(m=>Game.MapReady(m.Id)).Select(m=>m.Name)));
  Console.WriteLine(fail==0?"TUDO OK":fail+" FALHAS");return fail;}}
