using System;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Xml.Serialization;

public sealed class Diary {
    public double Love=12, Joy=78, Food=68, Power=82, Sugar=0;
    public string Nick="", Favorite="", Birthday="", Stamp="", Gift="";
    public int Days=0,TomatoCount;
    public string TomatoDay="";
    public long NextFeedUtcTicks,NextTomatoUtcTicks,NextSongSugarUtcTicks;
    public int WaitSeconds(DateTime utc){
       if(NextFeedUtcTicks<=utc.Ticks)return 0;
       return (int)Math.Min(600,Math.Ceiling((NextFeedUtcTicks-utc.Ticks)/(double)TimeSpan.TicksPerSecond));
    }
    public bool Quiet=false;
    public string Stage {get{return Love>=90?"心有灵犀":Love>=65?"最佳搭档":Love>=35?"好朋友":"初相识";}}
    public static string Key(DateTime day){return day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
    public static string MD(DateTime day){return day.ToString("MM-dd",CultureInfo.InvariantCulture);}
    public static double Clamp(double n){return double.IsNaN(n)?0:Math.Max(0,Math.Min(100,n));}
    public void Change(double love,double joy,double food,double power,double sugar=0){
       double total=Love+love;
       Love=double.IsNaN(total)||double.IsInfinity(total)?0:Math.Max(0,total);
       Joy=Clamp(Joy+joy);Food=Clamp(Food+food);Power=Clamp(Power+power);
       Sugar=Clamp(Sugar+sugar);
    }
    public void Pass(double minutes,bool nap,bool walk){
       const double normalJoyLoss=.07, sugarLoss=.07;
       Change(0,-minutes*(Food<25||Power<20?.27:normalJoyLoss),-minutes*(nap?.06:.18),
              minutes*(nap?2:walk?-.28:-.12),-minutes*sugarLoss*(nap?5:1));
    }
    public bool Sign(DateTime today){
       if(string.CompareOrdinal(Stamp,Key(today))>=0)return false;
       Days=Stamp==Key(today.AddDays(-1))?Days+1:1;
       Stamp=Key(today);Change(4,8,0,0);return true;
    }
    public enum Festival { Other, Spring, Qixi, Moon, Arcaea }
    static readonly ChineseLunisolarCalendar lunar=new ChineseLunisolarCalendar();
    public Festival Theme(DateTime day){
       if(MD(day)==Birthday)return Festival.Other;
       if(day.Month==3&&day.Day==9&&day.Year>2017)return Festival.Arcaea;
       if(day<lunar.MinSupportedDateTime||day>lunar.MaxSupportedDateTime)return Festival.Other;
       int year=lunar.GetYear(day),month=lunar.GetMonth(day),date=lunar.GetDayOfMonth(day);
       // The calendar counts an inserted leap month as another sequential month.
       int leap=lunar.GetLeapMonth(year);
       if(month==leap)return Festival.Other;
       if(leap>0&&month>leap)month--;
       if(month==1&&date==1)return Festival.Spring;
       if(month==7&&date==7)return Festival.Qixi;
       if(month==8&&date==15)return Festival.Moon;
       return Festival.Other;
    }
    public string EventKey(DateTime day){
       string md=MD(day);
       if(md==Birthday)return "G013";
       switch(Theme(day)){
          case Festival.Arcaea:return "G014";
          case Festival.Spring:return "G015";
          case Festival.Qixi:return "G016";
          case Festival.Moon:return "G017";
       }
       switch(md){
          case "01-01":return "G018";
          case "02-14":return "G019";
          case "06-01":return "G020";
          case "10-31":return "G021";
          case "12-24":return "G022";
          case "12-25":return "G023";
          case "12-31":return "G024";
       }
       return "";
    }
    public static Diary Load(string path){
       using(var input=File.OpenRead(path)){
          var book=(Diary)new XmlSerializer(typeof(Diary)).Deserialize(input);
          book.Change(0,0,0,0);return book;
       }
    }
    public void Save(string path){
       Directory.CreateDirectory(Path.GetDirectoryName(path));
       string tmp=path+".tmp";
       using(var output=File.Create(tmp))new XmlSerializer(typeof(Diary)).Serialize(output,this);
       if(File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);
    }
}

partial class Good {
    Diary book=new Diary();
    string savePath;
    bool testing,blocked,saveError;
    double careAt,saveAt=60,idleAt=900,rewardAt,foodUntil,starsUntil,noticeEnds;
    int snack=-1,chats;
    string dayKey;
    Window panel;
    Border surface;
    string[] treats={"面包","棒棒糖","牛奶","大水"};
    string[] replies={"面包软乎乎的！","就甜这一次！","奶香浓浓的！","咕嘟咕嘟，喝饱啦！"};
    // 好感、心情、饱腹、精力、糖度
    int[,] gain={{2,4,16,0,-5},{2,10,8,0,20},{2,6,6,15,13},{2,3,0,22,-10}};
    void InitBook(bool test){
       testing=test;
       savePath=Path.Combine(test?Environment.CurrentDirectory:Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            test?"TestDiary-"+Guid.NewGuid().ToString("N"):"GoodPet","care.xml");
       if(!test&&File.Exists(savePath)){
          try{book=Diary.Load(savePath);}
          catch{
             try{book=Diary.Load(savePath+".bak");File.Move(savePath,savePath+".failed-"+DateTime.UtcNow.Ticks);}
             catch{blocked=true;saveError=true;}
          }
       }
       dayKey=Diary.Key(DateTime.Today);
    }
    void Keep(){
       if(!blocked){
          try{book.Save(savePath);saveError=false;}
          catch{saveError=true;}
       }
       saveAt=t+60;
       Refresh();
    }
    void Active(){followWords.Clear();idleAt=t+IdleSeconds();}
    string Address(){return book.Nick==""?"":book.Nick+"，";}
    string Chat(){
       int index=chats++;
       if(book.Food<25&&index%2==0)return Line("G025");
       if(book.Power<20&&index%2==0)return Line("G026");
       if(book.Joy<35&&index%2==0)return Line("G027");
       if(index%3==0&&book.Favorite!="")return Line("G028").Replace("{喜欢的歌}",book.Favorite);
       if(index%3==1&&book.Nick!="")return Line(Relation>=2?"G029":"G030").Replace("{昵称}",book.Nick);
       if(Relation>=1&&index%4==2)return Line("G031");
       return Line("G0"+(32+n++%9));
    }
    // The diary refreshes every second. Keep today's selected variant stable.
    string festivalCache,festivalCacheKey;
    string EventText(DateTime day){
       string key=book.EventKey(day);
       if(key=="")return "";
       string stamp=Diary.Key(day)+key;
       if(festivalCache==null||festivalCacheKey!=stamp){
          festivalCache=Line(key);festivalCacheKey=stamp;
       }
       return festivalCache.Replace("{周年数}",(day.Year-2017).ToString()).Replace("{称呼}",Address());
    }
    bool Celebrate(DateTime day,out string text){
       text="";
       if(book.Gift==Diary.Key(day)||book.EventKey(day)=="")return false;
       text=EventText(day);
       book.Gift=Diary.Key(day);book.Change(3,10,0,0);return true;
    }
    void Bond(){
       Active();
       if(t<rewardAt)return;
       rewardAt=t+30;book.Change(1,3,0,0);Keep();
    }
    Diary.Festival festival;
    double festiveUntil;
    void FestivalGreeting(DateTime today,string line){
       festival=book.Theme(today);
       React(Mood.Happy,3);Say(line);festiveUntil=starsUntil=t+5;if(line!="")until=t+5;
    }
    bool Special(DateTime today){
       string line;
       if(!Celebrate(today,out line))return false;
       FestivalGreeting(today,line);Keep();return true;
    }
    bool CanChat(){
       return desk==null&&songDialog==null&&hub==null&&!book.Quiet&&t>=idleAt&&!sleep&&!drag&&!IsMouseCaptured&&!menu.IsOpen&&
          (panel==null||!panel.IsVisible)&&t>=until&&mood==Mood.Idle;
    }
    void Everyday(){
       if(t-careAt<1)return;
       double oldSugar=book.Sugar;
       book.Pass(Math.Min(5,t-careAt)/60,sleep,travel);careAt=t;
       string threshold=SugarEgg(oldSugar,true);if(threshold!=null)Say(threshold,true);
       DateTime today=DateTime.Today;
       if(dayKey!=Diary.Key(today)){dayKey=Diary.Key(today);EnsureDay();Refresh();}
       if(!sleep&&!drag&&!IsMouseCaptured&&!menu.IsOpen&&mood==Mood.Idle&&t>=until&&book.Gift!=dayKey)
          Special(today);
       if(CanChat())IdleChat();
       if(surface!=null&&t>=noticeEnds&&Widget<StackPanel>("home").Visibility==Visibility.Visible)Notice(Hint());
       if(t>=saveAt)Keep();else Refresh();
    }
    DateTime? testFeedClock;
    DateTime FeedClock {get{return testFeedClock??DateTime.UtcNow;}}
    void Feed(int id){
       Active();
       DateTime now=FeedClock;
       if(book.WaitSeconds(now)>0){Refresh();return;}
       if((id<2&&book.Food>=99.5)||(id>=2&&book.Power>=99.5)){
          Say(SpeakFor(id<2?"full":"power"));Notice(words);return;
       }
       double before=book.Sugar;int prior=Sweet;
       book.NextFeedUtcTicks=now.AddMinutes(10).Ticks;
       book.Change(gain[id,0],gain[id,1],gain[id,2],gain[id,3],gain[id,4]);
       React(Mood.Happy,2.4);Say(id==1&&prior==100&&Eggs?Line("fullcandy"):SugarEgg(before)??SpeakFor(new[]{"bread","candy","milk","water"}[id],prior));snack=id;foodUntil=t+2.4;
       Active();Keep();Notice(words==""?treats[id]:treats[id]+"  ·  "+words);
    }
    void CheckIn(){
       Active();
       if(!book.Sign(DateTime.Today)){Notice("今天已经签过啦，明天见！");return;}
       React(Mood.Happy,2.8);starsUntil=t+3;Say(Line("G012").Replace("{连续天数}",book.Days.ToString()));
       Keep();Notice("签到成功   好感 +4   心情 +8");
    }
    void Nap(){
       Active();bool was=sleep;React(Mood.Idle,0);sleep=!was;
       if(sleep)napSugar=book.Sugar;
       Say(sleep?SpeakFor("nap"):WakeLine());Refresh();Notice(words);
    }
    void SugarNotice(string source,double before){
       if(surface==null)return;
       double added=Math.Round(book.Sugar-before,2);
       Notice(source+(added==0?"，糖度已满！":"   糖度 +"+added.ToString("0.##")));
    }
    void PlaySong(){PlayTrack(null);}
    void PlayTrack(Chart chart){
       Active();SetPose(Pose.Stand);React(Mood.Dance,5);
       DateTime now=FeedClock;
       double before=book.Sugar;
       bool ready=now.Ticks>=book.NextSongSugarUtcTicks;
       if(ready)book.NextSongSugarUtcTicks=now.AddMinutes(10).Ticks;
       book.Change(0,5,-2,-5,ready?random.Next(1,6):0);
       Keep();Say(SugarEgg(before)??SpeakFor(chart!=null&&DislikedSong(chart)?"sv":"play"));
       if(ready)SugarNotice("打歌",before);
       else if(surface!=null){
          int left=(int)Math.Min(600,Math.Ceiling((book.NextSongSugarUtcTicks-now.Ticks)/(double)TimeSpan.TicksPerSecond));
          Notice(string.Format("打歌加糖冷却中   {0:00}:{1:00}",left/60,left%60));
       }
    }
    void InitGreeting(){
       if(!Special(DateTime.Today)){
          Say(saveError?Line("G001"):book.Nick==""?Line("G002"):Line("G003").Replace("{昵称}",book.Nick));
          if(words!="")until=t+5;
       }
    }
    // Vector snacks are shared by the menu and the desktop feeding animation.
    void Treat(int id){
       const string edge="624452";
       if(id==0){
          P("M-15 -10 L-4 -16 C6 -22 24 -15 18 -5 L17 -4 V10 L6 16 H-13Z","E49A4F",2,edge);
          P("M-9 -11 L-2 -15 Q6 -18 13 -13",null,2.5,"FFD590");
          P("M7 2 L16 -3 V9 L7 14Z","C9773E",0);
          P("M-16 1 C-25 -7 -13 -15 -4 -13 C7 -13 14 -5 7 1 V14 Q7 17 4 17 H-13 Q-16 17 -16 14Z","F7B963",2,edge);
          P("M-13 0 C-20 -6 -12 -10 -5 -10 C3 -10 10 -5 4 0 V13 H-13Z","FFF3CE",0);
          E(-9,-4,1.6,1.3,"F3D598");E(0,7,1.4,1.7,"F3D598");E(-9,9,1,1,"F3D598");
       }else if(id==1){
          R(35,0,0);
          P("M0 4 V22",null,5.4,edge);P("M0 4 V22",null,2.4,"FFFDF7");
          E(0,-6,16,16,edge);E(0,-6,14,14,"F65886");
          P("M0 -6 C0 -10 6 -9 5 -4 C4 2 -6 1 -8 -5 C-11 -15 3 -21 10 -12 C16 -4 10 6 1 7",null,3.2,"FFF4AB");
          E(-9,-13,2,1.6,"FFFFFF");Pop();
       }else if(id==2){
          R(28,0,0);
          P("M-8 -10 Q-8 -14 -4 -15 L-3 -19 C-3 -23 3 -23 3 -19 L4 -15 Q8 -14 8 -10Z","FFCC72",2,edge);
          P("M-8 -6 Q-12 -3 -12 1 V15 Q-12 20 -7 20 H7 Q12 20 12 15 V1 Q12 -3 8 -6Z","D9F1FF",2,edge);
          P("M-10 5 Q-5 6 10 -4 V14 Q10 18 6 18 H-6 Q-10 18 -10 14Z","FFFDF1",0);
          P("M-9 -11 H9 Q12 -11 12 -8 Q12 -5 9 -5 H-9 Q-12 -5 -12 -8 Q-12 -11 -9 -11Z","9F96E2",2,edge);
          P("M-7 -8 H-3 M-8 0 V9",null,2,"FFFFFF");
          P("M4 0 H9 M6 5 H9 M4 10 H9 M6 15 H9",null,1.8,"7E79AE");Pop();
       }else{
          P("M-5 -16 H5 V-13 Q5 -11 8 -9 Q11 -7 10 -2 V12 Q12 19 6 19 H-6 Q-12 19 -10 12 V-2 Q-11 -7 -8 -9 Q-5 -11 -5 -13Z","E4F9FF",2,edge);
          P("M-9 -5 Q-5 -7 0 -5 T9 -5 V14 Q10 18 5 18 H-5 Q-10 18 -9 14Z","99D9F5",0);
          P("M-6 -20 Q-6 -21 -4 -21 H4 Q6 -21 6 -20 V-16 H-6Z","479CE4",1.9,edge);
          P("M-10 -2 Q0 0 10 -2 V9 Q0 11 -10 9Z","3988CF",1.4,"37609B");
          P("M0 0 C-1 2 -6 6 0 8 C6 6 1 2 0 0Z","FFFFFF",0);
          P("M-6 -5 Q-6 -8 -3 -9 M-6 12 V15 M-3 13 H7",null,1.8,"FFFFFF");
       }
    }
    void FestivalArt(){
       if(festival==Diary.Festival.Other)return;
       double phase=(5+t-festiveUntil)*3;
       for(int i=-1;i<=1;i+=2){
          T(120+i*92,70+4*Sin(phase+i));R(i*9+6*Sin(phase),0,0);
          switch(festival){
             case Diary.Festival.Spring:
                P("M-11 -15 H11 V15 H-11Z","EB5359",2,"94343D");
                P("M-10 -9 Q0 1 10 -9",null,2,"FFD27D");
                E(0,-3,4,4,"FFE19A");P("M-5 10 H5",null,2,"FFCD78");break;
             case Diary.Festival.Moon:
                if(i>0){
                   E(0,0,16,16,"E5AB59");E(0,0,14,14,"FFF2AF");
                   E(6,-5,3,3,"F9D889");E(-5,6,4,4,"F9D889");E(3,8,2,2,"F9D889");
                }else{
                   for(int k=0;k<10;k++){R(36*k,0,0);E(0,10,5,5,"BE703F");E(0,10,4,3.6,"F4B04E");Pop();}
                   E(0,0,11,11,"BD683C");E(0,0,9,9,"FFD477");
                   P("M-5 0 L0 -5 5 0 0 5Z","E89042",1.3,"BD683C");
                }
                break;
             case Diary.Festival.Qixi:
                Star(0,0,1.6+.18*Sin(phase*2+i),i>0?"FF98C6":"96CDFF");
                Heart(i*11,14,.55);break;
             case Diary.Festival.Arcaea:
                string color=i>0?"EF5485":"369FE3";
                P("M-10 10 Q-2 14 4 6 T14 0",null,3,color);
                R(10*Sin(phase),0,0);
                P("M-3 -17 L9 -5 -2 11 -11 -3Z",color,1.5,"534275");
                P("M-3 -15 L-1 -3 -9 -3Z","FFF7FC",0);
                P("M-1 -3 L7 -5 -2 9Z",i>0?"FFACC6":"96E6FF",0);Pop();break;
          }
          Pop();Pop();
       }
    }
    void Rewards(){
       if(drag||sleep)return;
       if(t<foodUntil&&snack>=0){
          T(204,184+5*Sin(t*6));R(9*Sin(t*4),0,0);Treat(snack);Pop();Pop();
       }
       if(t<festiveUntil)FestivalArt();
       if(t<starsUntil)for(int i=(t<festiveUntil&&festival!=Diary.Festival.Other?1:0);i<6;i++)
          Star(i%2==0?18:222,80+i*29+8*Sin(t*3+i),.68+.32*Sin(t*6+i),"FFDF77");
    }
    const string template=@"<Border xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" Background=""#FFFBF7"" BorderBrush=""#DCD1E2"" BorderThickness=""1.3"" CornerRadius=""20"" Padding=""18,14,18,16"" TextElement.FontFamily=""Microsoft YaHei UI"" TextElement.Foreground=""#392E4D"" TextElement.FontSize=""13"">
 <Border.Resources>
   <Style TargetType=""Button"">
     <Setter Property=""Foreground"" Value=""#473855""/><Setter Property=""Background"" Value=""#EEE8F6""/>
     <Setter Property=""Cursor"" Value=""Hand""/><Setter Property=""Padding"" Value=""10,7""/>
     <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""Button"">
       <Border x:Name=""bg"" Padding=""{TemplateBinding Padding}"" Background=""{TemplateBinding Background}"" CornerRadius=""11"">
         <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
       </Border>
       <ControlTemplate.Triggers>
         <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""bg"" Property=""Opacity"" Value="".78""/></Trigger>
         <Trigger Property=""IsPressed"" Value=""True""><Setter TargetName=""bg"" Property=""Opacity"" Value="".57""/></Trigger>
         <Trigger Property=""IsEnabled"" Value=""False""><Setter TargetName=""bg"" Property=""Background"" Value=""#E9E5EF""/><Setter Property=""Foreground"" Value=""#665B74""/></Trigger>
       </ControlTemplate.Triggers>
     </ControlTemplate></Setter.Value></Setter>
   </Style>
   <Style TargetType=""TextBox"">
     <Setter Property=""Background"" Value=""White""/><Setter Property=""Padding"" Value=""9,7""/>
     <Setter Property=""BorderBrush"" Value=""#C9BFD8""/><Setter Property=""Margin"" Value=""0,6,0,13""/>
     <Setter Property=""FontSize"" Value=""14""/>
   </Style>
 </Border.Resources>
 <StackPanel>
   <DockPanel x:Name=""handle"" Margin=""0,0,0,13"">
      <Button x:Name=""close"" DockPanel.Dock=""Right"" Background=""Transparent"" FontSize=""19"" Padding=""6,0"" ToolTip=""关闭手账"" Content=""×""/>
      <Button x:Name=""settings"" DockPanel.Dock=""Right"" Background=""#F0EBF6"" Content=""我的偏好"" FontSize=""12"" Margin=""0,0,5,0""/>
      <TextBlock Text=""古德的养成手账"" FontSize=""18"" FontWeight=""Bold"" VerticalAlignment=""Center""/>
   </DockPanel>
   <StackPanel x:Name=""home"">
     <Border Background=""#EEE8FA"" CornerRadius=""15"" Padding=""9,8,12,8"">
       <Grid>
         <Grid.ColumnDefinitions><ColumnDefinition Width=""76""/><ColumnDefinition/><ColumnDefinition Width=""86""/></Grid.ColumnDefinitions>
         <Image x:Name=""portrait"" Width=""72"" Height=""70"" Stretch=""Uniform""/>
         <StackPanel Grid.Column=""1"" VerticalAlignment=""Center"" Margin=""8,0,0,0"">
           <TextBlock x:Name=""stage"" FontSize=""17"" FontWeight=""Bold""/>
           <TextBlock x:Name=""streak"" Margin=""0,5,0,0"" Foreground=""#68587E"" FontSize=""12""/>
         </StackPanel>
         <Button x:Name=""sign"" Grid.Column=""2"" VerticalAlignment=""Center"" Padding=""6,10"" FontWeight=""Bold"" Background=""#72559F"" Foreground=""White"" Content=""今日签到"" ToolTip=""每天一次，好感 +4，心情 +8""/>
       </Grid>
     </Border>
     <StackPanel Margin=""6,12,6,10"">
      <Grid Height=""27"" ToolTip=""好感度没有上限，满格后仍会继续累积。"">
       <Grid.ColumnDefinitions><ColumnDefinition Width=""57""/><ColumnDefinition/><ColumnDefinition Width=""Auto"" MinWidth=""39""/></Grid.ColumnDefinitions>
       <TextBlock Text=""好感度"" VerticalAlignment=""Center"" FontWeight=""Medium""/>
       <Border Grid.Column=""1"" Background=""#EDE7E9"" Height=""9"" CornerRadius=""5"">
         <Grid x:Name=""loveTrack"">
           <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition/></Grid.ColumnDefinitions>
           <Border x:Name=""bar0"" CornerRadius=""5"" Background=""#DB7897""/>
         </Grid>
       </Border>
       <Viewbox Grid.Column=""2"" StretchDirection=""DownOnly"" HorizontalAlignment=""Right"" Margin=""7,0,0,0"" MaxWidth=""115"">
         <TextBlock x:Name=""val0"" FontWeight=""Bold""/>
       </Viewbox>
      </Grid>
<Grid Height=""27"">
       <TextBlock Text=""心情"" VerticalAlignment=""Center"" FontWeight=""Medium""/>
       <Border Background=""#EDE7E9"" Margin=""57,0,39,0"" Height=""9"" CornerRadius=""5"">
         <Border x:Name=""bar1"" HorizontalAlignment=""Left"" CornerRadius=""5"" Background=""#ECAB50""/>
       </Border>
       <TextBlock x:Name=""val1"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" FontWeight=""Bold""/>
      </Grid>
<Grid Height=""27"">
       <TextBlock Text=""饱腹"" VerticalAlignment=""Center"" FontWeight=""Medium""/>
       <Border Background=""#EDE7E9"" Margin=""57,0,39,0"" Height=""9"" CornerRadius=""5"">
         <Border x:Name=""bar2"" HorizontalAlignment=""Left"" CornerRadius=""5"" Background=""#69ADA0""/>
       </Border>
       <TextBlock x:Name=""val2"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" FontWeight=""Bold""/>
      </Grid>
<Grid Height=""27"">
       <TextBlock Text=""精力"" VerticalAlignment=""Center"" FontWeight=""Medium""/>
       <Border Background=""#EDE7E9"" Margin=""57,0,39,0"" Height=""9"" CornerRadius=""5"">
         <Border x:Name=""bar3"" HorizontalAlignment=""Left"" CornerRadius=""5"" Background=""#9682D3""/>
       </Border>
       <TextBlock x:Name=""val3"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" FontWeight=""Bold""/>
      </Grid>
      <Grid Height=""27"">
       <TextBlock Text=""糖度"" VerticalAlignment=""Center"" FontWeight=""Medium"" ToolTip=""清醒时每小时下降 4.2 点，打盹时每小时下降 21 点。""/>
       <Border Background=""#EDE7E9"" Margin=""57,0,39,0"" Height=""9"" CornerRadius=""5"">
         <Border x:Name=""bar4"" HorizontalAlignment=""Left"" CornerRadius=""5"" Background=""#DF78B6""/>
       </Border>
       <TextBlock x:Name=""val4"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" FontWeight=""Bold""/>
      </Grid>
     </StackPanel>
     <DockPanel Margin=""2,4,0,9"">
       <TextBlock x:Name=""feedHint"" DockPanel.Dock=""Right"" Text=""每 10 分钟可投喂一次"" Foreground=""#826F88"" VerticalAlignment=""Center"" FontSize=""12""/>
       <TextBlock Text=""下午茶"" FontSize=""15"" FontWeight=""Bold""/>
     </DockPanel>
     <UniformGrid Columns=""4"" Margin=""-3,0,-3,0"">
      <Button x:Name=""feed0"" Background=""#FBEBD8"" Padding=""1,9"" Margin=""3,0"" FontSize=""12"">
         <StackPanel><Image Width=""39"" Height=""39"" x:Name=""art0""/><TextBlock Text=""面包"" Margin=""0,4,0,0"" HorizontalAlignment=""Center""/></StackPanel>
       </Button>
<Button x:Name=""feed1"" Background=""#FCE5E9"" Padding=""1,9"" Margin=""3,0"" FontSize=""12"">
         <StackPanel><Image Width=""39"" Height=""39"" x:Name=""art1""/><TextBlock Text=""棒棒糖"" Margin=""0,4,0,0"" HorizontalAlignment=""Center""/></StackPanel>
       </Button>
<Button x:Name=""feed2"" Background=""#EDE5F6"" Padding=""1,9"" Margin=""3,0"" FontSize=""12"">
         <StackPanel><Image Width=""39"" Height=""39"" x:Name=""art2""/><TextBlock Text=""牛奶"" Margin=""0,4,0,0"" HorizontalAlignment=""Center""/></StackPanel>
       </Button>
<Button x:Name=""feed3"" Background=""#DFF0FB"" Padding=""1,9"" Margin=""3,0"" FontSize=""12"">
         <StackPanel><Image Width=""39"" Height=""39"" x:Name=""art3""/><TextBlock Text=""大水"" Margin=""0,4,0,0"" HorizontalAlignment=""Center""/></StackPanel>
       </Button>
     </UniformGrid>
     <UniformGrid Columns=""2"" Margin=""-4,13,-4,1"">
       <Button x:Name=""pet"" Margin=""4,0"" Padding=""9,9"" Content=""摸摸头"" Background=""#F9E3EB""/>
       <Button x:Name=""rest"" Margin=""4,0"" Padding=""9,9"" Content=""打个盹""/>
     </UniformGrid>
   </StackPanel>
   <StackPanel x:Name=""profile"" Visibility=""Collapsed"" Margin=""3,0"">
     <TextBlock Text=""让我记住你"" FontWeight=""Bold"" FontSize=""17"" Margin=""0,5,0,12""/>
     <TextBlock Text=""怎么称呼你（最多 6 个字）""/><TextBox x:Name=""nick"" MaxLength=""6""/>
     <TextBlock Text=""你喜欢的事物或曲目（最多 8 个字）""/><TextBox x:Name=""favorite"" MaxLength=""8""/>
     <TextBlock Text=""生日（选填，例如 06-18）""/><TextBox x:Name=""birth"" MaxLength=""5""/>
     <CheckBox x:Name=""quiet"" Content=""关闭主动搭话"" Margin=""0,2,0,6""/>
     <TextBlock FontSize=""12"" Foreground=""#756485"" Text=""默认每 15 分钟主动搭话一次，打盹时保持安静。"" TextWrapping=""Wrap""/>
     <Button x:Name=""save"" Margin=""0,15,0,2"" Content=""保存偏好"" Foreground=""White"" Background=""#72559F"" Padding=""8,10""/>
   </StackPanel>
   <TextBlock x:Name=""note"" Foreground=""#785C83"" FontSize=""12"" TextAlignment=""Center"" Margin=""0,13,0,0"" TextWrapping=""Wrap""/>
 </StackPanel>
</Border>";
    T Widget<T>(string id) where T:FrameworkElement {return (T)surface.FindName(id);}
    Button Btn(string id){return Widget<Button>(id);}
    void On(string id,Action action){Btn(id).Click+=delegate{Active();action();};}
    void Notice(string value){
       noticeEnds=t+4;
       if(surface!=null)SetDialogue(Widget<TextBlock>("note"),saveError?"存档无法写入，本次进度可能丢失。":value);
    }
    RenderTargetBitmap Illustration(int index){
       int w=index<0?208:48,h=index<0?190:48;
       var visual=new DrawingVisual();
       using(var ctx=visual.RenderOpen()){
          d=ctx;
          if(index<0){
             T(-16,-39);RearHair(0,0);Head(0,0);Pop();
          }else{T(24,25);Treat(index);Pop();}
          d=null;
       }
       var bmp=new RenderTargetBitmap(w*2,h*2,192,192,PixelFormats.Pbgra32);bmp.Render(visual);bmp.Freeze();return bmp;
    }
    int pictured=-1;
    void Refresh(){
       if(desk!=null && unlockedTier!=Affinity)SetTalkLevel(SelectedTalkTier());
       if(surface==null)return;
       if(pictured!=suit){Widget<Image>("portrait").Source=Illustration(-1);pictured=suit;}
       Widget<TextBlock>("stage").Text=book.Stage;
       bool done=string.CompareOrdinal(book.Stamp,Diary.Key(DateTime.Today))>=0;
       Widget<TextBlock>("streak").Text=book.Stamp==""?"今天开始记录":(done||book.Stamp==Diary.Key(DateTime.Today.AddDays(-1))?"连续签到 ":"上次连续 ")+book.Days+" 天";
       Btn("sign").Content=done?"今天已签":"今日签到";Btn("sign").IsEnabled=!done;
       Btn("rest").Content=sleep?"叫醒古德":"打个盹";
       int left=book.WaitSeconds(FeedClock);
       Widget<TextBlock>("feedHint").Text=left==0?"每 10 分钟可投喂一次":
          string.Format("下次投喂  {0:00}:{1:00}",left/60,left%60);
       double[] vals={book.Love,book.Joy,book.Food,book.Power,book.Sugar};
       for(int i=0;i<treats.Length;i++)Btn("feed"+i).IsEnabled=left==0;
       double filled=Math.Min(100,book.Love);
       var columns=Widget<Grid>("loveTrack").ColumnDefinitions;
       columns[0].Width=new GridLength(filled,GridUnitType.Star);
       columns[1].Width=new GridLength(100-filled,GridUnitType.Star);
       for(int i=0;i<vals.Length;i++){
          Widget<TextBlock>("val"+i).Text=Math.Round(vals[i],MidpointRounding.AwayFromZero).ToString("0");
          if(i!=0)Widget<Border>("bar"+i).Width=221*vals[i]/100.0;
       }
       if(saveError)Notice("");
    }
    string Hint(){
       string line=EventText(DateTime.Today);
       if(line!="")return line;
       if(sleep)return "正在打盹，每分钟恢复 2 点精力。";
       if(book.Food<25)return "肚子在咕咕叫，想吃块点心。";
       if(book.Power<20)return "有点困了，打个盹吧。";
       if(book.Joy<35)return "想要你摸摸头。";
       return Address()+(book.Favorite==""?"今天也一起听歌吧。":"还记得你喜欢"+book.Favorite+"。");
    }
    void Profile(bool show){
       Widget<StackPanel>("home").Visibility=show?Visibility.Collapsed:Visibility.Visible;
       Widget<StackPanel>("profile").Visibility=show?Visibility.Visible:Visibility.Collapsed;
       Btn("settings").Content=show?"返回手账":"我的偏好";
       if(show){
          Widget<TextBox>("nick").Text=book.Nick;Widget<TextBox>("favorite").Text=book.Favorite;
          Widget<TextBox>("birth").Text=book.Birthday;Widget<CheckBox>("quiet").IsChecked=book.Quiet;
       }
       Notice(show?"只保存在这台电脑，留空可清除对应内容。":Hint());
    }
    void SaveProfile(){
       string md=Widget<TextBox>("birth").Text.Trim().Replace('/','-');
       DateTime date;
       if(md!=""){
          if(!DateTime.TryParseExact("2000-"+md,"yyyy-M-d",CultureInfo.InvariantCulture,DateTimeStyles.None,out date)){
             Notice("请输入有效的月和日，例如 06-18。");return;
          }
          md=Diary.MD(date);
       }
       book.Nick=Widget<TextBox>("nick").Text.Trim();book.Favorite=Widget<TextBox>("favorite").Text.Trim();
       book.Birthday=md;book.Quiet=Widget<CheckBox>("quiet").IsChecked==true;
       Keep();Profile(false);
       if(!Special(DateTime.Today))Say(Line("G004").Replace("{称呼}",Address()));
       Notice(saveError?"":Hint());
    }
    void OpenBook(){
       Active();
       if(panel!=null){panel.Activate();return;}
       surface=(Border)XamlReader.Parse(template);
       panel=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
          Title="古德的养成手账",Owner=win,AllowsTransparency=true,Background=null,Width=368,
          SizeToContent=SizeToContent.Height,Topmost=win.Topmost,Content=surface,ShowActivated=!testing,
          UseLayoutRounding=true,WindowStartupLocation=WindowStartupLocation.Manual};
       if(Area.Height<530)surface.LayoutTransform=new ScaleTransform(1,Area.Height/530);
       panel.Left=Limit(win.Left>=Area.Left+380?win.Left-380:win.Left+win.Width+10,Area.Left,Area.Right-368);
       panel.Top=Limit(win.Top+win.Height-470,Area.Top,Area.Bottom-510);
       panel.Closed+=delegate{Active();surface=null;panel=null;pictured=-1;};
       panel.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Escape)panel.Close();};
       Widget<DockPanel>("handle").MouseLeftButtonDown+=delegate{panel.DragMove();};
       On("close",()=>panel.Close());
       On("settings",()=>Profile(Widget<StackPanel>("home").Visibility==Visibility.Visible));
       On("save",SaveProfile);On("sign",CheckIn);On("rest",Nap);
       On("pet",delegate{Tap(120,95);Notice(words);Refresh();});
       for(int i=0;i<treats.Length;i++){
          int j=i;On("feed"+j,()=>Feed(j));
          ToolTipService.SetShowOnDisabled(Btn("feed"+j),true);
          Widget<Image>("art"+j).Source=Illustration(j);
          Btn("feed"+j).ToolTip="好感 +"+gain[j,0]+"   心情 +"+gain[j,1]+(gain[j,2]>0?"   饱腹 +"+gain[j,2]:"")+(gain[j,3]>0?"   精力 +"+gain[j,3]:"")+"   糖度 "+gain[j,4].ToString("+0;-0;0");
       }
       Profile(false);Refresh();panel.Show();panel.UpdateLayout();
       panel.Top=Limit(win.Top+win.Height-panel.ActualHeight,Area.Top,Area.Bottom-panel.ActualHeight-4);
    }
    void Snapshot(string file){
       panel.UpdateLayout();
       var bmp=new RenderTargetBitmap((int)Math.Ceiling(surface.ActualWidth*2),(int)Math.Ceiling(surface.ActualHeight*2),192,192,PixelFormats.Pbgra32);
       bmp.Render(surface);SavePng(bmp,file);
    }
    void Click(string id){Btn(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    void TestFestivals(){
       var dates=new[]{new DateTime(2027,2,6),new DateTime(2027,3,9),new DateTime(2027,8,8),new DateTime(2027,9,15)};
       var titles=new[]{"春节","Arcaea 10 周年","七夕","中秋"};
       var colors=new[]{"FFF0DE","EEE9FC","FFEAF1","FFF4D6"};
       var visual=new DrawingVisual();
       book=new Diary();t=100;suit=0;gx=gy=0;foodUntil=0;pose=Pose.Stand;
       using(var ctx=visual.RenderOpen()){
          d=ctx;d.DrawRectangle(B("FFFDFA"),null,new Rect(0,0,1040,354));
          for(int i=0;i<4;i++){
             DateTime day=dates[i];double love=book.Love;book.Joy=60;
             string line;Check(Celebrate(day,out line),"当天可领取");
             Check(line.Contains(titles[i])&&book.Love==love+3&&book.Joy==70,"节日奖励 "+titles[i]);
             string again;Check(!Celebrate(day,out again)&&book.Love==love+3&&book.Joy==70,"节日去重");
             FestivalGreeting(day,line);t+=.72;
             T(10+260*i,9);
             d.DrawRoundedRectangle(B(colors[i]),null,new Rect(0,0,240,336),19,19);
             label(day.ToString("yyyy.MM.dd",CultureInfo.InvariantCulture),120,20,14,"655371");
             T(0,32);DrawPet();Pop();Pop();
          }
          d=null;
       }
       var bitmap=new RenderTargetBitmap(1560,531,144,144,PixelFormats.Pbgra32);
       bitmap.Render(visual);SavePng(bitmap,"festivals.png");
       Check(EventText(new DateTime(2026,3,9)).Contains("9 周年"),"周年递增");
       Check(EventText(new DateTime(2025,8,29)).Contains("七夕")&&EventText(new DateTime(2025,10,6)).Contains("中秋"),"闰六月");
       Check(EventText(new DateTime(2026,2,17)).Contains("春节")&&EventText(new DateTime(2026,8,19)).Contains("七夕")&&EventText(new DateTime(2026,9,25)).Contains("中秋"),"2026 农历");
       for(int year=2018;year<=2099;year++){
          int[] counts=new int[5];
          for(DateTime day=new DateTime(year,1,1);day.Year==year;day=day.AddDays(1))counts[(int)book.Theme(day)]++;
          for(int k=1;k<counts.Length;k++)Check(counts[k]==1,"节日次数 "+year+" "+k);
       }
       foreach(DateTime day in dates){book.Birthday=Diary.MD(day);Check(EventText(day).Contains("生日"),"生日优先");}
    }
    void TestSnacks(){
       var visual=new DrawingVisual();
       suit=0;pose=Pose.Stand;drag=travel=roam=false;gx=gy=0;t=100;starsUntil=festiveUntil=0;
       using(var ctx=visual.RenderOpen()){
          d=ctx;d.DrawRectangle(B("FFFDFA"),null,new Rect(0,0,780,320));
          string[] colors={"F2EEF7","FDE8ED","E6F2FA"};
          for(int i=0;i<3;i++){
             T(10+260*i,10);
             d.DrawRoundedRectangle(B(colors[i]),null,new Rect(0,0,240,300),18,18);
             React(i==0?Mood.Idle:Mood.Happy,2.4);Say(i==0?"古德一点也不糖":replies[i]);
             snack=i;foodUntil=i==0?0:t+2.4;t+=.65;DrawPet();Pop();
          }
          d=null;
       }
       var bitmap=new RenderTargetBitmap(1170,480,144,144,PixelFormats.Pbgra32);
       bitmap.Render(visual);SavePng(bitmap,"snacks.png");
    }
    void TestCare(){
       Directory.CreateDirectory(Path.GetDirectoryName(savePath));
       File.WriteAllText(savePath,"<Diary><Love>42</Love><Food>65</Food><NextFeedUtcTicks>123</NextFeedUtcTicks></Diary>");
       var legacy=Diary.Load(savePath);
       Check(legacy.Love==42&&legacy.Food==65&&legacy.NextFeedUtcTicks==123&&legacy.Sugar==0&&legacy.NextTomatoUtcTicks==0&&legacy.NextSongSugarUtcTicks==0,"旧存档兼容");
       book=new Diary();sleep=false;mood=Mood.Idle;gx=gy=0;roam=false;rewardAt=0;
       OpenBook();Snapshot("care.png");
       double initialLove=book.Love;
       book.Love=1234567;Refresh();Snapshot("love.png");
       Check(Widget<TextBlock>("val0").Text=="1234567" && Math.Abs(Widget<Border>("bar0").ActualWidth-Widget<Grid>("loveTrack").ActualWidth)<1,"好感度长数字与满格显示");
       book.Love=initialLove;Refresh();Click("settings");Snapshot("profile.png");
       Widget<TextBox>("nick").Text="小雨";Widget<TextBox>("favorite").Text="蓝莓";
       Widget<TextBox>("birth").Text="02-30";Click("save");Check(book.Nick=="","生日校验");
       Widget<TextBox>("birth").Text=Diary.MD(DateTime.Today);Click("save");
       Check(book.Gift==Diary.Key(DateTime.Today)&&EventText(DateTime.Today).Contains("小雨"),"生日");
       Check(!Special(DateTime.Today),"彩蛋去重");chats=0;Check(Chat().Contains("蓝莓")&&Chat().Contains("小雨"),"记忆");
       Click("sign");Check(book.Days==1&&!Btn("sign").IsEnabled,"签到");
       var data=Diary.Load(savePath);Check(data.Nick=="小雨"&&!data.Sign(DateTime.Today),"读档去重");
       Check(data.Sign(DateTime.Today.AddDays(1))&&data.Days==2,"连续签到");
       Check(data.Sign(DateTime.Today.AddDays(3))&&data.Days==1,"签到中断");
       DateTime start=DateTime.UtcNow;testFeedClock=start;
       book.Sugar=15;book.Food=100;book.Power=100;Click("feed0");Click("feed3");Click("feed1");Click("feed2");
       Check(book.WaitSeconds(start)==0&&book.Sugar==15,"拒绝投喂不触发冷却或改变糖度");
       book.Food=30;book.Power=20;book.Joy=45;
       Check(Btn("feed0").ToolTip.ToString().Contains("糖度 -5")&&Btn("feed3").ToolTip.ToString().Contains("糖度 -10"),"降糖提示");
       int[,] expected={{49,46,20,10},{59,54,20,30},{65,60,35,43},{68,60,57,33}};
       for(int i=0;i<4;i++){
          DateTime now=start.AddMinutes(i*10);
          testFeedClock=now;Refresh();
          Check(Btn("feed"+i).IsEnabled,"到期恢复");
          double love=book.Love;
          Click("feed"+i);
          Check(book.Love==love+2&&book.Joy==expected[i,0]&&book.Food==expected[i,1]&&book.Power==expected[i,2]&&book.Sugar==expected[i,3],treats[i]+"的投喂效果");
          Check(Widget<TextBlock>("val4").Text==book.Sugar.ToString(),"糖度显示");
          for(int j=0;j<4;j++)Check(!Btn("feed"+j).IsEnabled,"所有投喂共用冷却");
          Check(Widget<TextBlock>("feedHint").Text.Contains("10:00"),"冷却显示");
          if(i==0)Snapshot("cooldown.png");
          book=Diary.Load(savePath);
          Check(book.Sugar==expected[i,3],"糖度存档");
          Check(book.WaitSeconds(now.AddMinutes(5))==300,"重启继续倒计时");
          testFeedClock=now.AddMinutes(10).AddMilliseconds(-1);
          double before=book.Love;
          Feed((i+1)%4);
          Check(book.Love==before&&book.Sugar==expected[i,3]&&Widget<TextBlock>("feedHint").Text.Contains("00:01"),"到期前禁止重复投喂");
       }
       testFeedClock=start.AddMinutes(40);Refresh();
       Check(book.Power==57&&book.Food==60&&book.Joy==68&&book.Sugar==33,"四种投喂");
       Notice("糖度 33  ·  面包 -5，大水 -10");Snapshot("sugar.png");
       Click("rest");Check(sleep,"打盹");book.Pass(10,true,false);Check(book.Power==77&&Math.Abs(book.Sugar-29.5)<1e-8,"打盹恢复与五倍降糖");
       Click("rest");Check(!sleep,"醒来");
       double oldLove=book.Love;Click("pet");Click("pet");Check(book.Love==oldLove+1,"互动冷却");
       DateTime played=FeedClock;
       double priorSugar=book.Sugar;
       long feedDue=book.NextFeedUtcTicks,tomatoDue=book.NextTomatoUtcTicks;
       PlaySong();Check(book.Power==72,"打歌消耗");
       double earned=book.Sugar-priorSugar;
       Check(earned>=1&&earned<=5&&earned==Math.Truncate(earned),"打歌糖度范围");
       book=Diary.Load(savePath);
       long songDue=played.AddMinutes(10).Ticks;
       Check(book.NextSongSugarUtcTicks==songDue&&book.Sugar==priorSugar+earned,"保存打歌加糖和独立冷却");
       book.Pass(10,false,false);
       Check(book.Joy<77&&book.Food<58&&Math.Abs(book.Sugar-28.8-earned)<1e-8,"清醒时正常降糖");
       priorSugar=book.Sugar;
       double priorPower=book.Power;
       testFeedClock=played.AddMinutes(10).AddTicks(-1);
       PlaySong();
       Check(book.Sugar==priorSugar&&book.NextSongSugarUtcTicks==songDue&&book.Power==priorPower-5,"冷却仅限制加糖且不续期");
       testFeedClock=played.AddMinutes(10);
       PlaySong();
       Check(book.Sugar>=priorSugar+1&&book.Sugar<=priorSugar+5&&book.NextSongSugarUtcTicks==played.AddMinutes(20).Ticks,"打歌加糖十分钟到期");
       testFeedClock=played.AddMinutes(20);book.Sugar=99.5;PlaySong();
       Check(book.Sugar==100&&book.NextFeedUtcTicks==feedDue&&book.NextTomatoUtcTicks==tomatoDue,"打歌加糖封顶，投喂与番茄独立");
       foreach(int index in new[]{0,3}){
          book.Sugar=3;book.Food=book.Power=40;
          testFeedClock=FeedClock.AddMinutes(10);
          Feed(index);Check(book.Sugar==0&&Diary.Load(savePath).Sugar==0,"投喂降糖不低于零");
       }
       Click("close");Check(panel==null,"关闭手账");OpenBook();Click("settings");
       Check(Widget<TextBox>("nick").Text=="小雨"&&Widget<TextBox>("favorite").Text=="蓝莓","偏好回填");
       Widget<CheckBox>("quiet").IsChecked=true;Click("save");
       Check(Diary.Load(savePath).Quiet,"保存免打扰");
       panel.Close();book.Quiet=false;React(Mood.Idle,0);
       Active();Check(!CanChat(),"等待时长");t=idleAt+1;Check(CanChat(),"主动搭话");
       book.Quiet=true;Check(!CanChat(),"安静模式");book.Quiet=false;sleep=true;Check(!CanChat(),"睡眠勿扰");sleep=false;
       book.Birthday="";Check(EventText(new DateTime(2026,12,25)).Contains("圣诞"),"节日");
       double priorLove=book.Love;
       book.Change(200,200,-200,-200,200);
       Check(book.Love==priorLove+200&&book.Joy==100&&book.Food==0&&book.Power==0&&book.Sugar==100,"仅好感度无上限");
       book.Save(savePath);book=Diary.Load(savePath);
       Check(book.Love==priorLove+200&&book.Stage=="心有灵犀","超过 100 后存档仍保留完整好感度");
       book.Change(1,0,0,0);Check(book.Love==priorLove+201,"满格后继续增加");
       book.Pass(60,false,true);
       Check(Math.Abs(book.Sugar-95.8)<1e-8 && Math.Abs(book.Joy-83.8)<1e-8,"饥饿、低精力与散步不加速降糖");
       book.Pass(60,true,false);
       Check(Math.Abs(book.Sugar-74.8)<1e-8 && book.Love==priorLove+201,"打盹五倍降糖且好感不衰减");
       book.Change(-book.Love-1,0,0,0);Check(book.Love==0,"好感不为负");
       foreach(bool nap in new[]{false,true}){
          var timerBook=new Diary{Sugar=100};
          double seconds=100*3600/(nap?21:4.2);
          timerBook.Pass((seconds-1)/60,nap,false);
          Check(timerBook.Sugar>0,"归零前一秒仍有糖度");
          timerBook.Pass(2.0/60,nap,false);timerBook.Pass(60,nap,false);
          Check(timerBook.Sugar==0,"糖度归零后不再下降");
       }
       TestSnacks();TestFestivals();TestMusic();
       foreach(string path in new[]{savePath,savePath+".bak"})if(File.Exists(path))File.Delete(path);
       Directory.Delete(Path.GetDirectoryName(savePath));
    }
}


