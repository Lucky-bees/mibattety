using System;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;

partial class Mibattety {
 [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(int flags,out uint paths,out uint modes);
 [DllImport("user32.dll")] static extern int QueryDisplayConfig(int flags,ref uint paths,[Out] byte[] p,ref uint modes,[Out] byte[] m,IntPtr topology);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettings(string name,int mode,[In,Out] byte[] dm);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int ChangeDisplaySettings(byte[] dm,int flags);
 [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus([Out] byte[] status);
 static int Target(int ac){return ac==0?60:ac==1?120:0;}
 static int Power(){byte[] b=new byte[12];return GetSystemPowerStatus(b)?Target(b[0]):0;}
 static int Current(){
  uint n,k;
  if(GetDisplayConfigBufferSizes(2,out n,out k)!=0 || n==0 || k==0)return 0;
  byte[] paths=new byte[72*n], modes=new byte[64*k];
  if(QueryDisplayConfig(2,ref n,paths,ref k,modes,IntPtr.Zero)!=0 || n!=1)return 0;
  // DISPLAYCONFIG_PATH_INFO.targetInfo.outputTechnology: LVDS, embedded DP/UDI, internal
  uint tech=BitConverter.ToUInt32(paths,36);
  if(tech!=6 && tech!=11 && tech!=13 && tech!=0x80000000)return 0;
  byte[] d=Mode(0);
  if(!EnumDisplaySettings(null,-1,d) || BitConverter.ToInt32(d,172)!=3120 || BitConverter.ToInt32(d,176)!=2080)return 0;
  int hz=BitConverter.ToInt32(d,184);
  return hz==60 || hz==120?hz:0;
 }
 static byte[] Mode(int hz){
  byte[] d=new byte[220];d[68]=220;
  // DEVMODEW: request only DM_DISPLAYFREQUENCY
  BitConverter.GetBytes(0x400000).CopyTo(d,72);
  BitConverter.GetBytes(hz).CopyTo(d,184);return d;
 }
 static int Test(int hz){return ChangeDisplaySettings(Mode(hz),2);}

 [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root,out IntPtr ptr);
 [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
 [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr root,ref Guid plan,ref Guid group,ref Guid setting,out int value);
 [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr root,ref Guid plan,ref Guid group,ref Guid setting,int value);
 [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root,ref Guid plan);
 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr i);
 [DllImport("dwmapi.dll")] static extern int DwmGetColorizationColor(out uint c,out bool opaque);
 static Guid Plan(){
  IntPtr p;if(PowerGetActiveScheme(IntPtr.Zero,out p)!=0)throw new Exception("无法读取电源计划");
  try{return (Guid)Marshal.PtrToStructure(p,typeof(Guid));}finally{LocalFree(p);}
 }
 static int Bright(int level=-1){
  string name=level<0?"WmiMonitorBrightness":"WmiMonitorBrightnessMethods";
  using(var q=new ManagementObjectSearcher(@"root\wmi","SELECT * FROM "+name+" WHERE Active=True"))
  using(var rows=q.Get()){
   foreach(ManagementObject o in rows)using(o){
    if(level<0)return Convert.ToInt32(o["CurrentBrightness"]);
    if(Convert.ToUInt32(o.InvokeMethod("WmiSetBrightness",new object[]{(uint)0,(byte)level}))==0)return level;
   }
  }
  throw new Exception("无法控制内屏亮度");
 }

 // Preferences are durable. Temporary state (e.g. original brightness) is separate.
 const string config=@"Software\mibattety";
 const string autostart=@"Software\Microsoft\Windows\CurrentVersion\Run";
 const string autoName="mibattety";
 static string Exe { get {return System.Reflection.Assembly.GetExecutingAssembly().Location;} }
 static int Pref(string name,int fallback){
  try {object v=Registry.GetValue(@"HKEY_CURRENT_USER\"+config,name,null);if(v is int)return (int)v;}catch{}
  return fallback;
 }
 static string ProfilePath {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"mibattety","profile.txt");}}
 sealed class Profile {
  public Guid plan;
  public int flags;
  public int[] fields;
  public static Profile Parse(string text){
   if(string.IsNullOrEmpty(text))return null;
   string[] p=text.Trim().Split('|');int f;Guid id;
   if(p.Length!=4 || p[0]!="1" || !Guid.TryParse(p[1],out id) || !int.TryParse(p[2],out f) || (f&~23)!=0)return null;
   var vals=p[3].Split(',');if(vals.Length!=6)return null;
   int[] fields=new int[6];
   for(int i=0;i<6;i++)if(!int.TryParse(vals[i],out fields[i]) || fields[i]<-1 || (i<2 && fields[i]>2))return null;
   return new Profile{plan=id,flags=f,fields=fields};
  }
  public static Profile Read(){
   Profile p=null;
   try{p=Parse(Registry.GetValue(@"HKEY_CURRENT_USER\"+config,"Profile",null) as string);}catch{}
   if(p==null)try{p=Parse(File.ReadAllText(ProfilePath));}catch{}
   return p;
  }
  public void Store(RegistryKey key){
   var copy=new int[6];Array.Copy(fields,copy,6);
   string state="1|"+plan+"|"+flags+"|"+string.Join(",",copy);
   if(Parse(state)==null)throw new Exception("设置校验未通过");
   key.SetValue("Profile",state,RegistryValueKind.String);
   if((string)key.GetValue("Profile")!=state)throw new Exception("未能保存设置");
   try{
    string file=ProfilePath,temp=file+".tmp";
    Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(temp,state);
    if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 static int Flags(){
  Profile p=Profile.Read();
  if(p!=null)return p.flags;
  try{
   object old=Registry.GetValue(@"HKEY_CURRENT_USER\Software\BookPower14\V3","Flags",null);
   if(old is int)return (int)old&23;
  }catch{}
  return 7;
 }
 static void ResumePreferences(){
  Guid plan=Plan();int[] live=ReadOptions(plan);
  Profile p=Profile.Read();
  if(p==null){
   using(var k=Registry.CurrentUser.CreateSubKey(config))
   using(var old=Registry.CurrentUser.OpenSubKey(@"Software\BookPower14\V3")){
    if(old!=null){
     object b=old.GetValue(HistoryKey(plan));if(b is string)k.SetValue(HistoryKey(plan),b);
     object v=old.GetValue("Brightness");if(v is int)k.SetValue("Brightness",v);
    }
    p=new Profile{plan=plan,fields=live,flags=Flags()};p.Store(k);
   }
  }
  if(p.plan!=plan)return;
  int[] target=(int[])live.Clone();bool changed=false;
  for(int i=0;i<8;i++){
   if(live[i]<0)continue;
   if(i<6 && p.fields[i]>=0)target[i]=p.fields[i];
   if(i==6 && (p.flags&4)!=0)target[i]=Math.Max(60,live[i]);
   if(i==7 && (p.flags&16)!=0)target[i]=Math.Max(75,live[i]);
   if(target[i]!=live[i])changed=true;
  }
  if(changed)Commit(plan,live,target,p.flags);
 }

 static string[] modes={"最佳能效","平衡","最佳性能"};
 static Guid[] ids={new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a"),Guid.Empty,new Guid("ded574b5-45a0-4f42-8737-46345c09c238")};
 [DllImport("powrprof.dll")] static extern uint PowerGetUserConfiguredACPowerMode(out Guid id);
 [DllImport("powrprof.dll")] static extern uint PowerGetUserConfiguredDCPowerMode(out Guid id);
 [DllImport("powrprof.dll")] static extern uint PowerSetUserConfiguredACPowerMode(ref Guid id);
 [DllImport("powrprof.dll")] static extern uint PowerSetUserConfiguredDCPowerMode(ref Guid id);
 [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root,ref Guid plan,ref Guid group,ref Guid key,out int value);
 [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr root,ref Guid plan,ref Guid group,ref Guid key,int value);
 static string[] groupIds={"7516b95f-f776-4464-8c53-06167f40cc99","238c9fa8-0aad-41ed-83f4-97be242c8f20","de830923-a562-41af-a086-e3a2c6bad2da","54533251-82be-4824-96c1-47b60b740d00"};
 static string[] optionIds={"3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e","29f6c1db-86da-48c5-9fdb-f2b67b1f44da","e69653ca-cf7f-4f05-aa73-cb833fa90ad4","36687f9e-e3a5-4dbf-b1dc-15eb381c6863"};
 static string[] labels={"插电模式","电池模式","插电熄屏","电池熄屏","插电睡眠","电池睡眠","节能阈值","能效偏好"};
 // Fields 0/1 are Windows power modes. 2..5 are AC/DC screen and sleep seconds. 6/7 are DC only.
 static int Option(Guid plan,int i,int write=-1){
  uint code;int val;
  if(i<2){
   Guid id;
   try{
    if(write>=0){
     id=ids[write];code=i==0?PowerSetUserConfiguredACPowerMode(ref id):PowerSetUserConfiguredDCPowerMode(ref id);
     if(code!=0)throw new Exception(labels[i]+"写入失败 ("+code+")");
    }
    code=i==0?PowerGetUserConfiguredACPowerMode(out id):PowerGetUserConfiguredDCPowerMode(out id);
    val=Array.IndexOf(ids,id);
   }catch(EntryPointNotFoundException){if(write<0)return -1;throw;}
  }else{
   int j=i<6?(i-2)/2:i-4;Guid g=new Guid(groupIds[j]),k=new Guid(optionIds[j]);
   bool ac=i==2 || i==4;
   if(write>=0){
    code=ac?PowerWriteACValueIndex(IntPtr.Zero,ref plan,ref g,ref k,write):PowerWriteDCValueIndex(IntPtr.Zero,ref plan,ref g,ref k,write);
    if(code!=0)throw new Exception(labels[i]+"写入失败 ("+code+")");
   }
   code=ac?PowerReadACValueIndex(IntPtr.Zero,ref plan,ref g,ref k,out val):PowerReadDCValueIndex(IntPtr.Zero,ref plan,ref g,ref k,out val);
  }
  if(write>=0 && (code!=0 || val!=write))throw new Exception(labels[i]+"未通过系统回读校验");
  return code==0?val:-1;
 }
 static int[] ReadOptions(Guid plan){
  int[] v=new int[8];for(int i=0;i<v.Length;i++)v[i]=Option(plan,i);return v;
 }
 // Only restore values still owned by this program. A new manual Windows change wins.
 class History {
  public int[] before=new int[8],after=new int[8];
  public History(string data){
   var parts=(data??"").Split(',');
   for(int i=0;i<8;i++){
    before[i]=after[i]=-1;
    int a,b;
    int limit=i<2?2:i>=6?100:int.MaxValue;
    if(parts.Length==16 && int.TryParse(parts[i].Trim(),out a) && int.TryParse(parts[i+8].Trim(),out b)
        && a>=0 && b>=0 && a<=limit && b<=limit){before[i]=a;after[i]=b;}
   }
  }
  public int Original(int i,int current){return current==after[i] && before[i]>=0?before[i]:current;}
  public void Track(int i,int current,int target){
   int original=Original(i,current);
   before[i]=target==original?-1:original;
   after[i]=target==original?-1:target;
  }
  public override string ToString(){return string.Join(",",before)+","+string.Join(",",after);}
 }
 static string HistoryKey(Guid plan){return "Backup-"+plan.ToString();}
 static History Backup(Guid plan){return new History(Registry.GetValue(@"HKEY_CURRENT_USER\"+config,HistoryKey(plan),null) as string);}
 static void RefreshPlan(Guid plan){
  if(Plan()!=plan || PowerSetActiveScheme(IntPtr.Zero,ref plan)!=0)throw new Exception("当前电源计划已改变或未能刷新");
 }
 static void Commit(Guid plan,int[] loaded,int[] desired,int flags){
  if(plan!=Plan())throw new Exception("电源计划已改变，请重新打开面板");
  var live=ReadOptions(plan);
  var b=Backup(plan);string backup=b.ToString();
  bool[] touched=new bool[8];bool refresh=false;
  for(int i=0;i<8;i++){
   if(live[i]!=loaded[i])throw new Exception(labels[i]+"已在外部更改，请重新打开面板");
   b.Track(i,live[i],desired[i]);
  }
  using(var reg=Registry.CurrentUser.CreateSubKey(config)){
   string key=HistoryKey(plan);
   reg.SetValue(key,b.ToString());
   try{
    // Activate the plan before writing user power modes.
    for(int j=0;j<8;j++){
     int i=(j+2)%8;
     if(j==6 && refresh)RefreshPlan(plan);
     if(live[i]==desired[i] || live[i]<0 || desired[i]<0)continue;
     if(plan!=Plan())throw new Exception("电源计划已改变");
     touched[i]=true;refresh|=i>=2;
     Option(plan,i,desired[i]);
    }
    for(int i=0;i<8;i++)if(touched[i] && Option(plan,i)!=desired[i])throw new Exception(labels[i]+"未生效");
    new Profile{plan=plan,fields=desired,flags=flags}.Store(reg);
   }catch(Exception e){
    bool failed=false;
    for(int j=0;j<8;j++){
     int i=(j+2)%8;
     try{
      if(j==6 && refresh && Plan()==plan)RefreshPlan(plan);
      if(touched[i] && Option(plan,i)==desired[i])Option(plan,i,live[i]);
     }catch{failed=true;}
    }
    if(!failed)reg.SetValue(key,backup);
    throw new Exception(e.Message+(failed?"。部分设置未能恢复，请检查 Windows 设置。":"。未保存这次修改。"));
   }
  }
 }
}
