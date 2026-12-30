using System;using System.Collections;using System.Collections.Generic;using System.Diagnostics;using System.IO;using System.Linq;using System.Text.RegularExpressions;using System.Web.Script.Serialization;using Rage;
// Compile com todos os src\*.cs menos App.cs. Argumento opcional: arquivo onde gravar os dados deste PC, para ler com os olhos.
static class T{
 static int fail;static void Eq(string n,object a,object b){bool ok=Equals(Convert.ToString(a),Convert.ToString(b));if(!ok)fail++;Console.WriteLine((ok?"PASS ":"FAIL ")+n+(ok?"":"  obtido="+a+" esperado="+b));}
 static bool Has(string text,string part){return text.IndexOf(part,StringComparison.OrdinalIgnoreCase)>=0;}
 static Dictionary<string,object> Parse(string s){return new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(s);}
 static object At(object o,params object[] path){foreach(var p in path)o=p is int?((IList)o)[(int)p]:((Dictionary<string,object>)o)[(string)p];return o;}
 static string Opt(string s){var d=Export.Launch(s);return string.Join("|",(List<string>)d["conhecidas"])+"#"+d["outras"];}
 static string Scr(string s){return Export.Scrub(s,new[]{"Fulana Souza","PC-DA-FULANA"});}
 static int Main(string[] a){
  Eq("nome do arquivo",Export.FileName(new DateTime(2026,12,30,12,6,0)),"rage-client-dados-2026-12-30-1206.json");
  // Pecas
  Eq("opcoes conhecidas",Opt("-novid -HIGH -threads 9 +fps_max 400"),"-novid|-high|-threads 9|+fps_max 400#0");
  Eq("opcoes desconhecidas so contam",Opt("-novid +connect 203.0.113.7:27015 +password abre-te +exec \"cfg da fulana\" -language brazilian"),"-novid#4");
  Eq("valor estranho nao entra",Opt("-w fulana -h 960"),"-w|-h 960#0");Eq("sem opcoes",Opt(null),"#0");
  Eq("suspeito desconhecido",Export.Suspect("ProjetoSecretoDaFulana.exe"),"outro programa");Eq("suspeito comum",Export.Suspect("discord.EXE"),"Discord");Eq("suspeito disco",Export.Suspect(FrameStats.Disk),"CS2 lendo do disco");Eq("sem suspeito",Export.Suspect(null),"nenhum");
  Eq("placa virtual",Export.Card("Fulana Remote Display"),"Outra, talvez virtual");Eq("placa",Export.Card("NVIDIA GeForce RTX 3060"),"NVIDIA GeForce RTX 3060");
  var v=Export.Video_("\"setting.fullscreen\" \"1\"\n\"setting.msaa_samples\" \"C:\\x\"\n\"setting.segredo\" \"5\"");Eq("video so com numero e chave conhecida",string.Join(",",v.Select(k=>k.Key+"="+k.Value)),"fullscreen=1");
  var x=Export.Xray(new List<Check>{new Check("g","Outros otimizadores","warn","Hone está aberto"),new Check("g","Placa de vídeo","info","Tela da Fulana"),new Check("g","Não deu para conferir um item","info",@"erro em C:\Users\Fulana\x"),new Check("g","TPM 2.0","ok","Ligado")});
  Eq("raio-x sem texto livre",string.Join("|",x.Select(c=>c["agora"]??"nulo")),"Há outro aberto|Outra, talvez virtual|nulo");
  Eq("monitor",new JavaScriptSerializer().Serialize(Export.Screens(new List<Check>{Checkup.Hz(true,1920,1080,60,144)})),"[{\"principal\":true,\"largura\":1920,\"altura\":1080,\"hz\":60,\"hzMax\":144}]");
  // Limpeza
  Eq("nome",Scr("oi, fulana souza_1 no PC-DA-FULANA"),"oi, [removido]_1 no [removido]");Eq("nome dentro de palavra fica",Export.Scrub("Analise",new[]{"Ana"}),"Analise");
  Eq("caminho",Scr("abra C:\\Users\\Outra Pessoa\\Desktop\\a.txt e veja\nlinha 2"),"abra [removido]\nlinha 2");Eq("caminho com barra normal",Scr("c:/users/outra/x"),"[removido]");
  foreach(var s in new[]{"76561190000000001","STEAM_1:0:1234","[U:1:1234]","userdata\\1234567","https://steamcommunity.com/id/fulana","fulana@exemplo.com","0f8fad5b-d9cb-469f-a165-70867728950e","00:1A:2B:3C:4D:5E",@"\\servidor\pasta"})Eq("limpa "+s,Scr("x "+s),"x [removido]");
  foreach(var s in new[]{"32.0.16.2147","1920 x 1080 a 200 Hz, o máximo dele","1.42.0.2"})Eq("nao estraga "+s,Scr(s),s);
  Eq("recuo e sinais",Export.Indent(new JavaScriptSerializer().Serialize(new Dictionary<string,object>{{"a","é 'x' <&> \\u0027 \" {,}"},{"b",new int[0]},{"c",new[]{1,2}}})),"{\r\n  \"a\": \"é 'x' <&> \\\\u0027 \\\" {,}\",\r\n  \"b\": [],\r\n  \"c\": [\r\n    1,\r\n    2\r\n  ]\r\n}");
  // Vazio e quebrado
  Eq("tudo nulo",At(Parse(Export.Build(null)),"formato"),1);
  var e=Parse(Export.Build(new Export.Input{Version="",Options=new Options{Preset=null,Screen=null,Server=null},History=new List<Measure>{null,new Measure()},Each=new Engine.Report{Items=null},EachWindows=new Engine.Report{Items=new List<Engine.Verdict>{null}},Games=new List<GameMatch>{null,new GameMatch{When="ontem",Avg=double.NaN}},Package=new Deep.State{Ids=null,Before=null,After=null},Note="  "}));
  Eq("medicao vazia",At(e,"medicoes",0,"resultado")??"nulo","nulo");Eq("numero invalido vira nulo",At(e,"partidas",0,"fps")??"nulo","nulo");Eq("etapa ilegivel",At(e,"pacoteWindows","etapa","naoDeuParaLer"),"ArgumentNullException");Eq("recado vazio",e["recado"]??"nulo","nulo");
  // Cheio, com tudo o que nao pode sair
  string user=Environment.UserName,pc=Environment.MachineName,h=DateTime.Now.AddHours(-2).ToString("s");
  var i=new Export.Input{Version="1.4",Options=new Options{Server="+password abre-te-sesamo +connect jogo.exemplo.net:27015",Preset="competitivo"},
   History=new List<Measure>{new Measure{When=h,Runs=4,Off=400,OffLow=150,On=440,OnLow=165}},
   Each=new Engine.Report{When=h,Base=400,BaseLow=150,Margin=1.5,MarginLow=3,Items=new List<Engine.Verdict>{new Engine.Verdict{Id="Soft",Name="Núcleos do jogo, flexível",Result="ajuda",Avg=5.123,Low=8}}},
   Games=new List<GameMatch>{new GameMatch{When=h,Minutes=30,Avg=350,Low=140,Big=1,Small=9,Suspect="ProjetoSecretoDaFulana.exe"},new GameMatch{When=h,Suspect="MsMpEng.exe"}},
   Package=new Deep.State{At=DateTime.UtcNow.AddHours(-3).ToString("o"),Ids=new List<string>{"PkGameMode","Inventado"},Undo=new List<Undo>{new Undo("reg","old","segredo-do-registro")},Before=new List<Engine.Score>{new Engine.Score{Avg=400,Low=150},new Engine.Score{Avg=402,Low=151}},After=new List<Engine.Score>{new Engine.Score{Avg=420,Low=170},new Engine.Score{Avg=421,Low=171}}},
   Note="Ação: sou "+user+" no "+pc+", jogo em jogo.exemplo.net e 203.0.113.7:27015, senha: abre-te-sesamo, connect 198.51.100.4; password outra-senha\nfulana@exemplo.com 76561190000000001 C:\\Users\\"+user+"\\Desktop\nTravou às 3 da manhã"};
  var clock=Stopwatch.StartNew();string t=Export.Build(i);Console.WriteLine("Build levou "+clock.ElapsedMilliseconds+" ms, "+t.Length+" letras");var p=Parse(t);
  if(a.Length>0)File.WriteAllText(a[0],t);
  foreach(var bad in new[]{"abre-te-sesamo","jogo.exemplo.net","203.0.113.7","198.51.100.4","outra-senha","fulana","76561190000000001","Inventado","segredo-do-registro"})Eq("nao sai: "+bad,Has(t,bad),false);
  Eq("recado limpo",Has((string)p["recado"],"Ação: sou [removido] no [removido]")&&((string)p["recado"]).EndsWith("Travou às 3 da manhã"),true);
  Eq("acentos legiveis",Has(t,"Núcleos do jogo, flexível")&&!Has(t,"\\u00"),true);Eq("ganho",At(p,"medicoes",0,"ganhoFps")+" "+At(p,"medicoes",0,"resultado"),(10).ToString()+" ajuda");Eq("horas",At(p,"medicoes",0,"haHoras"),2);Eq("horas do pacote, em UTC",At(p,"pacoteWindows","haHoras"),3);
  Eq("um por um",At(p,"umaPorUma","itens",0,"id"),"Soft");Eq("suspeitos",At(p,"partidas",0,"suspeito")+"|"+At(p,"partidas",1,"suspeito"),"outro programa|MsMpEng");Eq("pacote",At(p,"pacoteWindows","ajustes",0)+" "+At(p,"pacoteWindows","resultado","itens",0,"resultado"),"PkGameMode ajuda");
  Eq("ordem dos campos",string.Join(",",p.Keys),"leiaMe,formato,versaoDoApp,gerado,recado,pc,raioX,monitores,ajustesDoWindows,driverNvidia,cs2,opcoesDoApp,medicoes,umaPorUma,telaEWindows,partidas,pacoteWindows");
  Eq("memoria lida",Convert.ToInt64(At(p,"pc","memoria","totalGb"))>0,true);
  // Este PC, sem mostrar os nomes na saida
  Eq("sem o nome do usuario",Has(t,user),false);Eq("sem o nome do PC",Has(t,pc),false);Eq("sem pasta de usuario",Has(t,"Users\\")||Has(t,"Users/"),false);
  string ud=Path.Combine(Game.SteamDir()??"C:\\","userdata");if(Directory.Exists(ud)){var ids=Directory.GetDirectories(ud).Select(Path.GetFileName).Where(n=>n.Length>3).ToList();Eq("sem conta Steam ("+ids.Count+" conferidas)",ids.Any(n=>Has(t,n)||Has(t,(76561197960265728L+long.Parse(Regex.Replace(n,@"\D","0"))).ToString())),false);}
  Console.WriteLine(fail==0?"TUDO OK":fail+" FALHAS");return fail;}}
