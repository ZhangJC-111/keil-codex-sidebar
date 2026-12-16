using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Input;
using Map=System.Collections.Generic.Dictionary<string,object>;
using WF=System.Windows.Forms;

partial class Assistant {
 Window w; Button send,reset,build,logs,open,refresh;TextBlock project,status;TextBox input;
 CheckBox follow,edit;ComboBox target,file;FlowDocumentScrollViewer chat;
 Project pr; string[] files=new string[0];string log="";Server session;bool busy,building,dialog,hidden;int epoch;IntPtr handle;
 T Get<T>(string n) where T:class{return w.FindName(n) as T;}
 [STAThread] static int Main(string[] args){
  try{
   var app=new Application();
   var a=new Assistant();
   if(args.Length>0){a.Load(args[0]);if(args.Length>1)a.file.SelectedIndex=1+Array.FindIndex(a.files,f=>string.Equals(f,args[1],StringComparison.OrdinalIgnoreCase));}
   app.Run(a.w);return 0;
  }catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"Keil Assistant");return 1;}
 }
 public Assistant(){
  using(var stream=typeof(Assistant).Assembly.GetManifestResourceStream("Panel.xaml"))w=(Window)XamlReader.Load(stream);
  send=Get<Button>("send");reset=Get<Button>("reset");build=Get<Button>("build");logs=Get<Button>("logs");open=Get<Button>("open");refresh=Get<Button>("refresh");
  status=Get<TextBlock>("status");project=Get<TextBlock>("project");input=Get<TextBox>("input");chat=Get<FlowDocumentScrollViewer>("chat");
  edit=Get<CheckBox>("edit");follow=Get<CheckBox>("follow");target=Get<ComboBox>("target");file=Get<ComboBox>("file");
  InitChoices();
  Get<Button>("paths").Click+=delegate{dialog=true;try{ToolPaths.Settings(w);}finally{dialog=false;}};
  open.Click+=delegate{dialog=true;try{var d=new Microsoft.Win32.OpenFileDialog{Filter="Keil 工程|*.uvproj;*.uvprojx"};if(d.ShowDialog(w)==true){follow.IsChecked=false;Load(d.FileName);last="";}}finally{dialog=false;}};
  refresh.Click+=delegate{if(pr!=null)Load(pr.PathName);};
  target.SelectionChanged+=delegate{if(target.SelectedIndex>=0)Try(Refresh);};
  file.SelectionChanged+=delegate{file.ToolTip=file.SelectedIndex>0?files[file.SelectedIndex-1]:"可选择要附带的文件";};
  reset.Click+=delegate{Clear();};
  send.Click+=delegate{if(busy)Stop();else Ask();};
  input.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;if(!busy)Ask();}};
  build.Click+=delegate{Compile();};logs.Click+=delegate{if(Review("编译日志",log,"发给 Codex 分析"))Ask(log);};
  w.Closed+=delegate{Stop();};
  Clear();
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(700)};
  timer.Tick+=delegate{try{Follow();}catch{}};
  w.Loaded+=delegate{timer.Start();};w.Closed+=delegate{timer.Stop();};
 }
 void Try(Action action){try{action();}catch(Exception ex){Say("提示",ex.GetBaseException().Message);}}
 void Load(string path){
  Try(delegate{
   var p=new Project(path);
   int ti=pr!=null&&pr.PathName==p.PathName?Math.Max(0,target.SelectedIndex):0;
   p.Files(Math.Min(ti,p.Targets.Length-1));pr=p;last=p.PathName;
   project.Text=Path.GetFileNameWithoutExtension(path);project.ToolTip=path;
   target.ItemsSource=p.Targets.Select(x=>x.Element("TargetName").Value).ToArray();
   target.SelectedIndex=Math.Min(ti,p.Targets.Length-1);
  });
 }
 void Refresh(){
  files=pr.Files(target.SelectedIndex);
  file.ItemsSource=new[]{"工程上下文 · 选择文件"}.Concat(files.Select(f=>Path.GetFileName(f)+"    /    "+new DirectoryInfo(Path.GetDirectoryName(f)).Name)).ToArray();
  file.SelectedIndex=0;log="";edit.IsChecked=false;input.Clear();Clear();
 }
 void Clear(){
  Stop();chat.Document.Blocks.Clear();
  Say("开始对话",pr==null?"打开 .uvproj 或 .uvprojx 工程。跟随模式会自动识别 Keil 窗口。":"已索引 "+files.Length+" 个源文件和头文件。选择文件可附带已保存的内容。\n\n直接提问可只读分析。勾选「生成修改」后，先查看差异，再决定是否写入。\n\n请先在 Keil 保存文件。发送会附带文件清单与所选文件全文。");
 }
 void Stop(){epoch++;var old=session;session=null;if(old!=null)Task.Run(()=>old.Dispose());Busy(false);}
 void Busy(bool b){
  modelBox.IsEnabled=effortBox.IsEnabled=!b;
  Get<Button>("paths").IsEnabled=!b;
  busy=b;target.IsEnabled=file.IsEnabled=build.IsEnabled=refresh.IsEnabled=pr!=null&&!b;
  open.IsEnabled=reset.IsEnabled=edit.IsEnabled=!b;logs.IsEnabled=!b&&log!="";send.IsEnabled=pr!=null&&!building;send.Content=b?"停止":"发送";
  status.Text=building?"Keil 正在编译…":b?"Codex 正在分析…":pr==null?"等待打开工程":"只读分析  ·  写入前审核  ·  Ctrl + Enter";
 }
 static Brush ColorOf(string name){return (Brush)new BrushConverter().ConvertFromString(name);}
 Paragraph Add(string text,bool code=false){
  var para=new Paragraph(new Run(text)){Margin=new Thickness(0,2,0,7)};
  if(code){para.FontFamily=new FontFamily("Consolas, Microsoft YaHei UI");para.Background=ColorOf("#F0F5F7");para.Padding=new Thickness(6);}
  chat.Document.Blocks.Add(para);return para;
 }
 void Scroll(){w.Dispatcher.BeginInvoke(new Action(()=>{if(chat.Document.Blocks.LastBlock!=null)chat.Document.Blocks.LastBlock.BringIntoView();}),DispatcherPriority.Background);}
 Paragraph Say(string who,string text){
  var title=Add(who);title.Foreground=ColorOf(who=="你"?"#526D82":"#08796E");title.FontWeight=FontWeights.Bold;
  var p=Add(text);Scroll();return p;
 }
 void Markdown(string msg){
  var parts=msg.Replace("\r\n","\n").Split(new[]{"\x60\x60\x60"},StringSplitOptions.None);
  for(int i=0;i<parts.Length;i++){
   if(i%2==1){Add(Regex.Replace(parts[i],@"^\w*\n","").TrimEnd(),true);continue;}
   foreach(var line in parts[i].Trim().Split('\n')){
    if(line=="")continue;var p=Add("");bool header=line.StartsWith("#");
    if(header)p.FontWeight=FontWeights.Bold;
    foreach(string t in Regex.Split(Regex.Replace(line,@"^#+\s+",""),@"(\*\*.+?\*\*|\x60[^\x60]+\x60)")){
     if(t.StartsWith("**")&&t.EndsWith("**"))p.Inlines.Add(new Bold(new Run(t.Trim('*'))));
     else if(t.StartsWith("\x60"))p.Inlines.Add(new Run(t.Trim('\x60')){Background=ColorOf("#DFEFED")});
     else p.Inlines.Add(new Run(t));
    }
   }
  }Scroll();
 }
 async void Ask(string errors=null){
  if(pr==null||busy)return;bool modify=errors==null&&edit.IsChecked==true;
  string q=errors==null?input.Text.Trim():"分析以下 Keil 编译日志，给出修复建议。";
  if(q==""){input.Focus();return;}
  if(modify&&file.SelectedIndex<=0){status.Text="生成修改前，请先选择一个源文件。";return;}
  int ticket=++epoch;Busy(true);
  try{
   string attachment="";Source src=null;
   if(errors==null&&file.SelectedIndex>0){
    src=new Source(files[file.SelectedIndex-1]);
    if(src.Text.Length>120000)throw new Exception("文件超过 12 万字符，请切换到工程上下文。");
    attachment="\n选中文件 "+src.PathName+"\n"+src.Text;
   }
   if(errors!=null)attachment="\n编译日志\n"+errors.Substring(Math.Max(0,errors.Length-40000));
   string prompt="工程 "+pr.PathName+"\nTarget "+target.Text+"\n文件清单\n"+string.Join("\n",files.Take(350))+"\n用户要求："+q+
    (modify?"\n只提出对下方选中文件的修改。summary 中文说明。edits 为互不重叠的精确字符串替换，before 必须逐字复制原文并且在文件中只出现一次，after 是新文本。无改动返回空数组。":"\n请用中文回答，不改动文件。")+attachment;
   Say("你",q+(src!=null?"\n↳ "+Path.GetFileName(src.PathName):""));
   if(errors==null)input.Clear();
   string model=ChosenModel,effort=ChosenEffort;
   var live=Say("Codex  ·  "+modelBox.Text+"  /  "+effortBox.Text,"");var run=new Run();live.Inlines.Clear();live.Inlines.Add(run);
   var conn=session;
   if(conn==null){
    session=conn=new Server();var dir=pr.Root;
    var task=Task.Run(()=>conn.Start(dir));
    if(await Task.WhenAny(task,Task.Delay(30000))!=task)throw new Exception("连接 Codex 超时。");
    await task;
   }
   if(ticket!=epoch)return;
   var answer=await Task.Run(()=>conn.Ask(prompt,modify,model,effort,d=>w.Dispatcher.BeginInvoke(new Action(()=>{if(ticket==epoch&&live.Parent!=null){run.Text+=d;Scroll();}}))));
   if(ticket!=epoch)return;
   chat.Document.Blocks.Remove(live);
   if(!modify)Markdown(answer);
   else{
    var result=Server.Json.Deserialize<Map>(answer);Markdown(Server.Str(result,"summary"));
    string diff;var next=src.Apply(((System.Collections.IEnumerable)result["edits"]).Cast<object>(),out diff);
    if(next!=src.Text){
     if(Review("审阅修改 · "+Path.GetFileName(src.PathName),src.PathName+"\n请先保存 Keil 缓冲区。接受后会备份原文件。\n\n"+diff,"接受并写入")){
      string backup=src.Save(next);Say("已写入","请在 Keil 中重新加载文件。\n备份 "+backup);
     }else Say("已拒绝","源文件未更改。");
     Stop();
    }
   }
  }catch(Exception error){if(ticket==epoch){Stop();Say("未完成",error.GetBaseException().Message);if(errors==null&&input.Text=="")input.Text=q;}}
  finally{if(ticket==epoch)Busy(false);}
 }
 bool Review(string title,string text,string yes){
  dialog=true;try{
   var win=new Window{Title=title,Owner=w,WindowStartupLocation=WindowStartupLocation.CenterScreen,Width=Math.Min(830,SystemParameters.WorkArea.Width),Height=Math.Min(690,SystemParameters.WorkArea.Height),Background=Brushes.White};
   var dock=new DockPanel{Margin=new Thickness(15)};win.Content=dock;
   var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
   DockPanel.SetDock(bar,Dock.Bottom);dock.Children.Add(bar);
   var no=new Button{Content=yes.Contains("写入")?"拒绝":"关闭",IsCancel=true,Padding=new Thickness(16,7,16,7),Margin=new Thickness(4)};
   var ok=new Button{Content=yes,Padding=no.Padding,Margin=no.Margin,Foreground=Brushes.White,Background=ColorOf("#08796E")};
   bar.Children.Add(no);bar.Children.Add(ok);ok.Click+=delegate{win.DialogResult=true;};
   var box=new RichTextBox{IsReadOnly=true,FontFamily=new FontFamily("Consolas, Microsoft YaHei UI"),FontSize=14,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
   box.Document.Blocks.Clear();
   foreach(var line in text.Replace("\r\n","\n").Split('\n'))box.Document.Blocks.Add(new Paragraph(new Run(line)){Margin=new Thickness(0),Background=ColorOf(line.StartsWith("+ " )?"#DDF6E6":line.StartsWith("- ")?"#FDE6E4":line.StartsWith("@@")?"#DEEFF9":"#FFFFFF")});
   dock.Children.Add(box);return win.ShowDialog()==true;
  }finally{dialog=false;}
 }
 async void Compile(){
  dialog=true;
  try{
   int i=target.SelectedIndex;string hooks=pr.Hooks(i);
   if(MessageBox.Show(w,"请确认已保存代码并信任该工程。将调用 Keil 编译 "+target.Text+"，更新构建产物。\n"+(hooks==""?"":"工程还启用了以下命令\n"+hooks),"确认编译",MessageBoxButton.OKCancel,MessageBoxImage.Information,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
   building=true;Busy(true);log="";
   log=await Task.Run(()=>pr.Build(i));Say("编译日志",log.Length<1500?log:log.Substring(log.Length-1500));status.Text="编译结束";
  }catch(Exception e){Say("编译失败",e.GetBaseException().Message);}
  finally{building=false;Busy(false);dialog=false;}
 }
}



