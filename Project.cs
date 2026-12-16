using System;
using System.Linq;
using System.Xml.Linq;
using System.Text;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using Map=System.Collections.Generic.Dictionary<string,object>;

class Source {
 public string PathName,Text; byte[] original;Encoding enc;int skip;
 public Source(string path){
  PathName=path;
  if(new FileInfo(path).Length>4000000)throw new Exception("文件过大");
  original=File.ReadAllBytes(path);
  enc=new UTF8Encoding(false,true);
  if(original.Take(3).SequenceEqual(new byte[]{239,187,191}))skip=3;
  try{Text=enc.GetString(original,skip,original.Length-skip);}
  catch(DecoderFallbackException){enc=Encoding.GetEncoding(936,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback);Text=enc.GetString(original);}
  if(Text.Contains('\0')||!Bytes(Text).SequenceEqual(original))throw new Exception("无法无损读取编码。");
 }
 byte[] Bytes(string text){return original.Take(skip).Concat(enc.GetBytes(text)).ToArray();}
 public string Apply(IEnumerable<object> changes,out string diff){
  var blocks=new SortedDictionary<int,Tuple<string,string>>();
  var preview=new StringBuilder();
  foreach(Map row in changes){
   var old=Server.Str(row,"before").Replace("\r\n","\n");var replacement=Server.Str(row,"after").Replace("\r\n","\n");
   if(Text.Contains("\r\n")){old=old.Replace("\n","\r\n");replacement=replacement.Replace("\n","\r\n");}
   if(old==replacement)continue;
   var at=Text.IndexOf(old,StringComparison.Ordinal);
   if(old.Length==0||at<0||Text.LastIndexOf(old,StringComparison.Ordinal)!=at||blocks.ContainsKey(at))throw new Exception("原文无法唯一定位，请重新生成，增加上下文。");
   blocks.Add(at,Tuple.Create(old,replacement));
  }
  int pos=0;var sb=new StringBuilder();
  foreach(var pair in blocks){
   var old=pair.Value.Item1;var replacement=pair.Value.Item2;
   if(pair.Key<pos)throw new Exception("修改范围重叠，请重新生成。");
   sb.Append(Text,pos,pair.Key-pos).Append(replacement);pos=pair.Key+old.Length;
   preview.AppendLine("@@ 第 "+(1+Text.Take(pair.Key).Count(c=>c=='\n'))+" 行 @@");
   foreach(var line in old.Split('\n'))preview.AppendLine("- "+line.TrimEnd('\r'));
   foreach(var line in replacement.Split('\n'))preview.AppendLine("+ "+line.TrimEnd('\r'));
  }
  diff=preview.ToString();return sb.Append(Text.Substring(pos)).ToString();
 }
 public string Save(string text){
  var bytes=Bytes(text);
  if(!enc.GetString(bytes,skip,bytes.Length-skip).Equals(text))throw new Exception("原文件编码不能表示修改后的内容。");
  var tmp=PathName+"."+Guid.NewGuid().ToString("N")+".tmp";
  var bak=PathName+"."+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".bak";
  try{
   File.WriteAllBytes(tmp,bytes);
   if(!File.ReadAllBytes(PathName).SequenceEqual(original))throw new Exception("磁盘文件已变化，修改已取消。请重新生成。");
   File.Replace(tmp,PathName,bak);return bak;
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
}
class Project {
 public string PathName,Root;public XElement[] Targets;
 public Project(string path){
  PathName=Path.GetFullPath(path);Root=Path.GetDirectoryName(PathName);
  Targets=XDocument.Load(PathName).Descendants("Target").Where(x=>x.Element("TargetName")!=null).ToArray();
  if(Targets.Length==0)throw new Exception("没有找到 Keil Target。");
 }
 public string[] Files(int index){
  var t=Targets[index];var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var dirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase){Root};
  foreach(var f in t.Descendants("FilePath")){
   var path=Path.GetFullPath(Path.Combine(Root,f.Value.Trim()));
   if(File.Exists(path)&&IsSource(path)){files.Add(path);dirs.Add(Path.GetDirectoryName(path));}
  }
  foreach(var d in t.Descendants("IncludePath").SelectMany(x=>x.Value.Split(';'))){
   if(d.Trim()!="")dirs.Add(Path.Combine(Root,d.Trim().Trim('"')));
  }
  foreach(var dir in dirs)try{if(Directory.Exists(dir))foreach(var h in Directory.EnumerateFiles(dir,"*.h"))files.Add(Path.GetFullPath(h));}catch(UnauthorizedAccessException){}
  return files.OrderBy(x=>Path.GetFileName(x)).ToArray();
 }
 static bool IsSource(string f){return new[]{".c",".h",".a51",".asm",".cpp",".hpp",".s",".inc",".h51"}.Contains(Path.GetExtension(f).ToLowerInvariant());}
 public string Hooks(int i){
  var commands=new List<string>();
  foreach(var flag in Targets[i].Descendants().Where(x=>x.Name.LocalName.StartsWith("RunUserProg")&&x.Value=="1"))
   commands.Add(flag.Parent.Name+"  "+(string)flag.Parent.Element(flag.Name.LocalName.Substring(3)+"Name"));
  return string.Join("\n",commands);
 }
 public string Build(int i){
  string name=Targets[i].Element("TargetName").Value;
  if(name.Contains("\""))throw new Exception("Target 名称含引号。");
  var log=Path.Combine(Path.GetTempPath(),"keil-"+Guid.NewGuid().ToString("N")+".log");
  var start=new ProcessStartInfo(ToolPaths.Require("UV4.exe"),"-b \""+PathName+"\" -t \""+name+"\" -o \""+log+"\""){WorkingDirectory=Root,UseShellExecute=false,WindowStyle=ProcessWindowStyle.Hidden};
  using(var p=Process.Start(start)){
   p.WaitForExit();
   if(!File.Exists(log))throw new Exception("Keil 未生成日志，退出码 "+p.ExitCode);
   var body=new Source(log).Text;File.Delete(log);
   return name+"  ·  退出码 "+p.ExitCode+"\n"+body;
  }
 }
}

