using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Threading;
partial class Mibattety {

 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct ProcEntry {
  public uint size,cnt,id; public IntPtr heap;public uint module,threads,parent;public int priority;public uint flags;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string file;
 }
 [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32First(IntPtr ss,ref ProcEntry e);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32Next(IntPtr ss,ref ProcEntry e);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int id);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint cmd);
 [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int i);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextLength(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Bounds r);
 struct Bounds{public int x,y,x2,y2;}
 delegate bool Each(IntPtr h,IntPtr arg);
 [DllImport("user32.dll")] static extern bool EnumWindows(Each fn,IntPtr arg);

 // Discovery is only run by the UI on request. StartupApproved stores disabled entries too.
 const string explorer=@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
 class StartupSet {
  public readonly HashSet<string> files=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  public readonly HashSet<string> dirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  public readonly HashSet<string> packages=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  public void Add(string raw){
   if(string.IsNullOrWhiteSpace(raw))return;
   string s=Environment.ExpandEnvironmentVariables(raw).Trim().TrimStart('"');
   int cut=s.IndexOf(".exe",StringComparison.OrdinalIgnoreCase);
   if(cut<0)return;
   s=s.Substring(0,cut+4);
   try{
    if(!Path.IsPathRooted(s)){files.Add(Path.GetFileName(s));return;}
    s=Path.GetFullPath(s);files.Add(s);
    string dir=Path.GetDirectoryName(s);
    if(!string.IsNullOrWhiteSpace(dir) && dir.Length>4 && dir!=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) && dir!=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) && dir!=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) && dir!=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) && dir!=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) && !dir.EndsWith(@"\Downloads",StringComparison.OrdinalIgnoreCase))dirs.Add(dir+"\\");
   }catch(ArgumentException){}
  }
  public bool Matches(string path){
   if(files.Contains(path)||files.Contains(Path.GetFileName(path)))return true;
   foreach(string d in dirs)if(path.StartsWith(d,StringComparison.OrdinalIgnoreCase))return true;
   foreach(string p in packages)if(path.IndexOf("\\"+p+"_",StringComparison.OrdinalIgnoreCase)>=0)return true;
   return false;
  }
  static bool Enabled(RegistryKey machine,string group,string name){
   foreach(var root in new[]{Registry.CurrentUser,machine}){
    using(var k=root.OpenSubKey(explorer+group)){
     byte[] data=k==null?null:k.GetValue(name) as byte[];
     if(data!=null && data.Length>0)return (data[0]&1)==0;
    }
   }
   return true;
  }
  void RunKeys(RegistryKey root,bool x86){
   using(var key=root.OpenSubKey(@"Software\"+(x86?@"WOW6432Node\":"")+@"Microsoft\Windows\CurrentVersion\Run")){
    if(key==null)return;
    foreach(string name in key.GetValueNames())if(Enabled(root,x86?"Run32":"Run",name))Add(key.GetValue(name) as string);
   }
  }
  void Folder(Environment.SpecialFolder location,RegistryKey root){
   string dir=Environment.GetFolderPath(location);
   if(!Directory.Exists(dir))return;
   foreach(string path in Directory.GetFiles(dir)){
    if(!Enabled(root,"StartupFolder",Path.GetFileName(path)))continue;
    if(path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)){
     dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
     dynamic link=shell.CreateShortcut(path);Add((string)link.TargetPath);
    }else Add(path);
   }
  }
  void Tasks(dynamic folder){
   foreach(dynamic task in folder.GetTasks(1)){
    if(!task.Enabled)continue;
    dynamic def=task.Definition;
    bool startup=false;
    foreach(dynamic t in def.Triggers)if(t.Enabled && (t.Type==8 || t.Type==9)){startup=true;break;}
    if(startup)foreach(dynamic action in def.Actions)if(action.Type==0)Add((string)action.Path);
   }
   foreach(dynamic sub in folder.GetFolders(0)){
    if(string.Equals((string)sub.Path,@"\Microsoft",StringComparison.OrdinalIgnoreCase))continue;
    try{Tasks(sub);}catch(UnauthorizedAccessException){}
   }
  }
  void Packages(){
   using(var root=Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData")){
    if(root==null)return;
    foreach(string family in root.GetSubKeyNames()){
     int p=family.LastIndexOf('_');if(p<=0)continue;
     try{using(var key=root.OpenSubKey(family)){
      if(key==null)continue;
      foreach(string item in key.GetSubKeyNames())using(var entry=key.OpenSubKey(item)){
       if(entry==null)continue;
       object state=entry.GetValue("State");
       if(state is int && ((int)state==2 || (int)state==4))packages.Add(family.Substring(0,p));
      }
     }}catch(UnauthorizedAccessException){packages.Add(family.Substring(0,p));}
    }
   }
  }
  void Services(){
   // Automatic service backends may launch an interactive status window at logon.
   using(var root=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services")){
    if(root==null)return;
    foreach(string name in root.GetSubKeyNames()){
     try{using(var key=root.OpenSubKey(name)){
      if(key==null || !object.Equals(key.GetValue("Start"),2))continue;
      string file=key.GetValue("ImagePath") as string;
      if(file!=null && file.IndexOf(".exe",StringComparison.OrdinalIgnoreCase)>=0)Add(file);
     }}catch(UnauthorizedAccessException){}
    }
   }
  }
  public void Load(){
   foreach(var root in new[]{Registry.CurrentUser,Registry.LocalMachine}){RunKeys(root,false);RunKeys(root,true);}
   Folder(Environment.SpecialFolder.Startup,Registry.CurrentUser);
   Folder(Environment.SpecialFolder.CommonStartup,Registry.LocalMachine);
   dynamic scheduler=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
   scheduler.Connect();Tasks(scheduler.GetFolder("\\"));
   Packages();Services();
   if(files.Count==0 && packages.Count==0)throw new Exception("未识别到自启项，已取消清理");
  }
 }
 static bool Infrastructure(string name,string path){
  if(path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\",StringComparison.OrdinalIgnoreCase))return true;
  string n="|"+name.ToLowerInvariant()+"|";
  const string skip="|mibattety|bookpower|bookpower3|explorer|shellexperiencehost|startmenuexperiencehost|textinputhost|applicationframehost|securityhealthsystray|securityhealthservice|msmpeng|msedgewebview2|searchhost|runtimebroker|ctfmon|sihost|dwm|taskhostw|widgets|widgetservice|microsoftstartfeedprovider|windowsappframeworkhost|windowssecurity|windowsdefender|securityhealthsystray|smartscreen|msmpeng|nissrv|mpdefendercoreservice|mssecurityapp|wsc_proxy|sense|mssecsrv|vmware-vmx|vmmem|shellexperiencehost|dllhost|taskmgr|vboxheadless|ctfmon|wetype_renderer|wetype_server|nvidia share|nvcontainer|igcc|igfxem|windowsdefender|securityhealthhost|";
  if(skip.Contains(n)||string.Equals(path,Exe,StringComparison.OrdinalIgnoreCase))return true;
  string s=path.ToLowerInvariant();
  foreach(string pattern in new[]{@"\windows defender",@"\microsoft defender",@"\eset\",@"\avast software\",@"\bitdefender\",@"\symantec\",@"\360totalsecurity\",@"\crowdstrike\",@"\malwarebytes\",@"\tencent\wetype\",@"\windows security",@"\microsoft.sechealthui_",@"\windowsapps\microsoftwindows.",@"\windowsapps\microsoft.start",@"\antivirus\",@"\360safe\",@"\huorong\",@"\windows kits\",@"\intel\driver",@"\nvidia corporation\",@"\realtek\",@"\driverstore\",@"\kaspersky",@"\windowsapps\microsoft.windows.shellexperiencehost"})if(s.Contains(pattern))return true;
  return false;
 }

 static Dictionary<int,int> Parents(){
  var chain=new Dictionary<int,int>();
  IntPtr snapshot=CreateToolhelp32Snapshot(2,0);
  if(snapshot==(IntPtr)(-1))throw new Exception("不能确认自启子进程，已取消清理");
  try{
   ProcEntry e=new ProcEntry();e.size=(uint)Marshal.SizeOf(e);
   if(!Process32First(snapshot,ref e))throw new Exception("未能读取进程树");
   do{chain[(int)e.id]=(int)e.parent;}while(Process32Next(snapshot,ref e));
  }finally{CloseHandle(snapshot);}
  return chain;
 }
 // Only processes belonging to this interactive user are eligible. No elevation.
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool IsProcessCritical(IntPtr process,out bool critical);
 [DllImport("advapi32.dll",SetLastError=true)] static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
 static bool SafeUser(Process p){
  IntPtr tok;bool critical;
  if(!IsProcessCritical(p.Handle,out critical) || critical || !OpenProcessToken(p.Handle,8,out tok))return false;
  try{
   using(var candidate=new System.Security.Principal.WindowsIdentity(tok))
   using(var me=System.Security.Principal.WindowsIdentity.GetCurrent()){
    return !candidate.IsSystem && candidate.User!=null && candidate.User.Equals(me.User);
   }
  }finally{CloseHandle(tok);}
 }
 class AppTarget {
  public int pid; public long started; public string path,name,group; public bool hasWindow;
 }
 static bool BackgroundApp(string name){
  string known="|steam|epicgameslauncher|cloudmusic|qqmusic|spotify|kugou|kuwo|qq|qqnt|tim|wechat|weixin|chrome|msedge|firefox|zen|brave|opera|vivaldi|quark|feishu|discord|yuanbao|telegram|slack|ms-teams|teams|dingtalk|baidunetdisk|小米云服务|onedrive|dropbox|aliworkbench|bilibili|obsidian|eagle|tencentmeeting|wemeetapp|xiaoaiagent|wallpaper32|wallpaper64|pixpin|steamwebhelper|";
  return known.Contains("|"+name.ToLowerInvariant()+"|");
 }
 static string Group(AppTarget t){
  string file=t.name.ToLowerInvariant();
  if(file=="steamwebhelper" && t.path.IndexOf(@"\Steam\bin\",StringComparison.OrdinalIgnoreCase)>=0)return "steam";
  return t.name;
 }
 static bool SameProduct(AppTarget child,AppTarget parent){
  if(string.Equals(child.path,parent.path,StringComparison.OrdinalIgnoreCase))return true;
  string root=Path.GetDirectoryName(parent.path);
  if(root==null || root.Length<6 || !child.path.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase))return false;
  string n=child.name.ToLowerInvariant(),main=parent.name.ToLowerInvariant();
  return n.StartsWith(main) || n.Contains("helper") || n.Contains("renderer") || n.Contains("crash") || n.EndsWith("host") || n.EndsWith("appex") || n.EndsWith("reporter") || n.EndsWith("core");
 }
 static List<AppTarget> Candidates(){
  var startup=new StartupSet();startup.Load();
  var parents=Parents();var guards=new HashSet<int>();var all=new Dictionary<int,AppTarget>();
  int session;using(var me=Process.GetCurrentProcess())session=me.SessionId;
  foreach(var p in Process.GetProcesses())using(p){
   try{
    if(p.SessionId!=session || p.Id<=4)continue;
    string path=p.MainModule.FileName;
    if(string.IsNullOrEmpty(path) || Infrastructure(p.ProcessName,path))continue;
    if(startup.Matches(path)){guards.Add(p.Id);continue;}
    if(!SafeUser(p))continue;
    all[p.Id]=new AppTarget{pid=p.Id,path=path,name=p.ProcessName,started=p.StartTime.Ticks};
   }catch{continue;}
  }
  bool changed;
  do{
   changed=false;
   foreach(var pair in parents){
    AppTarget t;
    if(!guards.Contains(pair.Value) || !all.TryGetValue(pair.Key,out t))continue;
    string n=t.name.ToLowerInvariant();
    if(n.Contains("helper") || n.Contains("renderer") || n.Contains("crash") || n.EndsWith("host") || n.EndsWith("core") || n.EndsWith("appex"))changed|=guards.Add(t.pid);
   }
  }while(changed);
  foreach(int pid in guards)all.Remove(pid);
  EnumWindows(delegate(IntPtr h,IntPtr unused){
   int pid;GetWindowThreadProcessId(h,out pid);
   AppTarget t;if(!all.TryGetValue(pid,out t))return true;
   if((GetWindowLong(h,-20)&0x80)!=0 || GetWindowTextLength(h)==0)return true;
   // A tray application may own its form through an invisible, same-process
   // utility window. Do not discard that form as a separate dialog.
   IntPtr owner=GetWindow(h,4);
   if(owner!=IntPtr.Zero){
    int ownerId;GetWindowThreadProcessId(owner,out ownerId);
    if(ownerId!=pid || IsWindowVisible(owner))return true;
   }
   Bounds r;if(!GetWindowRect(h,out r))return true;
   if(!IsIconic(h) && (r.x2-r.x<160 || r.y2-r.y<80))return true;
   if(!IsWindowVisible(h) && (GetWindowLong(h,-16)&0x00C00000)==0 && (GetWindowLong(h,-20)&0x40000)==0 && (r.x2-r.x<350 || r.y2-r.y<210))return true;
   t.hasWindow=true;return true;
  },IntPtr.Zero);
  var apps=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var t in all.Values)if(t.hasWindow || BackgroundApp(t.name))apps[t.path]=Group(t);
  foreach(var t in all.Values){string g;if(apps.TryGetValue(t.path,out g))t.group=g;}
  do{
   changed=false;
   foreach(var t in all.Values){
    int parent;AppTarget par;
    if(t.group!=null || !parents.TryGetValue(t.pid,out parent) || !all.TryGetValue(parent,out par) || par.group==null)continue;
    if(t.started>=par.started && SameProduct(t,par)){t.group=par.group;changed=true;}
   }
  }while(changed);
  var list=new List<AppTarget>();
  foreach(var t in all.Values)if(t.group!=null)list.Add(t);
  list.Sort((a,b)=>b.hasWindow.CompareTo(a.hasWindow));
  return list;
 }
 static string Describe(List<AppTarget> list){
  var names=new SortedDictionary<string,int>(StringComparer.OrdinalIgnoreCase);
  foreach(var t in list){if(!names.ContainsKey(t.group))names[t.group]=0;names[t.group]++;}
  var rows=new List<string>();
  foreach(var kv in names)rows.Add(kv.Key+" × "+kv.Value);
  return rows.Count==0?"暂无可结束的应用":string.Join("、",rows);
 }
 // Hold the process handle, verify the creation time and path, and wait for exit.
 // We never expand the preview to include applications launched after the confirmation dialog was populated.
 static bool EndOne(AppTarget t){
  try{
   using(var p=Process.GetProcessById(t.pid)){
    int session;using(var me=Process.GetCurrentProcess())session=me.SessionId;
    IntPtr held=p.Handle;
    if(p.StartTime.Ticks!=t.started || !string.Equals(p.MainModule.FileName,t.path,StringComparison.OrdinalIgnoreCase) ||
       p.SessionId!=session || Infrastructure(p.ProcessName,t.path) || !SafeUser(p))return false;
    if(!p.HasExited)p.Kill();
    return p.WaitForExit(900);
   }
  }catch(ArgumentException){return true;}
   catch(InvalidOperationException){return false;}
   catch(System.ComponentModel.Win32Exception){return false;}
 }
 static string EndSelected(List<AppTarget> approved){
  // A new startup registration, path change, new user session or reused PID invalidates approval.
  var now=new Dictionary<int,AppTarget>();foreach(var t in Candidates())now[t.pid]=t;
  int count=0;var skipped=new SortedSet<string>();
  foreach(var t in approved){
   AppTarget cur;
   if(!now.TryGetValue(t.pid,out cur) || t.started!=cur.started || cur.path!=t.path || cur.group!=t.group){skipped.Add(t.group);continue;}
   if(EndOne(t))count++;else skipped.Add(t.group);
  }
  return "已确认退出 "+count+" 个进程"+(skipped.Count>0?"，跳过或无法结束 "+string.Join("、",skipped):"");
 }
}
