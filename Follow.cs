using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using WF=System.Windows.Forms;

partial class Assistant {
 [StructLayout(LayoutKind.Sequential)] struct RectPx{public int L,T,R,B;}
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out RectPx r);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,uint flags);
 string last="";
 internal static string Parse(string title){
  var m=Regex.Match(title,@"(?:[A-Za-z]:\\|\\\\)[^""<>|?*]*?\.uvprojx?(?=\s|$|\*)",RegexOptions.IgnoreCase);
  return m.Success?m.Value:"";
 }
 void Follow(){
  if(dialog||follow.IsChecked!=true){if(w.Topmost)w.Topmost=false;return;}
  IntPtr fg=GetForegroundWindow(),mine=new WindowInteropHelper(w).Handle;
  var procs=Process.GetProcessesByName("UV4");
  try{
   var proc=procs.Where(p=>p.MainWindowHandle!=IntPtr.Zero&&Parse(p.MainWindowTitle)!="").OrderByDescending(p=>p.MainWindowHandle==fg?2:p.MainWindowHandle==handle?1:0).FirstOrDefault();
   if(proc==null){
    w.Topmost=false;if(hidden){w.WindowState=WindowState.Normal;hidden=false;}return;
   }
   string path=Parse(proc.MainWindowTitle);
   if(!busy&&input.Text.Length==0&&File.Exists(path)&&!string.Equals(last,path,StringComparison.OrdinalIgnoreCase)){
    last=path;Load(path);
   }
   handle=proc.MainWindowHandle;
   if(IsIconic(handle)){
    if(w.WindowState==WindowState.Normal&&fg!=mine){hidden=true;w.WindowState=WindowState.Minimized;}return;
   }
   if(hidden){hidden=false;w.WindowState=WindowState.Normal;}
   w.Topmost=fg==handle||fg==mine;
   if(w.WindowState!=WindowState.Normal)return;
   RectPx r;if(!GetWindowRect(handle,out r))return;
   var area=WF.Screen.FromHandle(handle).WorkingArea;
   var scale=PresentationSource.FromVisual(w).CompositionTarget.TransformToDevice.M11;
   int width=(int)Math.Round(w.ActualWidth*scale),height=Math.Min(area.Height,Math.Max((int)(w.MinHeight*scale),r.B-r.T));
   int x=r.R+width<=area.Right?r.R:area.Right-width;
   int y=Math.Max(area.Top,Math.Min(r.T,area.Bottom-height));
   RectPx now;if(GetWindowRect(mine,out now)&&(Math.Abs(now.L-x)>2||Math.Abs(now.T-y)>2||Math.Abs(now.B-now.T-height)>2))
     SetWindowPos(mine,IntPtr.Zero,x,y,width,height,0x14);
  }finally{foreach(var p in procs)p.Dispose();}
 }
}
