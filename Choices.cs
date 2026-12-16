using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Controls;
using Map=System.Collections.Generic.Dictionary<string,object>;

class Choices {
 public string Model="", Effort="";
 public List<Option> Items=new List<Option>();
 public class Option {
  public string Id,Label,Default;
  public string[] Levels;
  public override string ToString(){return Label;}
 }
 public void Add(Map item,bool cache){
  if(cache?Server.Str(item,"visibility")!="list":Server.Str(item,"hidden")=="True")return;
  var id=Server.Str(item,cache?"slug":"model");
  if(id=="")id=Server.Str(item,"id");
  if(id==""||Items.Any(x=>x.Id==id))return;
  var name=Server.Str(item,cache?"display_name":"displayName");
  var levels=item[cache?"supported_reasoning_levels":"supportedReasoningEfforts"] as IEnumerable;
  Items.Add(new Option{Id=id,Label=name==""?id:name,Default=Server.Str(item,cache?"default_reasoning_level":"defaultReasoningEffort"),
   Levels=levels==null?new string[0]:levels.Cast<Map>().Select(m=>Server.Str(m,cache?"effort":"reasoningEffort")).Where(x=>x!="").Distinct().ToArray()});
  if(Model==""&&Server.Str(item,"isDefault")=="True")Model=id;
 }
 public static Choices Local(){
  var c=new Choices();
  var home=Environment.GetEnvironmentVariable("CODEX_HOME")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
  try{
   foreach(string line in File.ReadLines(Path.Combine(home,"config.toml"))){
    if(line.TrimStart().StartsWith("["))break;
    var match=Regex.Match(line,@"^\s*(model|model_reasoning_effort)\s*=\s*['""]([^'""]+)['""]");
    if(match.Success){if(match.Groups[1].Value=="model")c.Model=match.Groups[2].Value;else c.Effort=match.Groups[2].Value;}
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
  try{
   var data=Server.Json.Deserialize<Map>(File.ReadAllText(Path.Combine(home,"models_cache.json")));
   foreach(Map item in (IEnumerable)data["models"])c.Add(item,true);
  }catch(Exception){/* The live list can still populate the picker. */}
  return c;
 }
}

partial class Server {
 public async Task<Choices> ListChoices(string dir){
  await Connect(dir).ConfigureAwait(false);
  var config=Obj(await Call("config/read",new{cwd=dir,includeLayers=false}).ConfigureAwait(false),"config");
  var c=new Choices{Model=Str(config,"model"),Effort=Str(config,"model_reasoning_effort")};
  var cursors=new HashSet<string>();string cursor=null;
  do{
   var page=await Call("model/list",new{cursor=cursor,limit=100,includeHidden=false}).ConfigureAwait(false);
   foreach(Map row in (IEnumerable)page["data"])c.Add(row,false);
   cursor=Str(page,"nextCursor");
  }while(cursor!=""&&cursors.Add(cursor));
  return c;
 }
}

partial class Assistant {
 ComboBox modelBox,effortBox;
 bool updating,touched;
 Choices.Option Current {get{return modelBox.SelectedItem as Choices.Option;}}
 string ChosenModel {get{return Current==null?"":Current.Id;}}
 string ChosenEffort {get{return Current==null||effortBox.SelectedIndex<0||Current.Levels.Length==0?"":Current.Levels[effortBox.SelectedIndex];}}
 static string Label(string level){
  switch(level){
   case "none":return "关闭 · None";
   case "minimal":return "极低 · Minimal";
   case "low":return "低 · Low";
   case "medium":return "中 · Medium";
   case "high":return "高 · High";
   case "xhigh":return "特高 · XHigh";
   case "max":return "最高 · Max";
   case "ultra":return "极致 · Ultra";
   default:return level;
  }
 }
 void FillLevels(string preferred){
  var item=Current;if(item==null)return;
  int index=Array.IndexOf(item.Levels,preferred);
  if(index<0)index=Array.IndexOf(item.Levels,item.Default);
  effortBox.ItemsSource=item.Levels.Length==0?new[]{"模型默认"}:item.Levels.Select(Label).ToArray();
  effortBox.SelectedIndex=Math.Max(0,index);
  effortBox.ToolTip="从下一条消息生效，仅显示当前模型支持的档位。";
 }
 void ShowChoices(Choices c,bool cached){
  updating=true;
  try{
   if(c.Model!=""&&!c.Items.Any(x=>x.Id==c.Model))
    c.Items.Insert(0,new Choices.Option{Id=c.Model,Label=c.Model,Default=c.Effort,Levels=c.Effort==""?new string[0]:new[]{c.Effort}});
   if(c.Model=="")c.Items.Insert(0,new Choices.Option{Id="",Label="Codex 默认",Levels=new string[0]});
   modelBox.ItemsSource=c.Items;
   modelBox.SelectedIndex=Math.Max(0,c.Items.FindIndex(x=>x.Id==c.Model));
   FillLevels(c.Effort);
   modelBox.ToolTip=cached?"使用本机缓存，实际可用性取决于账号。":"可选模型来自 Codex，切换在下一条消息生效。";
  }finally{updating=false;}
 }
 void InitChoices(){
  modelBox=Get<ComboBox>("modelBox");effortBox=Get<ComboBox>("effortBox");
  ShowChoices(Choices.Local(),true);
  modelBox.SelectionChanged+=delegate{
   if(updating||Current==null)return;
   touched=true;var old=effortBox.SelectedItem as string;
   FillLevels(old==null?"":Current.Levels.FirstOrDefault(x=>Label(x)==old));
  };
  effortBox.SelectionChanged+=delegate{if(!updating)touched=true;};
  w.Loaded+=async delegate{
   string dir=pr==null?AppDomain.CurrentDomain.BaseDirectory:pr.Root;
   using(var server=new Server()){
    try{
     var task=Task.Run(()=>server.ListChoices(dir));
     if(await Task.WhenAny(task,Task.Delay(15000))!=task)return;
     var live=await task;
     if(!touched&&!busy&&!modelBox.IsDropDownOpen&&!effortBox.IsDropDownOpen&&live.Items.Count>0)ShowChoices(live,false);
    }catch(Exception ex){modelBox.ToolTip="模型列表未刷新，使用本机缓存。\n"+ex.GetBaseException().Message;}
   }
  };
 }
}
