using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Xml.Serialization;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

public class DesktopPrefs {
   public bool Remember=true,Look=true,Pinned=true,Wander,Multiple=true,Fullscreen,Tray=true,Pass,Eco;
   public int Size=1,Outfit,Launch,WalkMode;
   // Old saves only have Size (small, standard or large).
   int desiredZoom;
   public int Zoom {
      get{return desiredZoom==0?(Size==0?69:Size==2?136:100):desiredZoom;}
      set{desiredZoom=Math.Max(13,Math.Min(670,value));}
   }
   public int Alpha=100;
   public bool WalkPastMouse=true;
   public bool TalkLove=true,TalkSugar=true,TalkTease=true,TalkChain=true,TalkEggs=true,TalkPersona=true,TalkWalk=true;
   // -1 follows the highest unlocked tier, including future unlocks.
   public int TalkTier=-1;
   public string Screen="";
   public bool Placed;
   public double X,Y;
   public static DesktopPrefs Load(string path){
      foreach(string file in new[]{path,path+".bak"}){
         if(!File.Exists(file))continue;
         try{
            using(var f=File.OpenRead(file)){
               var p=(DesktopPrefs)new XmlSerializer(typeof(DesktopPrefs)).Deserialize(f);
               if(p.Size<0||p.Size>2)p.Size=1;
               if(p.Outfit<0||p.Outfit>2)p.Outfit=0;
               if(p.WalkMode<0||p.WalkMode>2)p.WalkMode=0;
               if(p.Launch<0||p.Launch>4)p.Launch=0;
               p.Alpha=Math.Max(30,Math.Min(100,p.Alpha));
               if(!p.Look){p.Size=1;p.Zoom=p.Alpha=100;p.Outfit=0;}
               if(!p.Remember||!(Math.Abs(p.X)<1000000&&Math.Abs(p.Y)<1000000))p.Placed=false;
               if(p.Pass)p.Tray=true;
               return p;
            }
         }catch(InvalidOperationException){}catch(IOException){}catch(UnauthorizedAccessException){}
      }
      return new DesktopPrefs();
   }
   public void Save(string path){
      Directory.CreateDirectory(Path.GetDirectoryName(path));
      using(var f=File.Create(path+".tmp"))new XmlSerializer(typeof(DesktopPrefs)).Serialize(f,this);
      if(File.Exists(path))File.Replace(path+".tmp",path,path+".bak");else File.Move(path+".tmp",path);
   }
   public DesktopPrefs Copy(){return (DesktopPrefs)MemberwiseClone();}
}

partial class Good {
   const string DeskTitle="古德设置",PetTitle="古德 · 互动养成版",RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run",RunName="GoodPetArcaea";
   static readonly string[] outfitOptions={"日常卫衣","星光贝雷帽","猫耳连帽衫"};
   DesktopPrefs prefs=new DesktopPrefs();
   string prefsPath;
   Window desk;
   Border deskView;
   DispatcherTimer timer;
   bool manuallyHidden,autoHidden,legacyHere,refreshScreens,finishing;
   double checkAt,screenAt,savePositionAt=double.MaxValue;
   Forms.NotifyIcon trayIcon;
   System.Drawing.Icon trayImage;
   class Display {
      public string Id,Label;
      public Rect Work,Bounds;
      public override string ToString(){return Label;}
   }
   Display[] displays;
   Display current;
   Rect Area {get{return current==null?SystemParameters.WorkArea:current.Work;}}
   [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string className,string title);
   [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int RegisterWindowMessage(string name);
   [DllImport("user32.dll")]static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
   [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr hwnd,int index);
   [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr hwnd,int index,int value);
   [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint id);
   [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr hwnd);
   static readonly int wakeId=RegisterWindowMessage("GoodPet.Arcaea.Show.64CD07A0");
   static readonly uint ourPid=(uint)System.Diagnostics.Process.GetCurrentProcess().Id;
   static bool OwnWindow(IntPtr h){uint pid;GetWindowThreadProcessId(h,out pid);return pid==ourPid;}
   static void RunOne(bool test){
      if(test){new Good().Start(true);return;}
      bool first,compatible;
      using(var machine=new System.Threading.Mutex(true,@"Global\GoodPet.Arcaea.64CD07A0",out first))
      using(var local=new System.Threading.Mutex(true,@"Local\GoodPetCareEdition",out compatible)){
         if(first&&compatible){new Good().Start(false);return;}
         if(Environment.GetCommandLineArgs().Contains("--login"))return;
         for(int n=0;n<20;n++){
            IntPtr h=FindWindow(null,PetTitle);
            if(h!=IntPtr.Zero){PostMessage(h,wakeId,IntPtr.Zero,IntPtr.Zero);return;}
            System.Threading.Thread.Sleep(50);
         }
      }
   }
   static bool OlderPetVisible(){
      foreach(string title in new[]{"古德","古德 · 角色体验版"}){
         var h=FindWindow(null,title);
         if(h==IntPtr.Zero||!IsWindowVisible(h)||IsIconic(h)||OwnWindow(h))continue;
         uint id;GetWindowThreadProcessId(h,out id);
         try{
            using(var p=System.Diagnostics.Process.GetProcessById((int)id))
               if(p.ProcessName=="Good"||p.ProcessName=="GoodPet")return true;
         }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
      }
      return false;
   }
   IntPtr DeskHook(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
      if(msg==wakeId){
         handled=true;Dispatcher.BeginInvoke(new Action(delegate{if(!finishing)Recall();}));
      }
      if(msg==0x7e||msg==0x1a||msg==0x2e0)refreshScreens=true;
      return IntPtr.Zero;
   }
   void Recall(){
      Active();
      if(!testing&&OlderPetVisible()){OpenSettings();return;}
      manuallyHidden=autoHidden=legacyHere=false;
      SyncVisibility();
      if(pose==Pose.Stand)Clamp();
      if(desk!=null||prefs.Pass){OpenSettings();return;}
      if(!win.Topmost){win.Topmost=true;win.Topmost=false;}
      React(Mood.Happy,1.7);Say(Line("G007"));
   }
   void SetPass(bool pass){
      const int ex=-20,transparent=0x20;
      int flags=GetWindowLong(own,ex);
      SetWindowLong(own,ex,pass?flags|transparent:flags&~transparent);
   }
   static Display ChooseDisplay(Display[] list,string id,bool multi){
      return multi?list.FirstOrDefault(s=>s.Id==id)??list[0]:list[0];
   }
   static Display Nearest(Display[] list,Point p){
      return list.OrderBy(s=>{
         double dx=Math.Max(0,Math.Max(s.Bounds.Left-p.X,p.X-s.Bounds.Right));
         double dy=Math.Max(0,Math.Max(s.Bounds.Top-p.Y,p.Y-s.Bounds.Bottom));
         return dx*dx+dy*dy;
      }).First();
   }
   Display[] ReadDisplays(){
      var transform=HwndSource.FromHwnd(own).CompositionTarget.TransformFromDevice;
      Func<System.Drawing.Rectangle,Rect> map=r=>new Rect(transform.Transform(new Point(r.Left,r.Top)),transform.Transform(new Point(r.Right,r.Bottom)));
      return Forms.Screen.AllScreens.OrderByDescending(s=>s.Primary).Select((s,i)=>new Display{
         Id=s.DeviceName,Label=(s.Primary?"主屏":"屏幕 "+(i+1))+"  ·  "+s.Bounds.Width+" × "+s.Bounds.Height,
         Work=map(s.WorkingArea),Bounds=map(s.Bounds)
      }).ToArray();
   }
   void Corner(){
      gliding=false;
      win.Left=Area.Right-win.Width-24;win.Top=Area.Bottom-win.Height-10;Clamp();
   }
   void EndDrag(){
      if(prefs.Multiple)current=Nearest(displays,new Point(win.Left+win.Width/2,win.Top+win.Height/2));
      if(dragFromWindow)BeginGlide();
      dragFromWindow=false;
      Clamp();QueuePosition();
   }
   void RefreshDisplays(){
      refreshScreens=false;
      var before=Area;
      displays=ReadDisplays();
      current=ChooseDisplay(displays,current.Id,prefs.Multiple);
      win.Left+=Area.Left-before.Left;win.Top+=Area.Top-before.Top;
      if(Resting)restOrigin+=new Vector(Area.Left-before.Left,Area.Top-before.Top);
      if(pose==Pose.Sit)SitAtEdge();
      else if(pose==Pose.Peek)PlacePeek(win.Top+215*Scale);
      else Clamp();
      foreach(var w in win.OwnedWindows.Cast<Window>()){
         if(!w.IsVisible)continue;
         var r=Nearest(displays,new Point(w.Left+w.ActualWidth/2,w.Top+w.ActualHeight/2)).Work;
         w.Left=Limit(w.Left,r.Left,r.Right-w.ActualWidth);
         w.Top=Limit(w.Top,r.Top,r.Bottom-w.ActualHeight);
      }
      if(desk!=null)FillScreens();
      QueuePosition();
   }
   void SitAtEdge(){win.Top=Math.Min(Area.Bottom,current.Bounds.Bottom-32*Scale)-263*Scale;}
   static bool Covers(Rect target,Rect monitor){
      return target.Left<=monitor.Left+1&&target.Top<=monitor.Top+1&&target.Right>=monitor.Right-1&&target.Bottom>=monitor.Bottom-1;
   }
   bool FullScreenHere(IntPtr h){
      if(h==IntPtr.Zero||(!testing&&OwnWindow(h))||h==GetShellWindow()||IsIconic(h)||!IsWindowVisible(h))return false;
      var name=new StringBuilder(128);GetClassName(h,name,128);
      switch(name.ToString()){
         case "Progman":case "WorkerW":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":return false;
      }
      if(IsZoomed(h)&&(GetWindowLong(h,-16)&0x00C00000)==0x00C00000)return false;
      Bounds b;
      if(DwmGetWindowAttribute(h,9,out b,16)!=0&&!GetWindowRect(h,out b))return false;
      var m=HwndSource.FromHwnd(own).CompositionTarget.TransformFromDevice;
      return Covers(new Rect(m.Transform(new Point(b.left,b.top)),m.Transform(new Point(b.right,b.bottom))),current.Bounds);
   }
   readonly List<Window> suspended=new List<Window>();
   void SyncVisibility(){
      bool hide=manuallyHidden||autoHidden||legacyHere;
      if(hide&&win.IsVisible){
         foreach(var w in win.OwnedWindows.Cast<Window>().Where(k=>k.IsVisible).ToArray()){
            suspended.Add(w);w.Hide();
         }
         win.Hide();
      }else if(!hide&&!win.IsVisible){
         win.Show();SetPass(prefs.Pass);if(!testing)DesktopReady();
         foreach(var w in suspended)if(win.OwnedWindows.Cast<Window>().Contains(w))w.Show();
         suspended.Clear();
      }
      var interval=TimeSpan.FromMilliseconds(hide?400:prefs.Eco?83:33);
      if(timer.Interval!=interval)timer.Interval=interval;
   }
   bool DesktopTick(double now){
      if(testing)return false;
      if(now>=savePositionAt){savePositionAt=double.MaxValue;SavePrefs();}
      if(now>=checkAt&&!IsMouseCaptured&&!menu.IsOpen){
         checkAt=now+.35;
         if(refreshScreens)RefreshDisplays();
         if(now>=screenAt){screenAt=now+1;legacyHere=OlderPetVisible();}
         autoHidden=prefs.Fullscreen&&FullScreenHere(GetForegroundWindow());
         SyncVisibility();
      }
      if(win.IsVisible){if(win.Opacity==0)ApplyAlpha();return false;}
      t=now;Active();Everyday();return true;
   }
   static string LoginCommand {get{return "\""+System.Reflection.Assembly.GetExecutingAssembly().Location+"\" --login";}}
   bool LoginEnabled(){
      if(testing)return false;
      try{using(var k=Registry.CurrentUser.OpenSubKey(RunKey))return k!=null&&string.Equals(k.GetValue(RunName) as string,LoginCommand,StringComparison.OrdinalIgnoreCase);}
      catch(UnauthorizedAccessException){return false;}catch(System.Security.SecurityException){return false;}
   }
   void SetLogin(bool enabled){
      if(testing||enabled==LoginEnabled())return;
      using(var k=Registry.CurrentUser.CreateSubKey(RunKey)){
         if(enabled)k.SetValue(RunName,LoginCommand);else k.DeleteValue(RunName,false);
      }
   }
   System.Drawing.Icon MakeIcon(){
      var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(Illustration(-1)));
      using(var stream=new MemoryStream()){
         encoder.Save(stream);stream.Position=0;
         using(var src=new System.Drawing.Bitmap(stream))
         using(var scaled=new System.Drawing.Bitmap(src,40,40)){
            var handle=scaled.GetHicon();
            try{using(var icon=System.Drawing.Icon.FromHandle(handle))return (System.Drawing.Icon)icon.Clone();}
            finally{DestroyIcon(handle);}
         }
      }
   }
   [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
   void ClearTray(){
      if(trayIcon!=null){
         trayIcon.Visible=false;
         if(trayIcon.ContextMenuStrip!=null)trayIcon.ContextMenuStrip.Dispose();
         trayIcon.Dispose();trayIcon=null;
      }
      if(trayImage!=null){trayImage.Dispose();trayImage=null;}
   }
   void ToggleHidden(){
      if(manuallyHidden||!win.IsVisible){Recall();return;}
      manuallyHidden=true;SyncVisibility();
   }
   void SetupTray(){
      if(!prefs.Tray){ClearTray();return;}
      if(trayIcon!=null)return;
      trayImage=MakeIcon();
      var list=new Forms.ContextMenuStrip();
      var toggle=list.Items.Add("隐藏古德",null,delegate{ToggleHidden();});
      var leave=list.Items.Add("离开窗口",null,delegate{if(ManualPeek)SelectRest(Pose.Peek);});
      list.Items.Add(DeskTitle,null,delegate{OpenSettings();});
      var pass=list.Items.Add("关闭鼠标穿透",null,delegate{
         prefs.Pass=false;SetPass(false);SavePrefs();if(desk!=null){Flag("pass",false);UpdateOptions();}
         if(!win.IsVisible)Recall();
      });
      list.Items.Add(new Forms.ToolStripSeparator());
      list.Items.Add("退出古德",null,delegate{Dispatcher.BeginInvoke(new Action(win.Close));});
      list.Opening+=delegate{leave.Visible=ManualPeek;toggle.Text=win.IsVisible?"隐藏古德":"显示古德";pass.Visible=prefs.Pass;};
      trayIcon=new Forms.NotifyIcon{Icon=trayImage,Text="古德 · 双击唤回，右键设置",ContextMenuStrip=list};
      trayIcon.MouseDoubleClick+=(o,e)=>{if(e.Button==Forms.MouseButtons.Left)Recall();};
      trayIcon.Visible=true;
   }
   void QueuePosition(){if(!testing)savePositionAt=t+.6;}
   void CapturePrefs(DesktopPrefs p){
      p.Zoom=prefs.Zoom;p.Alpha=prefs.Alpha;p.Outfit=suit;p.Pinned=win.Topmost;
      p.Screen=current.Id;p.Placed=p.Remember;
      Point location=Resting?restOrigin:new Point(win.Left,win.Top);
      p.X=p.Remember?location.X-Area.Left:0;p.Y=p.Remember?(win.Height>Area.Height?location.Y-Area.Top:Math.Max(0,location.Y-Area.Top)):0;
   }
   void SavePrefs(){
      if(testing||current==null)return;
      CapturePrefs(prefs);
      try{prefs.Save(prefsPath);}catch(Exception){if(!finishing)Say(Line("G009"));}
   }
   void Pin(bool value){
      win.Topmost=value;
      foreach(Window w in win.OwnedWindows)w.Topmost=value;
   }
   void InitDesktop(){
      own=new WindowInteropHelper(win).Handle;
      HwndSource.FromHwnd(own).AddHook(DeskHook);
      displays=ReadDisplays();current=ChooseDisplay(displays,prefs.Screen,prefs.Multiple);
      suit=prefs.Outfit;roam=prefs.Wander;
      displaySugar=Sweet;win.Width=240*CurrentScale;win.Height=300*CurrentScale;ApplyAlpha();
      if(prefs.Placed&&current.Id==prefs.Screen){
         win.Left=Area.Left+prefs.X;win.Top=Area.Top+prefs.Y;Clamp();
      }else Corner();
      if(testing)return;
      legacyHere=OlderPetVisible();if(legacyHere)win.Opacity=0;
      try{SetupTray();}catch{ClearTray();prefs.Tray=prefs.Pass=false;Say(Line("G010"));}
      SetPass(prefs.Pass);
   }
   void DesktopReady(){
      if(testing||ready||legacyHere)return;
      ready=true;
      var args=Environment.GetCommandLineArgs();
      if(args.Contains("--settings"))OpenSettings();
      else if(args.Contains("--pick"))OpenSongDialog();
      else if(args.Contains("--care"))OpenBook();
      else if(args.Contains("--music"))OpenHub();
      else switch(prefs.Launch){
         case 1:OpenSettings();break;
         case 2:OpenHub();break;
         case 3:OpenBook();break;
         case 4:OpenSongDialog();break;
         default:if(!File.Exists(arcFile)&&!File.Exists(prefsPath))OpenHub();break;
      }
   }
   bool ready;
   T Setting<T>(string id) where T:FrameworkElement{return (T)deskView.FindName(id);}
   ComboBox SelectSetting(string id){return Setting<ComboBox>(id);}
   bool Flag(string id){return Setting<CheckBox>(id).IsChecked==true;}
   void Flag(string id,bool value){Setting<CheckBox>(id).IsChecked=value;}
   void FillScreens(){
      var box=SelectSetting("monitor");
      var selected=box.SelectedItem as Display;
      box.ItemsSource=displays;box.SelectedItem=ChooseDisplay(displays,selected==null?current.Id:selected.Id,Flag("multiple"));
      box.IsEnabled=Flag("multiple")&&displays.Length>1;
   }
   void UpdateOptions(){
      if(Flag("pass"))Flag("tray",true);
      Setting<CheckBox>("tray").IsEnabled=!Flag("pass");
      FillScreens();
      Setting<TextBlock>("status").Text=Flag("pass")?"穿透开启后，可从托盘关闭穿透，或再次启动程序打开设置。":"设置保存在本机，不影响养成和音游存档。";
   }
   void FillOptions(DesktopPrefs p,bool login){
      Flag("TalkLove",p.TalkLove);
      Flag("TalkSugar",p.TalkSugar);
      Flag("TalkTease",p.TalkTease);
      Flag("TalkChain",p.TalkChain);
      Flag("TalkEggs",p.TalkEggs);
      Flag("TalkPersona",p.TalkPersona);
      Flag("TalkWalk",p.TalkWalk);
      SetTalkLevel(p.TalkTier);
      Flag("through",p.WalkPastMouse);SelectSetting("direction").SelectedIndex=p.WalkMode;
      Flag("look",p.Look);Flag("remember",p.Remember);Flag("pinned",p.Pinned);Flag("wander",p.Wander);
      Flag("multiple",p.Multiple);Flag("fullscreen",p.Fullscreen);Flag("eco",p.Eco);
      Flag("tray",p.Tray);Flag("pass",p.Pass);Flag("login",login);
      settingsDisplay.Sync(Sweet,p.Zoom,p.Alpha);SelectSetting("outfit").SelectedIndex=p.Outfit;
      SelectSetting("launch").SelectedIndex=p.Launch;
      UpdateOptions();SelectSetting("monitor").SelectedItem=ChooseDisplay(displays,p.Screen,p.Multiple);
   }
   void ApplyOptions(){
      var p=new DesktopPrefs{Remember=Flag("remember"),Look=Flag("look"),Pinned=Flag("pinned"),Wander=Flag("wander"),
         WalkMode=SelectSetting("direction").SelectedIndex,WalkPastMouse=Flag("through"),
         Multiple=Flag("multiple"),Fullscreen=Flag("fullscreen"),Eco=Flag("eco"),Tray=Flag("tray")||Flag("pass"),Pass=Flag("pass"),
         Zoom=settingsDisplay.Requested,Alpha=settingsDisplay.Opacity,Outfit=SelectSetting("outfit").SelectedIndex,Launch=SelectSetting("launch").SelectedIndex};
      p.TalkLove=Flag("TalkLove");
      p.TalkTier=SelectedTalkTier();
      p.TalkSugar=Flag("TalkSugar");
      p.TalkTease=Flag("TalkTease");
      p.TalkChain=Flag("TalkChain");
      p.TalkEggs=Flag("TalkEggs");
      p.TalkPersona=Flag("TalkPersona");
      p.TalkWalk=Flag("TalkWalk");
      var target=(Display)SelectSetting("monitor").SelectedItem;
      if(target==null)return;
      p.Screen=target.Id;
      bool changed=target.Id!=current.Id;
      double scale=ZoomScale(EnabledZoom(p.Zoom,Sweet));
      p.Placed=p.Remember;
      p.X=changed?target.Work.Width-240*scale-24:win.Left-Area.Left+(win.Width-240*scale)/2;
      p.Y=changed?target.Work.Height-300*scale-10:Math.Max(0,win.Top-Area.Top+win.Height-300*scale);
      bool oldLogin=LoginEnabled();
      try{
         SetLogin(Flag("login"));
         try{p.Save(prefsPath);}catch{SetLogin(oldLogin);throw;}
      }catch(Exception ex){Setting<TextBlock>("status").Text="无法保存，请检查权限。"+ex.Message;return;}
      bool restartWalk=p.Wander!=prefs.Wander;
      prefs=p;current=target;suit=p.Outfit;Pin(p.Pinned);
      if(changed||restartWalk)SetPose(Pose.Stand);
      if(changed||restartWalk||pose==Pose.Stand)roam=p.Wander;
      Resize(scale);ApplyAlpha();if(changed)Corner();
      if(!testing){
         try{SetupTray();}catch{ClearTray();prefs.Tray=prefs.Pass=false;Say(Line("G011"));}
         if(!prefs.Tray)manuallyHidden=false;
         SetPass(prefs.Pass);
      }
      autoHidden=false;
      desk.Close();SyncVisibility();SavePrefs();
      if(!testing&&prefs.Pass)Say(Line("G008"));
   }
   void DialogTab(string tab){
      bool talk=tab=="voice";
      foreach(var key in new[]{"general","display","voice"}){
         bool active=key==tab;
         Setting<StackPanel>(key+"Page").Visibility=active?Visibility.Visible:Visibility.Hidden;
         var b=Setting<Button>(key+"Tab");
         b.Background=B(active?"58459D":"EBE7F8");b.Foreground=B(active?"FFFFFF":"5C478B");
      }
      UpdateOptions();
      if(tab=="display")Setting<TextBlock>("status").Text="保存后生效。也可以右键古德，打开「显示」实时调节。";
      if(talk)VoiceSample(false);
      if(talk)Setting<TextBlock>("status").Text=voiceWarning!=""?voiceWarning:"对话开关不改变养成数值和贴表情规则。";
   }
   void OpenSettings(){
      Active();
      if(desk!=null){if(!desk.IsVisible)desk.Show();desk.Activate();return;}
      deskView=(Border)XamlReader.Parse(ArcEngine.Resource("Desktop.xaml"));
      Setting<Image>("avatar").Source=Illustration(-1);
      SelectSetting("outfit").ItemsSource=outfitOptions;
      settingsDisplay=new DisplayControls();
      Setting<ContentControl>("displayHost").Content=settingsDisplay.Root;
      var level=Setting<Slider>("talkLevel");
      level.Style=(Style)settingsDisplay.Root.FindResource(typeof(Slider));
      level.ValueChanged+=delegate{if(!settingTier)UpdateTalkLevel();};
      Setting<Button>("displayTab").Click+=delegate{DialogTab("display");};
      SelectSetting("direction").ItemsSource=walkOptions;
      SelectSetting("launch").ItemsSource=new[]{"仅显示古德","打开设置","打开音游手账","打开养成手账","古德今天打什么歌"};
      var p=prefs.Copy();CapturePrefs(p);FillOptions(p,LoginEnabled());
      foreach(string id in new[]{"multiple","pass"})Setting<CheckBox>(id).Click+=delegate{UpdateOptions();};
      Setting<Button>("generalTab").Click+=delegate{DialogTab("general");};
      Setting<Button>("voiceTab").Click+=delegate{DialogTab("voice");};
      Setting<Button>("voiceOut").Click+=delegate{VoiceFile(false);};
      Setting<Button>("voiceIn").Click+=delegate{VoiceFile(true);};
      Setting<Button>("tryTalk").Click+=delegate{VoiceSample(true);};
      foreach(var id in new[]{"TalkLove","TalkSugar","TalkTease"})Setting<CheckBox>(id).Click+=delegate{UpdateTalkLevel();};
      DialogTab("general");
      Setting<Button>("defaults").Click+=delegate{FillOptions(new DesktopPrefs(),false);VoiceSample(false);};
      Setting<Button>("save").Click+=delegate{ApplyOptions();};
      Setting<Button>("cancel").Click+=delegate{desk.Close();};
      Setting<Button>("close").Click+=delegate{desk.Close();};
      Setting<StackPanel>("grip").MouseLeftButtonDown+=delegate{desk.DragMove();};
      deskView.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
      var size=deskView.DesiredSize;
      double zoom=Math.Min(1,Math.Min((Area.Width-24)/size.Width,(Area.Height-24)/size.Height));
      deskView.LayoutTransform=new ScaleTransform(zoom,zoom);
      desk=new Window{Owner=win,Title=DeskTitle,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
         WindowStartupLocation=WindowStartupLocation.Manual,Topmost=win.Topmost,AllowsTransparency=true,Background=null,
         Content=deskView,SizeToContent=SizeToContent.WidthAndHeight,ShowActivated=!testing,
         Left=Area.Left+(Area.Width-size.Width*zoom)/2,Top=Area.Top+(Area.Height-size.Height*zoom)/2};
      desk.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Escape)desk.Close();};
      desk.Closed+=delegate{suspended.Remove(desk);desk=null;deskView=null;settingsDisplay=null;Active();};
      desk.Show();
   }
   void TestDesktop(){
      var other=new Display{Id="side",Bounds=new Rect(-1600,-130,1600,900),Work=new Rect(-1600,-130,1600,860)};
      var list=new[]{current,other};
      Check(Nearest(list,new Point(-1350,-50))==other&&Nearest(list,new Point(8,8))==current,"负坐标副屏");
      Check(ChooseDisplay(list,"side",true)==other&&ChooseDisplay(list,"side",false)==current&&ChooseDisplay(list,"missing",true)==current,"断开副屏");
      Check(Covers(other.Bounds,other.Bounds)&&!Covers(other.Work,other.Bounds)&&!Covers(current.Bounds,other.Bounds),"全屏边界");
      SetPass(true);Check((GetWindowLong(own,-20)&32)!=0,"鼠标穿透");SetPass(false);Check((GetWindowLong(own,-20)&32)==0,"恢复鼠标");
      using(var icon=MakeIcon())Check(icon.Width>0,"托盘图标");
      var full=new Window{Left=current.Bounds.Left,Top=current.Bounds.Top,Width=current.Bounds.Width,Height=current.Bounds.Height,
          WindowStyle=WindowStyle.None,AllowsTransparency=true,Opacity=0,ShowActivated=false,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize};
      full.Show();IntPtr fullHwnd=new WindowInteropHelper(full).Handle;
      Check(FullScreenHere(fullHwnd),"全屏检测");
      full.Width=current.Bounds.Width/2;full.UpdateLayout();Check(!FullScreenHere(fullHwnd),"退出全屏");full.Close();
      SetupTray();Check(trayIcon!=null&&trayIcon.Visible,"创建托盘");
      trayIcon.ContextMenuStrip.Items[0].PerformClick();Check(!win.IsVisible,"托盘隐藏");
      trayIcon.ContextMenuStrip.Items[0].PerformClick();Check(win.IsVisible,"托盘显示");ClearTray();
      OpenSettings();desk.UpdateLayout();
      autoHidden=true;SyncVisibility();
      Check(!win.IsVisible&&!desk.IsVisible&&FindWindow(null,PetTitle)!=IntPtr.Zero,"隐藏主窗与设置");
      autoHidden=false;SyncVisibility();
      Check(win.IsVisible&&desk.IsVisible,"全屏后自动恢复");
      ToggleHidden();Check(!win.IsVisible,"手动隐藏");
      Recall();Check(win.IsVisible&&desk.IsVisible,"隐藏后唤回");desk.UpdateLayout();
      var bmp=new RenderTargetBitmap((int)Math.Ceiling(deskView.ActualWidth*1.5),(int)Math.Ceiling(deskView.ActualHeight*1.5),144,144,PixelFormats.Pbgra32);
      bmp.Render(deskView);SavePng(bmp,"desktop.png");
      DialogTab("voice");desk.UpdateLayout();
      Check(!Setting<Button>("voiceOut").IsVisible&&!Setting<Button>("voiceIn").IsVisible&&Setting<Button>("tryTalk").IsVisible,"隐藏台词导入导出，保留对话预览");
      double actualLove=book.Love;
      var level=Setting<Slider>("talkLevel");
      Check(Affinity==0 && !level.IsEnabled && SelectedTalkTier()==-1,"单档不可越级");
      var initial=new RenderTargetBitmap(bmp.PixelWidth,bmp.PixelHeight,144,144,PixelFormats.Pbgra32);
      initial.Render(deskView);SavePng(initial,"oneTier.png");
      book.Love=85;Refresh();desk.UpdateLayout();
      Check(level.Maximum==2 && level.Value==2 && level.IsEnabled && PreviewTier==2,"解锁至最佳搭档");
      var view=new RenderTargetBitmap(bmp.PixelWidth,bmp.PixelHeight,144,144,PixelFormats.Pbgra32);
      view.Render(deskView);SavePng(view,"voice.png");
      book.Love=90;Refresh();
      Check(level.Value==3 && SelectedTalkTier()==-1,"默认自动跟随最高档");
      level.Value=1;book.Love=500;Refresh();desk.UpdateLayout();
      Check(level.Maximum==5 && level.Value==1 && PreviewTier==1 && Affinity==5,"保持手选低档");
      level.Value=50;Check(level.Value==5 && SelectedTalkTier()==-1,"最右恢复默认");
      level.Value=1;
      Flag("TalkLove",false);UpdateTalkLevel();
      Check(!level.IsEnabled && PreviewTier==0 && SelectedTalkTier()==1,"关闭好感度影响时保留档位");
      Flag("TalkLove",true);UpdateTalkLevel();desk.UpdateLayout();
      var tiers=new RenderTargetBitmap(bmp.PixelWidth,bmp.PixelHeight,144,144,PixelFormats.Pbgra32);
      tiers.Render(deskView);SavePng(tiers,"tiers.png");
      Flag("TalkTease",false);DialogTab("general");
      Flag("tray",false);Flag("pass",true);UpdateOptions();Check(Flag("tray")&&!Setting<CheckBox>("tray").IsEnabled,"穿透保留托盘");
      Flag("through",false);SelectSetting("direction").SelectedIndex=2;
      Flag("eco",true);Flag("fullscreen",true);SelectSetting("outfit").SelectedIndex=2;settingsDisplay.Zoom.Value=75;settingsDisplay.Alpha.Value=43;DialogTab("display");desk.UpdateLayout();
      var preview=new RenderTargetBitmap(bmp.PixelWidth,bmp.PixelHeight,144,144,PixelFormats.Pbgra32);
      preview.Render(deskView);SavePng(preview,"displaySettings.png");
      SelectSetting("launch").SelectedIndex=3;
      ApplyOptions();
      var saved=DesktopPrefs.Load(prefsPath);
      Check(saved.TalkTier==1 && Relation==1 && Affinity==5 && book.Love==500,"持久化对话档位不改好感");
      Check(!saved.TalkTease && saved.TalkLove && !saved.WalkPastMouse&&saved.WalkMode==2,"保存散步偏好");
      Check(saved.Eco&&saved.Pass&&saved.Fullscreen&&saved.Tray&&saved.Outfit==2&&saved.Zoom==75&&saved.Alpha==43&&saved.Launch==3&&saved.Placed,"设置读档");
      Check(desk==null&&suit==2&&timer.Interval.TotalMilliseconds==83,"应用设置");
      Check(Math.Abs(Scale-.675)<.0001,"设置应用缩放");
      saved.Look=false;saved.Remember=false;saved.Save(prefsPath);
      saved=DesktopPrefs.Load(prefsPath);Check(!saved.Placed&&saved.Outfit==0&&saved.Zoom==100&&saved.Alpha==100,"取消记忆");
      File.WriteAllText(prefsPath,"broken");Check(DesktopPrefs.Load(prefsPath).Outfit==2,"设置备份");
      OpenSettings();
      Check(SelectedTalkTier()==1 && PreviewTier==1,"重开设置保留手选档位");
      FillOptions(new DesktopPrefs(),false);ApplyOptions();
      Check(prefs.TalkTier==-1 && Relation==5,"恢复默认跟随最高档");
      book.Love=actualLove;
      Check(timer.Interval.TotalMilliseconds==33&&suit==0&&Scale==.9,"恢复默认");
      File.Delete(prefsPath);File.Delete(prefsPath+".bak");
   }
}
