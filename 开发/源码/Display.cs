using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;

partial class Good {
   // The old standard size is 216 x 270. Round both limits inward to whole percentages.
   static int MinZoom(int sugar){return 50-37*sugar/100;}
   static int MaxZoom(int sugar){return 200+470*sugar/100;}
   static int EnabledZoom(int request,int sugar){return Math.Max(MinZoom(sugar),Math.Min(MaxZoom(sugar),request));}
   static double ZoomScale(int percent){return .9*percent/100.0;}
   static double BoundOrigin(double x,double start,double end,double length){
      // When larger than the monitor, allow panning between the two edges.
      return Math.Max(Math.Min(start,end-length),Math.Min(Math.Max(start,end-length),x));
   }
   sealed class DisplayControls {
      public readonly Border Root;
      public readonly Slider Zoom,Alpha;
      public int Requested;
      public int Opacity {get{return (int)Alpha.Value;}}
      public Action Changed;
      bool updating;
      T Find<T>(string id) where T:FrameworkElement{return (T)Root.FindName(id);}
      public DisplayControls(){
         Root=(Border)XamlReader.Parse(ArcEngine.Resource("Display.xaml"));
         Zoom=Find<Slider>("zoom");Alpha=Find<Slider>("alpha");
         Zoom.ValueChanged+=delegate{
            if(updating)return;
            Requested=(int)Zoom.Value;Notify();
         };
         Alpha.ValueChanged+=delegate{if(!updating)Notify();};
         Find<Button>("restore").Click+=delegate{
            updating=true;
            Requested=100;Zoom.Value=100;Alpha.Value=100;
            updating=false;Notify();
         };
      }
      void Labels(){
         Find<TextBlock>("zoomText").Text=Zoom.Value+"%";
         Find<TextBlock>("alphaText").Text=Alpha.Value+"%";
         Zoom.ToolTip=Zoom.Value==Requested?"100% 为标准大小":"已记住 "+Requested+"%，糖度恢复后自动调整";
      }
      void Notify(){Labels();if(Changed!=null)Changed();}
      public void Sync(int sweet,int requested,int alpha){
         updating=true;
         Requested=requested;
         Zoom.Minimum=MinZoom(sweet);Zoom.Maximum=MaxZoom(sweet);
         Zoom.Value=EnabledZoom(requested,sweet);Alpha.Value=alpha;
         Find<TextBlock>("minimum").Text=Zoom.Minimum+"%";
         Find<TextBlock>("maximum").Text=Zoom.Maximum+"%";
         Find<TextBlock>("sugar").Text="糖度 "+sweet+"  ·  当前范围";
         Labels();updating=false;
      }
   }
   DisplayControls quickDisplay,settingsDisplay;
   MenuItem displayMenu;
   int displaySugar=-1;
   double CurrentScale {get{return ZoomScale(EnabledZoom(prefs.Zoom,Sweet));}}
   void ApplyAlpha(){
      if(!testing && !legacyHere)win.Opacity=prefs.Alpha/100.0;
   }
   void SyncSugarRange(){
      int sugar=Sweet;
      if(displaySugar==sugar||IsMouseCaptured)return;
      displaySugar=sugar;
      if(Math.Abs(win.Width-240*CurrentScale)>=1){Resize(CurrentScale);QueuePosition();}
      RefreshDisplayMenu();
      if(settingsDisplay!=null)settingsDisplay.Sync(sugar,settingsDisplay.Requested,settingsDisplay.Opacity);
   }
   void RefreshDisplayMenu(){
      quickDisplay.Sync(Sweet,prefs.Zoom,prefs.Alpha);
      displayMenu.InputGestureText=quickDisplay.Zoom.Value+"%";
   }
   void SetupDisplayMenu(){
      displayMenu=Add(menu,"显示",null);
      quickDisplay=new DisplayControls();
      quickDisplay.Root.Width=304;
      var item=new MenuItem{Header=quickDisplay.Root,StaysOpenOnClick=true,
         Style=(Style)menu.Resources["displayControls"]};
      displayMenu.Items.Add(item);
      quickDisplay.Changed=delegate{
         prefs.Zoom=quickDisplay.Requested;prefs.Alpha=quickDisplay.Opacity;
         if(Math.Abs(win.Width-240*CurrentScale)>=1)Resize(CurrentScale);
         ApplyAlpha();QueuePosition();
         displayMenu.InputGestureText=quickDisplay.Zoom.Value+"%";
         if(settingsDisplay!=null)settingsDisplay.Sync(Sweet,prefs.Zoom,prefs.Alpha);
      };
   }
   void TestDisplayMenu(){
      double sugar=book.Sugar;
      Check(new DesktopPrefs{Size=0}.Zoom==69 && new DesktopPrefs{Size=2}.Zoom==136,"旧版尺寸迁移");
      Check(MinZoom(0)==50&&MaxZoom(0)==200&&MinZoom(100)==13&&MaxZoom(100)==670,"大小范围");
      for(int i=1;i<=100;i++)Check(MinZoom(i)<=MinZoom(i-1)&&MaxZoom(i)>MaxZoom(i-1),"逐级解锁");
      book.Sugar=0;SyncSugarRange();
      displayMenu.IsSubmenuOpen=true;menu.UpdateLayout();
      var fly=(FrameworkElement)displayMenu.Template.FindName("flyout",displayMenu);
      fly.UpdateLayout();
      var q=quickDisplay;
      Check(q.Zoom.IsVisible && q.Zoom.ActualWidth>230 && q.Alpha.ActualWidth>230,"显示子菜单布局");
      foreach(Slider slider in new[]{q.Zoom,q.Alpha}){
         var track=(Track)slider.Template.FindName("PART_Track",slider);
         double value=slider.Value;
         track.Thumb.RaiseEvent(new DragDeltaEventArgs(-38,0){RoutedEvent=Thumb.DragDeltaEvent});
         Check(slider.Value<value && displayMenu.IsSubmenuOpen,"拖动滑杆时菜单保持打开");
      }
      Check(prefs.Zoom==q.Zoom.Value && prefs.Alpha==q.Alpha.Value,"拖动即时应用");
      q.Zoom.Value=50;q.Alpha.Value=30;
      Check(Math.Abs(Scale-.45)<.0001&&prefs.Alpha==30&&prefs.Zoom==50,"显示滑杆联动");
      q.Zoom.Value=200;q.Alpha.Value=100;
      Check(Math.Abs(Scale-1.8)<.0001&&prefs.Alpha==100,"零糖最大尺寸");
      book.Sugar=50;SyncSugarRange();
      Check(q.Zoom.Minimum==32&&q.Zoom.Maximum==435,"半糖解锁范围");
      book.Sugar=100;SyncSugarRange();
      q.Zoom.Value=13;Check(Math.Abs(win.Width-28.08)<1,"最小尺寸");
      q.Zoom.Value=670;
      Check(Math.Abs(win.Width-1447.2)<1 && win.Top<=Area.Bottom && win.Top+win.Height>=Area.Top,"满糖放大");
      Check(BoundOrigin(-2000,0,900,1500)==-600 && BoundOrigin(-150,0,900,1500)==-150 &&
            BoundOrigin(200,0,900,1500)==0,"超出工作区仍能拖动");
      book.Sugar=0;SyncSugarRange();
      Check(q.Zoom.Value==200&&prefs.Zoom==670&&Math.Abs(Scale-1.8)<.00001,"降糖保留偏好");
      book.Sugar=100;SyncSugarRange();
      Check(q.Zoom.Value==670&&Math.Abs(win.Width-1447.2)<1,"恢复解锁");
      q.Zoom.Value=175;q.Alpha.Value=78;fly.UpdateLayout();
      CaptureMenu(fly,"display.png");
      ((Button)q.Root.FindName("restore")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      Check(prefs.Zoom==100&&prefs.Alpha==100&&Scale==.9,"还原显示");
      displayMenu.IsSubmenuOpen=false;book.Sugar=sugar;SyncSugarRange();
   }
}
