using System;using System.Collections;using System.Collections.Generic;using System.IO;using System.Linq;using System.Text.RegularExpressions;using System.Web.Script.Serialization;using Rage;
// Argumentos opcionais: treino-pros.json do estudo; client.dll do CS2, para conferir se cada comando ainda existe.
static class T{
 static int fail;static void Eq(string n,object a,object b){bool ok=Equals(Convert.ToString(a),Convert.ToString(b));if(!ok)fail++;Console.WriteLine((ok?"PASS ":"FAIL ")+n+(ok?"":"  obtido="+a+" esperado="+b));}
 static int Main(string[] a){
  const string f="CSTzoOeGZ9NB77HpY8rkXe9ASWE3MfQrxaSJRtAVuOn3EN";var c=Crosshair.Read(f);
  Eq("medidas",c.Style+"/"+c.Length+"/"+c.Thickness+"/"+c.Gap+"/"+c.ScreenHeight,"4/3/2/0/960");Eq("cor",c.R+","+c.G+","+c.B+","+c.A,"123,255,106,170");Eq("sem ponto nem contorno",c.Dot+"/"+c.Outline,"False/0");Eq("espacos em volta",Crosshair.Read("  "+f+"\n")!=null,true);
  foreach(var x in new[]{"",null,"abc",f.Substring(0,45),f+"A",f.Replace('T','U'),f+"; quit","CS"+new string('9',44),"CS"+new string('A',44),"CSGO-ssxCh-Y9LFi-B9amu-NWkZo-ObaAB",f.Replace('Z','g')})Eq("recusa "+(x??"null"),Crosshair.Read(x)==null,true);
  Eq("reconhece o antigo",Crosshair.Old("CSGO-ssxCh-Y9LFi-B9amu-NWkZo-ObaAB"),true);Eq("novo nao e antigo",Crosshair.Old(f),false);
  Eq("comandos limpos",c.Commands().All(x=>Regex.IsMatch(x[0],"^cl_[a-z_]+$")&&Regex.IsMatch(x[1],@"^-?\d+(\.\d+)?$")),true);Eq("sem comando repetido",c.Commands().Select(x=>x[0]).Distinct().Count(),c.Commands().Count);
  Eq("sens 800 em 1600",Crosshair.Sens(400,2,1600).ToString(System.Globalization.CultureInfo.InvariantCulture),"0.5");Eq("sens mesmo dpi",Crosshair.Sens(800,1.25,800),1.25);Eq("dpi absurdo",Crosshair.Sens(400,2,0),0);
  if(a.Length>0)foreach(Dictionary<string,object> p in (IEnumerable)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(a[0]))){var m=(Dictionary<string,object>)p["mira"];var k=(Dictionary<string,object>)m["cor"];var h=Crosshair.Read((string)m["codigo"]);Eq("pro "+p["id"],h==null?"invalido":h.Style+"/"+h.Length+"/"+h.Gap+"/"+h.Thickness+"/"+h.Dot+"/"+h.R+"/"+h.G+"/"+h.B,m["estilo"]+"/"+m["tamanho"]+"/"+m["gap"]+"/"+m["espessura"]+"/"+m["ponto"]+"/"+k["r"]+"/"+k["g"]+"/"+k["b"]);}
  if(a.Length>1){var s=System.Text.Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(a[1]));foreach(var x in c.Commands())Eq("existe no jogo "+x[0],Regex.IsMatch(s,"(?<![a-z0-9_])"+x[0]+"(?![a-z0-9_])"),true);}
  Console.WriteLine(fail==0?"TUDO OK":fail+" FALHAS");return fail;}}
