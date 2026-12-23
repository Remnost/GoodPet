using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Good {
   const string SongQuestion="古德今天打什么歌";
   static readonly string[] LikeSong={"神曲神谱我懂得欣赏","还是你选的歌不烧心","你怎么知道我想打这歌"};
   static readonly string[] OtherSong={"感觉不如《{0}》","还是《{0}》最好玩","我觉得《{0}》更不错"};
   class SongRound {
      public Chart Pick;
      public Chart[] Alternatives=new Chart[2];
      public string[] Text=new string[3];
      public int Like;
   }
   Window songDialog;
   Border songView;
   SongRound round;
   string previousPick;
   T SongPart<T>(string name) where T:FrameworkElement{return (T)songView.FindName(name);}
   static bool CanSuggest(Chart c){
      return (c.Side=="1"||c.Side=="4")&&c.CanTag&&c.SV=="无";
   }
   static bool DislikedSong(Chart c){
      return (c.Side=="0"||c.Side=="2"||c.Side=="3")&&c.CanTag&&c.SV=="有";
   }
   string ReactionTo(Chart c){
      return Line(DislikedSong(c)?"G054":CanSuggest(c)?"G055":c.CC>=Chart.Cut?"G056":"G057");
   }
   SongRound ChooseSongs(IEnumerable<Chart> charts,string previous){
      var songs=charts.GroupBy(c=>c.Name,StringComparer.OrdinalIgnoreCase).ToList();
      var pool=songs.Where(g=>g.Any(CanSuggest)).ToList();
      if(pool.Count==0||songs.Count<3)return null;
      if(pool.Count>1)pool.RemoveAll(g=>g.Key==previous);
      var group=pool[random.Next(pool.Count)];
      var picks=group.Where(CanSuggest).ToArray();
      var r=new SongRound{Pick=picks[random.Next(picks.Length)],Like=random.Next(LikeSong.Length)};
      r.Text[0]=LikeSong[r.Like];
      songs.Remove(group);
      var styles=new List<int>{0,1,2};
      for(int i=0;i<2;i++){
         int j=random.Next(songs.Count);
         var versions=songs[j].Where(v=>v.CanTag).ToArray();
         if(versions.Length==0)versions=songs[j].ToArray();
         var c=versions[random.Next(versions.Length)];
         songs.RemoveAt(j);
         int k=random.Next(styles.Count);
         r.Text[i+1]=string.Format(OtherSong[styles[k]],c.Name);
         styles.RemoveAt(k);r.Alternatives[i]=c;
      }
      return r;
   }
   string WhySong(Chart c){
      Entry best;
      bool played=engine.Best.TryGetValue(c.Key,out best);
      string key=played&&best.Points>=10000000?"G043":
         played&&best.Points>=9750000&&best.Points<9800000?"G044":
         c.CC>=Chart.Cut?"G045":c.Notes>=1300?"G046":c.CC<9?"G047":"G0"+random.Next(48,51);
      return Line(key).Replace("{侧别}",c.SideText).Replace("{定数}",CC(c.CC))
         .Replace("{物量}",ArcEngine.N(c.Notes)).Replace("{难度}",c.Diff)
         .Replace("{分差}",played?ArcEngine.N(9800000-best.Points):"");
   }
   void ShowSongText(string id,string value){
      SetDialogue(SongPart<TextBlock>(id),value);
      SongPart<DockPanel>(id+"Message").Visibility=value==""?Visibility.Collapsed:Visibility.Visible;
   }
   void OpenSongDialog(){
      Active();
      if(songDialog!=null){songDialog.Activate();return;}
      songView=(Border)XamlReader.Parse(ArcEngine.Resource("SongDialog.xaml"));
      songDialog=new Window{Title=SongQuestion,Owner=win,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
         ShowInTaskbar=false,ShowActivated=!testing,Topmost=win.Topmost,AllowsTransparency=true,Background=null,
         Content=songView,SizeToContent=SizeToContent.WidthAndHeight,WindowStartupLocation=WindowStartupLocation.Manual};
      InitStamps();
      InitNotices();
      songDialog.Closed+=delegate{ClearReactionPlans();pickerTarget=null;songDialog=null;songView=null;round=null;Active();};
      SongPart<FrameworkElement>("grip").MouseLeftButtonDown+=delegate{songDialog.DragMove();};
      SongPart<Button>("dismiss").Click+=delegate{songDialog.Close();};
      SongPart<Button>("reroll").Click+=delegate{NewSongRound();};
      for(int i=0;i<3;i++){
         int index=i;SongPart<Button>("option"+i).Click+=delegate{AnswerSong(index);};
      }
      songDialog.PreviewKeyDown+=(o,e)=>{
         if(e.Key==Key.Escape){e.Handled=true;if(pickerTarget!=null)HideStampPicker();else songDialog.Close();return;}
         if(e.Key>=Key.D1&&e.Key<=Key.D3){e.Handled=true;AnswerSong(e.Key-Key.D1);}
         else if(e.Key>=Key.NumPad1&&e.Key<=Key.NumPad3){e.Handled=true;AnswerSong(e.Key-Key.NumPad1);}
      };
      NewSongRound();songDialog.Show();
   }
   void FitSongDialog(){
      songView.LayoutTransform=Transform.Identity;
      songView.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
      double height=songView.DesiredSize.Height;
      double zoom=Math.Min(1,Math.Min((Area.Width-20)/songView.Width,(Area.Height-20)/height));
      songView.LayoutTransform=new ScaleTransform(zoom,zoom);
      double w=songView.Width*zoom,h=height*zoom;
      songDialog.Left=double.IsNaN(songDialog.Left)?Area.Left+(Area.Width-w)/2:Limit(songDialog.Left,Area.Left,Area.Right-w);
      songDialog.Top=double.IsNaN(songDialog.Top)?Area.Top+(Area.Height-h)/2:Limit(songDialog.Top,Area.Top,Area.Bottom-h);
   }
   void NewSongRound(){
      Active();
      round=ChooseSongs(engine.Charts.Values,previousPick);
      ShowSongRound();
   }
   void ShowSongRound(){
      ResetStamps();
      SongPart<Image>("portrait").Source=Illustration(-1);
      SongPart<StackPanel>("result").Visibility=Visibility.Collapsed;
      SongPart<StackPanel>("choices").Visibility=SongPart<Grid>("track").Visibility=round==null?Visibility.Collapsed:Visibility.Visible;
      if(round==null){
         ShowSongText("reason",Line("G042"));
         FitSongDialog();return;
      }
      var c=round.Pick;previousPick=c.Name;
      SongPart<TextBlock>("title").Text=c.Name;
      SongPart<TextBlock>("title").FontSize=c.Name.Length>34?22:28;
      SongPart<TextBlock>("artist").Text=c.Artist;
      SongPart<TextBlock>("diff").Text=c.Label;
      SongPart<TextBlock>("tags").Text="定数 "+CC(c.CC)+"    ·    "+c.Tags;
      ShowSongText("reason",WhySong(c));
      for(int i=0;i<3;i++){
         var button=SongPart<Button>("option"+i);
         button.Content=round.Text[i];
         if(i>0){
            var alt=round.Alternatives[i-1];
            button.Uid="    "+alt.Label;
            button.ToolTip=alt.Artist+"    ·    "+CC(alt.CC)+"    ·    "+alt.Tags;
         }
      }
      FitSongDialog();
   }
   void AnswerSong(int i){
      if(round==null||SongPart<StackPanel>("choices").Visibility!=Visibility.Visible)return;
      Active();
      var alt=i==0?null:engine.Charts[round.Alternatives[i-1].Key];
      string reply=alt==null?Line("G0"+(51+round.Like)):ReactionTo(alt);
      SongPart<StackPanel>("choices").Visibility=Visibility.Collapsed;
      SongPart<StackPanel>("result").Visibility=Visibility.Visible;
      SongPart<TextBlock>("selected").Text=round.Text[i]+(alt==null?"":"    "+alt.Label);
      ShowSongText("reply",reply);
      HideStampPicker();
      PlanAnswer(alt);
      React(alt==null||CanSuggest(alt)?Mood.Happy:Mood.Shy,2.4);Say(reply);
      SongPart<Image>("face").Source=Illustration(-1);
      FitSongDialog();
   }
   void SnapshotSong(string file){
      songDialog.UpdateLayout();
      var bmp=new RenderTargetBitmap((int)Math.Ceiling(songView.ActualWidth*1.5),(int)Math.Ceiling(songView.ActualHeight*1.5),144,144,PixelFormats.Pbgra32);
      bmp.Render(songView);SavePng(bmp,file+".png");
   }
   void TestSongDialog(){
      var rng=random;random=new Random(73);
      var originalRolls=stampRandom;double love=book.Love,sugar=book.Sugar;
      stampRandom=new FixedStampRoll(12);book.Love=0;book.Sugar=20;
      var all=engine.Charts.Values;
      Check(all.Count(CanSuggest)==261,"可推荐谱面");
      Check(ChooseSongs(all.Where(c=>c.SV!="无"),null)==null,"无候选时不能越过标签限制");
      foreach(string side in new[]{"0","1","2","3","4","-1"})
      foreach(string sv in new[]{"有","无",""})
      foreach(decimal cc in new[]{11.3m,11.4m}){
         var c=new Chart("test\ta\tFTR\t11\t11.4\t1240\tpack\t"+side+"\t\t"+sv);c.CC=cc;
         bool yes=(side=="1"||side=="4")&&sv=="无";
         bool no=(side=="0"||side=="2"||side=="3")&&sv=="有";
         Check(InitiativeShare(c)==(yes?0:no?100:50),"侧别与 SV 主动贴概率");
         Check(CanSuggest(c)==yes&&ReactionTo(c)==defaultsTalk[no?"G054":yes?"G055":cc>=11.4m?"G056":"G057"][0],"标签优先级");
      }
      var likes=new HashSet<int>();var replies=new HashSet<string>();string last=null;
      for(int j=0;j<500;j++){
         var test=ChooseSongs(all,last);
         Check(test.Pick.Name!=last&&CanSuggest(test.Pick)&&test.Alternatives.All(c=>c.Name!=test.Pick.Name)&&test.Alternatives[0].Name!=test.Alternatives[1].Name,"随机去重");
         Check(test.Text[1].Substring(0,2)!=test.Text[2].Substring(0,2),"不同句式");
         last=test.Pick.Name;likes.Add(test.Like);
         foreach(var a in test.Alternatives)replies.Add(ReactionTo(a));
      }
      Check(likes.Count==3&&replies.Count==4,"随机回复覆盖");
      menu.Items.OfType<MenuItem>().Single(m=>(string)m.Header==SongQuestion).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
      Check(songDialog.IsVisible&&round!=null,"菜单打开");
      for(int i=0;i<3;i++){
         if(i>0){
            SongPart<Button>("reroll").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(CanSuggest(round.Alternatives[i-1])){
               var alt=all.First(DislikedSong);
               round.Alternatives[i-1]=alt;round.Text[i]=string.Format(OtherSong[i-1],alt.Name);
               ShowSongRound();
            }
            Check(StampNow<nextPetStamp,"换歌不重置间隔");
         }
         Check(StampsFor("reason").Mine.Count==0 && StampsFor("selected").Pet.Count==0 && StampsFor("reply").Mine.Count==0,"换歌清空贴表情");
         Check(StampsFor("reason").Pet.Count==0 && pendingPetStamps.Count==0,"回答前不主动给自己贴");
         if(i==1){
            SnapshotSong("song");
            SetStamp("reason",138293,false,true);
         }
         string expected=i==0?defaultsTalk["G0"+(51+round.Like)][0]:ReactionTo(round.Alternatives[i-1]);
         SongPart<Button>("option"+i).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
         Check(System.Windows.Automation.AutomationProperties.GetName(SongPart<TextBlock>("reply"))==expected&&words==expected,"回答按钮 "+i);
         if(i>0){
            Check(pendingPetStamps.Count==3 && StampsFor("selected").Pet.Count==0,"跨轮共用间隔");
            testStampTime+=StampGap-1;
            Check(!FlushPetStamps(),"不足半秒时等待");
            testStampTime++;
            Check(FlushPetStamps(),"冷却结束后开始贴");
         }
         Check(StampsFor("selected").Pet.Count==1 && StampsFor("reply").Pet.Count==0 && StampsFor("reason").Pet.Count==0,"先贴用户消息");
         testStampTime+=StampGap-1;
         Check(!FlushPetStamps(),"不足半秒不贴第二次");
         testStampTime++;
         Check(FlushPetStamps() && StampsFor("reply").Pet.Count==1,"再贴自己的回复");
         testStampTime+=StampGap-1;
         Check(!FlushPetStamps(),"一秒内不得贴第三次");
         testStampTime++;
         Check(FlushPetStamps() && StampsFor("reason").Pet.Count==1 && pendingPetStamps.Count==0,"最后贴推荐理由");
         FitSongDialog();
         if(i==1){
            Check(StampsFor("reason").Mine.Contains(138293),"发送回答后保留原贴表情");
            SetStamp("reason",138293,false,false);
            TestStamps("reason");TestStamps("selected");TestStamps("reply");
            SetStamp("selected",OriginalFace+7,false,true);
            SnapshotSong("reply");
            var pt=SongPart<Border>("replyBubble").TranslatePoint(new Point(62,24),songView);
            OpenFaces("reply",pt,true);SnapshotSong("quick");
            OpenFaces("reply",pt,false);SnapshotSong("stickers");HideStampPicker();
         }
      }
      var longest=all.Where(CanSuggest).OrderByDescending(c=>c.Name.Length).First();
      round.Pick=longest;round.Text[2]=string.Format(OtherSong[2],new string('音',120));
      testStampTime+=StampGap;
      ShowSongRound();songDialog.UpdateLayout();
      Check(songDialog.ActualHeight<=Area.Height&&songDialog.ActualWidth<=Area.Width&&SongPart<Button>("option2").ActualHeight>70,"长标题换行");
      AnswerSong(2);
      testStampTime+=StampGap*8;
      Check(FlushPetStamps() && !FlushPetStamps() && pendingPetStamps.Count==1,"长暂停后不突发补贴");
      testStampTime+=StampGap;
      Check(FlushPetStamps(),"排队完成");
      FitSongDialog();songDialog.UpdateLayout();
      Check(SongPart<Border>("selectedBubble").ActualHeight>70 && songDialog.ActualHeight<=Area.Height,"长回复贴表情时保持换行");
      TestStamps("selected");
      TestStampLimits();
      TestNotices();
      TestReactions();
      var originalScript=script;
      script=script.Copy();
      foreach(string id in script.Keys.Where(ReasonKey))script[id][0]+="/棒棒糖";
      script["G054"][0]="/问号脸史你也玩？";
      NewSongRound();
      round.Alternatives[0]=all.First(DislikedSong);
      round.Text[1]=string.Format(OtherSong[0],round.Alternatives[0].Name);
      ShowSongRound();AnswerSong(1);
      Check(words=="/问号脸史你也玩？" && new[]{"reason","reply"}.All(id=>
         SongPart<TextBlock>(id).Inlines.OfType<System.Windows.Documents.InlineUIContainer>().Count()==1),
         "选歌推荐和回复的行内表情");
      SnapshotSong("inlineSong");
      foreach(string id in script.Keys.Where(k=>ReasonKey(k)||k=="G051"||k=="G052"||k=="G053"))script[id].Clear();
      book.Love=500;book.Sugar=60;stampRandom=new FixedStampRoll(1);
      NewSongRound();AnswerSong(0);DrainReactions();
      Check(words=="" && SongPart<DockPanel>("replyMessage").Visibility==Visibility.Collapsed &&
         SongPart<DockPanel>("reasonMessage").Visibility==Visibility.Collapsed,"删空选歌台词隐藏消息");
      Check(StampsFor("reply").Pet.Count==0 && StampsFor("reason").Pet.Count==0 &&
         StampsFor("selected").Pet.Count==6,"不往隐藏的消息贴表情");
      script=originalScript;NewSongRound();AnswerSong(0);
      Check(SongPart<DockPanel>("replyMessage").Visibility==Visibility.Visible &&
         SongPart<DockPanel>("reasonMessage").Visibility==Visibility.Visible,"恢复台词显示选歌消息");
      stampRandom=originalRolls;book.Love=love;book.Sugar=sugar;
      round=null;ShowSongRound();
      Check(pendingPetStamps.Count==0,"清理上一轮待贴表情");
      Check(SongPart<StackPanel>("choices").Visibility==Visibility.Collapsed,"没有合适的推荐");
      SongPart<Button>("dismiss").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      Check(System.IO.File.ReadAllLines(RecentPath).First()==recentFaces[0].ToString(),"最近表情本地保存");
      System.IO.File.Delete(RecentPath);
      Check(pendingPetStamps.Count==0,"关闭对话清理待贴表情");
      Check(songDialog==null&&log.Plays.Count==0,"对话不录分");React(Mood.Idle,0);random=rng;
   }
}
