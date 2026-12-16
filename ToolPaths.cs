using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;

static class ToolPaths {
 static string Pref(string name){
  return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KeilCodexSidebar",name+".txt");
 }
 static string Valid(string file,string name){
  if(string.IsNullOrWhiteSpace(file)||file.Length<4||file[1]!=':'||file[2]!='\\')return null;
  return File.Exists(file)&&string.Equals(Path.GetFileName(file),name,StringComparison.OrdinalIgnoreCase)?file:null;
 }
 static string Npm(string dir){
  string root=Path.Combine(dir,@"node_modules\@openai\codex");
  foreach(var arch in new[]{"x64","arm64"}){
   string vendor=(arch=="arm64"?"aarch64":"x86_64")+"-pc-windows-msvc";
   foreach(var prefix in new[]{Path.Combine(root,@"node_modules\@openai\codex-win32-"+arch),root}){
    foreach(string sub in new[]{"bin","codex"}){
     string file=Path.Combine(prefix,"vendor",vendor,sub,"codex.exe");
     if(File.Exists(file))return file;
    }
   }
  }
  return null;
 }
 public static string Find(string name){
  var pref=Pref(name);
  if(File.Exists(pref))return Valid(File.ReadAllText(pref).Trim(),name);
  if(name=="UV4.exe"){
   foreach(var process in Process.GetProcessesByName("UV4")){
    using(process)try{var file=Valid(process.MainModule.FileName,name);if(file!=null)return file;}catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
   }
  }
  var paths=(Environment.GetEnvironmentVariable("PATH")??"").Split(';').ToList();
  paths.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"npm"));
  paths.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@".local\bin"));
  if(name=="UV4.exe")foreach(var drive in DriveInfo.GetDrives().Where(x=>x.DriveType==DriveType.Fixed))
   foreach(var dir in new[]{@"Keil_v5\UV4",@"Keil5\UV4",@"Keil\UV4"})paths.Add(Path.Combine(drive.Name,dir));
  foreach(var entry in paths){
   var dir=entry.Trim().Trim('"');
   if(dir.Length<3||dir[1]!=':'||dir[2]!='\\')continue;
   try{
    var file=Valid(Path.Combine(dir,name),name);
    if(file!=null)return file;
    if(name=="codex.exe"&&File.Exists(Path.Combine(dir,"codex.cmd"))){
     var native=Npm(dir);if(native!=null)return native;
    }
   }catch(ArgumentException){}
  }
  return null;
 }
 public static string Require(string name){
  var path=Find(name);
  if(path==null)throw new FileNotFoundException("未找到 "+name+"，请点击「路径」手动选择程序。");
  return path;
 }
 public static void Settings(Window owner){
  var win=new Window{Owner=owner,Title="本机工具路径",Width=560,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner};
  var stack=new StackPanel{Margin=new Thickness(16)};win.Content=stack;
  stack.Children.Add(new TextBlock{Text="只选择可信的本机程序。手动路径仅保存在当前 Windows 用户目录。",TextWrapping=TextWrapping.Wrap});
  foreach(string name in new[]{"codex.exe","UV4.exe"}){
   stack.Children.Add(new TextBlock{Text=name,Margin=new Thickness(0,12,0,3)});
   var field=new TextBox{IsReadOnly=true,Padding=new Thickness(5),HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
   stack.Children.Add(field);
   Action update=()=>field.Text=(File.Exists(Pref(name))?"手动  ":"自动  ")+(Find(name)??"未找到");
   update();
   var bar=new StackPanel{Orientation=Orientation.Horizontal};stack.Children.Add(bar);
   var choose=new Button{Content="选择程序…",Padding=new Thickness(8,4,8,4)};
   var reset=new Button{Content="恢复自动查找",Padding=choose.Padding};
   bar.Children.Add(choose);bar.Children.Add(reset);
   choose.Click+=delegate{
    var picker=new Microsoft.Win32.OpenFileDialog{Filter=name+"|"+name};
    if(picker.ShowDialog(win)!=true)return;
    try{
     if(Valid(picker.FileName,name)==null)throw new Exception("请选择本机的 "+name);
     Directory.CreateDirectory(Path.GetDirectoryName(Pref(name)));
     File.WriteAllText(Pref(name),picker.FileName);update();
    }catch(Exception e){MessageBox.Show(win,e.Message);}
   };
   reset.Click+=delegate{try{File.Delete(Pref(name));update();}catch(Exception e){MessageBox.Show(win,e.Message);}};
  }
  stack.Children.Add(new TextBlock{Text="更改后重新打开侧栏，让模型列表和对话使用新的路径。",Margin=new Thickness(0,12,0,0)});
  win.ShowDialog();
 }
}
