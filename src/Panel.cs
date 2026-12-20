using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Threading;
using System.Collections.Generic;
using System.Windows.Interop;
using System.Windows.Shapes;
partial class Mibattety {
 static Window w;
 static Guid planId;
 static int[] loaded;
 static bool loading;
 static int pickTheme=-1;
 static string[] toggles={"hz","dim","save","cpu"};
 static int[] bits={1,2,4,16};
 static List<int>[] values=new List<int>[6];
 static T El<T>(string n) where T:class {return (T)w.FindName(n);}
 static void Note(string s){
  var b=El<TextBlock>("note");b.Text=s;b.ToolTip=s;
 }
 static void Changed(){
  if(!loading && !dialogOpen)Save(false);
 }
 static int ModeFlags(){
  int n=0;for(int i=0;i<4;i++)if(El<CheckBox>(toggles[i]).IsChecked==true)n|=bits[i];return n;
 }
 static string Duration(int seconds){
  if(seconds==0)return "从不";
  if(seconds%60!=0)return seconds+" 秒";
  if(seconds%3600==0)return (seconds/3600)+" 小时";
  return (seconds/60)+" 分钟";
 }
 static void LoadOptions(bool initial){
  loading=true;
  planId=Plan();loaded=ReadOptions(planId);
  int flags=Flags();
  for(int i=0;i<6;i++){
   ComboBox c=El<ComboBox>("opt"+i);
   c.Items.Clear();int v=loaded[i];
   c.IsEnabled=v>=0;
   var list=new List<int>();values[i]=list;
   if(v<0){list.Add(-1);c.Items.Add("不可用");}
   else if(i<2){list.AddRange(new[]{0,1,2});foreach(string m in modes)c.Items.Add(m);}
   else{
    foreach(int minutes in new[]{1,2,3,4,5,10,15,20,25,30,45,60,120,180,240,300})list.Add(minutes*60);
    if(v>0 && !list.Contains(v)){list.Add(v);list.Sort();}
    list.Add(0);
    foreach(int x in list)c.Items.Add(Duration(x));
   }
   c.SelectedIndex=list.IndexOf(v);
   if(initial)c.SelectionChanged+=delegate{Changed();};
  }
  for(int i=0;i<4;i++){
   var box=El<CheckBox>(toggles[i]);box.IsEnabled=i<2||loaded[i+4]>=0;
   box.IsChecked=(flags&bits[i])!=0;
   if(initial)box.Click+=delegate{Changed();};
  }
  Note("更改自动保存");
  loading=false;UpdateStatus();
 }
 static int[] Wanted(bool undo,int flags){
  int[] want=(int[])loaded.Clone();
  var backup=Backup(planId);
  for(int i=0;i<8;i++){
   if(loaded[i]<0)continue;
   if(undo)want[i]=backup.Original(i,loaded[i]);
   else if(i<6)want[i]=values[i][El<ComboBox>("opt"+i).SelectedIndex];
   else want[i]=(flags&(i==6?4:16))==0?backup.Original(i,loaded[i]):Math.Max(loaded[i],i==6?60:75);
  }
  return want;
 }
 static void Save(bool undo){
  try{
   if(loading)return;if(Tray()==IntPtr.Zero)throw new Exception("托盘已退出，请重新启动 mibattety");
   if(undo && MessageBox.Show(w,"恢复本程序改动前的电源设置，并关闭四个自动调节开关？","恢复原设置",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   int flags=undo?0:ModeFlags();int[] wanted=Wanted(undo,flags);
   if(!undo)for(int i=2;i<=3;i++){
    if(wanted[i+2]>0 && wanted[i]>wanted[i+2] && (wanted[i]!=loaded[i] || wanted[i+2]!=loaded[i+2])){
     if(MessageBox.Show(w,"睡眠时间比熄屏时间早，电脑会先睡眠。继续保存吗？","mibattety",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes){LoadOptions(false);return;}
     break;
    }
   }
   Commit(planId,loaded,wanted,flags);
   bool sent=Signal(Refresh);
   if(undo)LoadOptions(false);else{loaded=ReadOptions(planId);UpdateStatus();}
   Note(!sent?"已保存，请重启托盘。":undo?"已恢复原设置，自动调节已关闭。":"已自动保存");
  }catch(Exception e){try{LoadOptions(false);}catch{loading=false;} Note("本次修改未保存");MessageBox.Show(w,e.Message,"mibattety");}
 }
 static void UpdateStatus(){
  byte[] data=new byte[12];
  if(!GetSystemPowerStatus(data))return;
  int p=Target(data[0]),hz=Current();
  El<TextBlock>("supply").Text=p==120?"已接通电源":p==60?"正在使用电池":"供电状态未知";
  El<TextBlock>("level").Text=data[2]<=100?data[2].ToString():"—";
  Meter(data[2]);
  int mode=p==0?-1:Option(planId,p==120?0:1);
  El<TextBlock>("details").Text=(mode<0?"系统管理":modes[mode])+"   ·   "+(hz==0?"多屏或其他模式":hz+" Hz");
 }
 static Color C(string s){return (Color)ColorConverter.ConvertFromString(s);}
 static Color Mix(Color a,Color b,double z){return Color.FromRgb((byte)(a.R*(1-z)+b.R*z),(byte)(a.G*(1-z)+b.G*z),(byte)(a.B*(1-z)+b.B*z));}
 static void Meter(int level){
  var bar=El<StackPanel>("meter");const int count=30;
  if(bar.Children.Count==0){
   for(int i=0;i<count;i++)bar.Children.Add(new Rectangle{Width=3, Height=25,RadiusX=1.4, RadiusY=1.4, Margin=new Thickness(2,0,i==count-1?0:1,0)});
  }
  if(bar.Tag is int && (int)bar.Tag==level)return;
  bar.Tag=level;
  int fill=level>100?0:(int)Math.Round(level*count/100.0);
  if(level>0 && level<100)fill=Math.Min(count-1,Math.Max(1,fill));
  for(int i=0;i<count;i++)((Rectangle)bar.Children[i]).SetResourceReference(Shape.FillProperty,i<fill?"meterInk":"line");
  bar.ToolTip=level>100?"暂时无法读取电量":"剩余电量 "+level+"%";
 }
 static BitmapImage Asset(string file){
  using(var s=typeof(Mibattety).Assembly.GetManifestResourceStream(file)){
   var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=s;image.EndInit();image.Freeze();return image;
  }
 }
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attribute,ref int value,int size);
 static bool dark;
 static void Frame(){
  IntPtr h=new WindowInteropHelper(w).Handle;
  if(h==IntPtr.Zero)return;int v=dark?1:0,r=2;
  DwmSetWindowAttribute(h,20,ref v,4);DwmSetWindowAttribute(h,33,ref r,4);
 }
 static void Theme(){
  dark=true;
  try{dark=Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",0))==0;}catch{}
  if(pickTheme>=0)dark=pickTheme==0;
  string[] n={"bg","card","fg","sub","line","off","soft","rim","danger"};
  string[] palette=dark?new[]{"#191A1D","#242529","#F1F2F4","#A6A8B0","#34353A","#4D5059","#27282D","#383A40","#FF8787"}:new[]{"#FAFAFB","#FFFFFF","#1D1E22","#626572","#E3E4E8","#C6C8D0","#F1F2F5","#E0E1E6","#B52537"};
  for(int i=0;i<n.Length;i++)w.Resources[n[i]]=new SolidColorBrush(C(palette[i]));
  uint u;bool o;if(DwmGetColorizationColor(out u,out o)!=0)u=0x0078D4;
  Color a=Color.FromRgb((byte)(u>>16),(byte)(u>>8),(byte)u);
  if(a.R+a.G+a.B<110 || (a.R==a.G && a.G==a.B))a=C("#0078D4");
  Color blue=Mix(a,C(dark?"#568AFF":"#406EF0"),.72);
  w.Resources["ink"]=new SolidColorBrush(Mix(blue,dark?Colors.White:Colors.Black,dark?.36:.2));
  w.Resources["tint"]=new SolidColorBrush(Mix(C(palette[1]),blue,dark?.18:.08));
  w.Resources["blue"]=new SolidColorBrush(blue);
  w.Resources["meterInk"]=new SolidColorBrush(Mix(blue,dark?Colors.White:Colors.Black,dark?.20:.03));
  Frame();
 }
 // Allocate WPF collections exclusively in the panel process.
 static class DialogStore { internal static readonly Dictionary<CheckBox,List<AppTarget>> Items=new Dictionary<CheckBox,List<AppTarget>>(); }
 static Dictionary<CheckBox,List<AppTarget>> rows {get{return DialogStore.Items;}}
 static bool dialogOpen;
 static List<AppTarget> Selection(){
  var chosen=new List<AppTarget>();
  foreach(var row in rows)if(row.Key.IsChecked==true)chosen.AddRange(row.Value);
  return chosen;
 }
 static void Recount(){
  int n=Selection().Count;El<TextBlock>("count").Text="已选 "+n+" 个进程";El<Button>("confirm").IsEnabled=n!=0;
 }
 static void HideList(){
  dialogOpen=false;El<Grid>("shield").Visibility=Visibility.Collapsed;
  El<StackPanel>("apps").Children.Clear();rows.Clear();
  El<Button>("clean").IsEnabled=true;El<Button>("clean").Focus();
 }
 static void ShowList(List<AppTarget> tasks){
  var groups=new SortedDictionary<string,List<AppTarget>>(StringComparer.OrdinalIgnoreCase);
  foreach(var t in tasks){
   if(!groups.ContainsKey(t.group))groups[t.group]=new List<AppTarget>();
   groups[t.group].Add(t);
  }
  foreach(var pair in groups){
   var row=new CheckBox{IsChecked=true,VerticalContentAlignment=VerticalAlignment.Center,Cursor=System.Windows.Input.Cursors.Hand,Padding=new Thickness(7,6,0,6),Margin=new Thickness(2,2,6,2)};
   row.Style=(Style)w.FindResource("choice");row.SetResourceReference(Control.ForegroundProperty,"fg");
   var label=new TextBlock{Text=pair.Key+"   ("+pair.Value.Count+")",MaxWidth=323,TextTrimming=TextTrimming.CharacterEllipsis};
   label.SetResourceReference(TextBlock.ForegroundProperty,"fg");
   row.Content=label;row.ToolTip=pair.Value[0].path;rows.Add(row,pair.Value);
   row.Click+=delegate{Recount();};El<StackPanel>("apps").Children.Add(row);
  }
  El<Grid>("shield").Visibility=Visibility.Visible;dialogOpen=true;
  Recount();El<Button>("cancel").Focus();
 }
 static async void Cleanup(){
  if(dialogOpen)return;
  var c=El<Button>("clean");c.IsEnabled=false;
  try{
   Note("正在检查自启动项和应用进程…");
   var list=await System.Threading.Tasks.Task.Run(()=>Candidates());
   if(!w.IsVisible)return;
   if(list.Count==0){Note("暂无可结束的应用。");return;}
   ShowList(list);Note("未确认前不会结束任何进程。");
  }catch(Exception e){Note("未执行清理。"+e.Message);}
  finally{if(!dialogOpen)c.IsEnabled=true;}
 }
 static async void ConfirmEnd(){
  if(!dialogOpen || !w.IsVisible)return;
  List<AppTarget> list=Selection();if(list.Count==0)return;
  HideList();
  var c=El<Button>("clean");c.IsEnabled=false;
  try{
   Note("正在重新核对并结束所选进程…");
   string result=await System.Threading.Tasks.Task.Run(()=>EndSelected(list));
   Note(result);
   if(w.IsVisible && result.Length>23)MessageBox.Show(w,result,"清理结果");
  }catch(Exception e){Note("清理未完成。"+e.Message);}
  finally{c.IsEnabled=true;}
 }
 static void CancelEnd(){
  if(!dialogOpen)return;
  HideList();Note("已取消，未结束任何进程。");
 }
 static void Render(string file){
  var panel=(FrameworkElement)w.Content;
  var sz=new Size(w.Width,w.Height);
  panel.Measure(sz);panel.Arrange(new Rect(sz));panel.UpdateLayout();
  var bmp=new RenderTargetBitmap((int)w.Width*2,(int)w.Height*2,192,192,PixelFormats.Pbgra32);bmp.Render(panel);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create(file))enc.Save(f);
 }
 static void Panel(string[] args){
  string arg=args[0];
  if(arg=="/check"){Guid p=Plan();File.WriteAllText(args[1],p+" "+string.Join(",",ReadOptions(p))+" Hz="+Current()+" AC/DC="+Power());return;}
  if(arg=="/scan"){File.WriteAllText(args[1],System.Threading.Tasks.Task.Run(()=>Describe(Candidates())).GetAwaiter().GetResult());return;}
  bool first;
  using(var mutex=new Mutex(true,arg=="/panel"?@"Local\Mibattety.Panel.3":@"Local\Mibattety.Test."+Guid.NewGuid(),out first)){
   if(!first)return;
   var app=new Application();
   using(var stream=typeof(Mibattety).Assembly.GetManifestResourceStream("Panel.xaml"))w=(Window)System.Windows.Markup.XamlReader.Load(stream);
   if(arg=="/light")pickTheme=1;
   if(arg=="/preview")pickTheme=0;
   var mark=Asset("Mark.png");El<Image>("logo").Source=mark;w.Icon=mark;
   Theme();LoadOptions(true);
   if(pickTheme>=0){Render(args[1]);return;}
   if(arg=="/panel" && Tray()==IntPtr.Zero)return;
   w.MaxHeight=SystemParameters.WorkArea.Height-8;
   w.SourceInitialized+=delegate{Frame();};
   El<Button>("min").Click+=delegate{w.WindowState=WindowState.Minimized;};
   El<Button>("close").Click+=delegate{w.Close();};

   El<Button>("undo").Click+=delegate{Save(true);};
   El<Button>("clean").Click+=delegate{Cleanup();};
   El<Button>("clean").PreviewMouseRightButtonUp+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs e){e.Handled=true;Cleanup();};
   El<Button>("cancel").Click+=delegate{CancelEnd();};
   El<Button>("confirm").Click+=delegate{ConfirmEnd();};
   w.PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e){
    if(dialogOpen && e.Key==System.Windows.Input.Key.Escape){e.Handled=true;CancelEnd();}
   };
   SystemEvents.UserPreferenceChanged+=delegate{w.Dispatcher.BeginInvoke(new Action(Theme));};
   var timer=new DispatcherTimer();timer.Interval=TimeSpan.FromSeconds(5);
   timer.Tick+=delegate{
    if(Tray()==IntPtr.Zero && arg=="/panel"){w.Close();return;}
    if(w.WindowState!=WindowState.Minimized)UpdateStatus();
   };
   timer.Start();
   if(arg=="/uitest"){
    w.ShowInTaskbar=false;w.ShowActivated=false;w.Left=-12000;w.Top=-12000;w.WindowStartupLocation=WindowStartupLocation.Manual;
    w.ContentRendered+=delegate{
     if(w.Tag!=null)return;w.Tag=true;
     var d=new DispatcherTimer();d.Interval=TimeSpan.FromMilliseconds(300);
     d.Tick+=delegate{d.Stop();string r="";for(int i=0;i<6;i++){var b=El<ComboBox>("opt"+i);r+=b.SelectedItem+" ";b.IsDropDownOpen=true;b.UpdateLayout();b.IsDropDownOpen=false;}
     r+="flags="+ModeFlags();
     ShowList(new List<AppTarget>{new AppTarget{group="模拟应用 A",path="demo"},new AppTarget{group="模拟应用 B",path="sample"}});
     if(!dialogOpen || Selection().Count!=2)r+=" dialog error";
     foreach(var check in rows.Keys){check.IsChecked=false;break;}
     Recount();
     if(Selection().Count!=1)r+=" selection failed";else r+=" selection=ok"; Render(args[1]+".png");r+=" overflow="+El<ScrollViewer>("mainScroll").ScrollableHeight;
     CancelEnd();
     if(dialogOpen || Selection().Count!=0)r+=" cancel failed";else r+=" cancel=ok";
     File.WriteAllText(args[1],r+" "+w.ActualWidth+"x"+w.ActualHeight);w.Close();};d.Start();
    };
   }
   app.Run(w);
  }
 }
}
