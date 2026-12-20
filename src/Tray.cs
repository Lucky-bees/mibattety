using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Reflection;
[assembly:AssemblyFileVersion("1.0.0.0")]
[assembly:AssemblyVersion("1.0.0.0")]
[assembly:AssemblyInformationalVersion("1.0")]
[assembly:AssemblyCopyright("Copyright (c) 2026 Lucky-bees")]
[assembly:AssemblyProduct("mibattety")]
[assembly:AssemblyTitle("mibattety")]

partial class Mibattety {
 const string host="mibattety.Tray.3120.v3", title="mibattety";
 const int Notify=0x8101,OpenPanel=0x8102,Refresh=0x8103;
 const uint TIMER=0x113;
 static IntPtr handle,orig,icon;
 static uint taskbar;
 static bool testing,forceCheck,ending;
 static int lastSource,oldHz,lastSet,mask;
 static string warning="";
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct TrayData {
  public int size; public IntPtr hwnd; public uint uid,flags,msg; public IntPtr hicon;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string tip;
  public uint state,stateMask;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string info;
  public uint version;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)] public string heading;
  public uint infoFlags;public Guid id;public IntPtr balloon;
 }
 delegate IntPtr Handler(IntPtr h,uint m,IntPtr a,IntPtr b);
 static Handler handler=Dispatch;
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateWindowEx(int ex,string cls,string name,uint style,int x,int y,int width,int height,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr param);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SetWindowLongPtr(IntPtr h,int index,Handler fn);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CallWindowProc(IntPtr prev,IntPtr h,uint m,IntPtr a,IntPtr b);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string title);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool PostMessage(IntPtr h,int msg,IntPtr a,IntPtr b);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport("user32.dll")] static extern void PostQuitMessage(int code);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetMessage(IntPtr msg,IntPtr h,int low,int high);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr DispatchMessage(IntPtr msg);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
 [DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h,IntPtr id,uint ms,IntPtr cb);
 [DllImport("user32.dll")] static extern bool KillTimer(IntPtr h,IntPtr id);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="MessageBoxW")] static extern int Alert(IntPtr h,string message,string heading,uint flags);
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern bool Shell_NotifyIcon(uint action,ref TrayData data);
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern uint ExtractIconEx(string path,int idx,IntPtr large,out IntPtr small,uint count);
 [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool AppendMenu(IntPtr h,uint flags,int id,string name);
 [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr h);
 [DllImport("user32.dll")] static extern bool GetCursorPos(out long xy);
 [DllImport("user32.dll")] static extern int TrackPopupMenu(IntPtr menu,int flags,int x,int y,int reserved,IntPtr hwnd,IntPtr rect);
 static IntPtr Tray(){return FindWindow("Static",host);}
 static bool Signal(int msg){IntPtr h=Tray();return h!=IntPtr.Zero && PostMessage(h,msg,IntPtr.Zero,IntPtr.Zero);}
 static void Open(){
  IntPtr w=FindWindow(null,title);
  if(w!=IntPtr.Zero){ShowWindowAsync(w,9);SetForegroundWindow(w);return;}
  Process.Start(new ProcessStartInfo(Exe,"/panel"){UseShellExecute=false}).Dispose();
 }
 static void Icon(uint op){
  if(testing)return;
  var data=new TrayData();data.size=Marshal.SizeOf(data);data.uid=1;data.hwnd=handle;
  data.flags=7;data.hicon=icon;data.msg=Notify;
  data.tip="mibattety · "+(warning!=""?warning:mask==0?"待机":Power()==60?"电池供电":"已接通电源");
  if(warning!="" && warning!=lastWarning && op==1){data.flags|=16;data.heading="mibattety";data.info=warning;data.infoFlags=2;}
  lastWarning=warning;
  if(!Shell_NotifyIcon(op,ref data) && op==1)Shell_NotifyIcon(0,ref data);
 }
 static string lastWarning="";
 static void Adjust(bool reread,bool shuttingDown){
  if(testing)return;
  int next=shuttingDown?0:reread?Math.Max(0,Flags()):mask;
  int p=Power(),hz=Current();warning="";
  if(reread && lastSource==0 && (p==0 || hz==0) && !shuttingDown)SetTimer(handle,(IntPtr)1,3500,IntPtr.Zero);
  if((next&1)==0){
   if(oldHz!=0 && hz==lastSet && hz!=oldHz){
    if(Test(oldHz)!=0 || ChangeDisplaySettings(Mode(oldHz),0)!=0)warning="刷新率未恢复，请检查显示设置";
    else oldHz=lastSet=0;
   }else if(hz!=0)oldHz=lastSet=0;
   else if(oldHz!=0)warning="请断开外屏后恢复刷新率";
  }else if(hz!=0 && p!=0 && p!=hz && (reread || forceCheck || lastSource!=p)){
   if(Test(p)==0 && Power()==p && ChangeDisplaySettings(Mode(p),0)==0){
    if(oldHz==0)oldHz=hz;lastSet=p;
   }else warning="刷新率切换失败，请检查高级显示设置";
  }
  try{
   int origLight=Pref("Brightness",-1);
   if(origLight>=0 && ((next&2)==0 || p==120)){
    if(origLight<=100 && Bright()==40)Bright(origLight);
    using(var r=Registry.CurrentUser.CreateSubKey(config))r.DeleteValue("Brightness",false);
   }else if(p==60 && (next&2)!=0 && hz!=0 && origLight<0 && (lastSource!=60 || (mask&2)==0)){
    int v=Bright();if(v>40){
     using(var r=Registry.CurrentUser.CreateSubKey(config))r.SetValue("Brightness",v);
     Bright(40);
    }
   }
  }catch{warning="内屏亮度暂不可用，请检查显示设置";}
  mask=next;lastSource=hz==0?0:p;forceCheck=false;
  if(!shuttingDown)Icon(1);
 }
 static void Stop(){
  if(ending)return;
  ending=true;
  if(!testing){
   var w=FindWindow(null,title);
   if(w!=IntPtr.Zero)PostMessage(w,0x10,IntPtr.Zero,IntPtr.Zero);
   Adjust(false,true);
  }
  Icon(2);PostQuitMessage(0);
 }
 static void Context(){
  IntPtr m=CreatePopupMenu();
  string cmd="\""+Exe+"\" /tray";
  bool enabled=cmd.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\"+autostart,autoName,null));
  AppendMenu(m,0,1,"打开 mibattety");
  AppendMenu(m,enabled?8u:0u,2,"开机自启");
  AppendMenu(m,0,3,"Windows 电源设置");
  AppendMenu(m,0,4,"高级显示设置");
  AppendMenu(m,0x800,0,null);
  AppendMenu(m,0,5,"退出托盘（保留电源设置）");
  long xy;GetCursorPos(out xy);SetForegroundWindow(handle);
  int n=TrackPopupMenu(m,0x182,(int)xy,(int)(xy>>32),0,handle,IntPtr.Zero);
  DestroyMenu(m);PostMessage(handle,0,IntPtr.Zero,IntPtr.Zero);
  if(n==1)Open();
  if(n==2)using(var k=Registry.CurrentUser.CreateSubKey(autostart)){
   if(enabled)k.DeleteValue(autoName,false);else k.SetValue(autoName,cmd);
  }
  if(n==3 || n==4)Process.Start(n==3?"ms-settings:powersleep":"ms-settings:display-advanced");
  if(n==5)Stop();
 }
 static IntPtr Dispatch(IntPtr h,uint m,IntPtr a,IntPtr b){
  try{
   if(m==taskbar && taskbar!=0){Icon(0);return IntPtr.Zero;}
   if(m==Notify && !testing){
    if((int)b==0x202)Open();else if((int)b==0x205)Context();
    return IntPtr.Zero;
   }
   if(m==OpenPanel && !testing){Open();return IntPtr.Zero;}
   if(m==Refresh){Adjust(true,false);return IntPtr.Zero;}
   if(m==0x16 && a!=IntPtr.Zero){ending=true;Icon(2);PostQuitMessage(0);return IntPtr.Zero;}if(m==0x10){Stop();return IntPtr.Zero;}
   if(m==0x11)return new IntPtr(1);
   if(m==0x218 || m==0x7e){
    if(m==0x7e || (int)a==18 || (int)a==7)forceCheck=true;
    SetTimer(h,(IntPtr)1,850,IntPtr.Zero);return new IntPtr(1);
   }
   if(m==TIMER){
    KillTimer(h,a);
    if((int)a==2 && testing)Stop();else Adjust(false,false);
    return IntPtr.Zero;
   }
  }catch(Exception e){Alert(h,e.Message,"mibattety",48);}
  return CallWindowProc(orig,h,m,a,b);
 }
 static void RunTray(bool hidden){
  bool first;
  using(var mutex=new Mutex(true,testing?@"Local\mibattetyBench.3120":@"Local\XiaomiBookRefresh_3120_v1",out first)){
   if(!first){
    if(!hidden && !Signal(OpenPanel))Alert(IntPtr.Zero,"请先从托盘退出旧版续航助手。","mibattety",48);
    return;
   }
   handle=CreateWindowEx(0x80,"STATIC",testing?host+".bench":host,0x80000000,0,0,0,0,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
   if(handle==IntPtr.Zero)throw new Exception("无法创建托盘窗口");
   orig=SetWindowLongPtr(handle,-4,handler);
   if(orig==IntPtr.Zero)throw new Exception("无法接收电源通知");
   taskbar=RegisterWindowMessage("TaskbarCreated");
   ExtractIconEx(Exe,0,IntPtr.Zero,out icon,1);
   Icon(0);string issue="";if(!testing)try{ResumePreferences();}catch(Exception e){issue=e.Message;}Adjust(true,false);if(issue!=""){warning="设置恢复异常，请打开面板检查。";Icon(1);}
   if(!hidden)Open();
   if(testing)SetTimer(handle,(IntPtr)2,10000,IntPtr.Zero);
   var buffer=Marshal.AllocHGlobal(96);
   try{while(GetMessage(buffer,IntPtr.Zero,0,0)>0)DispatchMessage(buffer);}
   finally{Marshal.FreeHGlobal(buffer);if(icon!=IntPtr.Zero)DestroyIcon(icon);}
  }
 }
 [STAThread] static void Main(string[] args){
  try{
   string arg=args.Length==0?"":args[0];
   if(arg=="/panel" || arg=="/preview" || arg=="/light" || arg=="/check" || arg=="/scan" || arg=="/uitest"){Panel(args);return;}
   testing=arg=="/bench";
   RunTray(arg=="/tray" || testing);
  }catch(Exception e){if(args.Length==2)File.WriteAllText(args[1]+".error",e.ToString());else Alert(IntPtr.Zero,e.Message,"mibattety",48);}
 }
}
