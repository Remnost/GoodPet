using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

partial class Good {
   bool followNotices;
   DateTime lastNotice;
   void InitNotices(){
      var view=SongPart<ScrollViewer>("chatScroll");
      var latest=SongPart<Button>("toLatest");
      view.MaxHeight=Limit(Area.Height-250,300,470);
      latest.Click+=delegate{
         HideStampPicker();
         followNotices=true;view.ScrollToBottom();
         latest.Visibility=Visibility.Collapsed;
      };
      // Reaction trays are nested scroll viewers. Let the whole chat scroll over short trays.
      view.PreviewMouseWheel+=(o,e)=>{
         if(view.ScrollableHeight<=0)return;
         view.ScrollToVerticalOffset(view.VerticalOffset-e.Delta*.6);
         e.Handled=true;
      };
      view.ScrollChanged+=(o,e)=>{
         if(songView==null || !ReferenceEquals(e.OriginalSource,view))return;
         bool atEnd=view.ScrollableHeight-view.VerticalOffset<=1;
         if(pickerTarget!=null && !atEnd)followNotices=false;
         else if(e.ExtentHeightChange==0 && e.ViewportHeightChange==0 && e.VerticalChange!=0)
            followNotices=atEnd;
         else if(atEnd && view.ScrollableHeight>0 && e.VerticalChange>0)followNotices=true;
         if(followNotices && !atEnd && pickerTarget==null && e.ExtentHeightChange>0 &&
            SongPart<StackPanel>("notices").Children.Count>0)view.ScrollToBottom();
         latest.Visibility=!followNotices && !atEnd && SongPart<StackPanel>("notices").Children.Count>0
            ?Visibility.Visible:Visibility.Collapsed;
      };
   }
   void ResetNotices(){
      lastNotice=DateTime.MinValue;followNotices=true;
      SongPart<StackPanel>("notices").Children.Clear();
      SongPart<Button>("toLatest").Visibility=Visibility.Collapsed;
      SongPart<Border>("selectedBubble").Background=B("6952B5");
      SongPart<ScrollViewer>("chatScroll").ScrollToTop();
   }
   void JumpToReply(){
      HideStampPicker();
      var view=SongPart<ScrollViewer>("chatScroll");
      var bubble=SongPart<Border>("selectedBubble");
      followNotices=false;
      bubble.Focus();
      var body=SongPart<StackPanel>("chatBody");
      double top=bubble.TranslatePoint(new Point(),body).Y+body.Margin.Top;
      // Keep the full preceding message when it fits and give long replies room.
      double context=Math.Min(view.ViewportHeight/3,Math.Max(0,view.ViewportHeight-bubble.ActualHeight-15));
      view.ScrollToVerticalOffset(Math.Max(0,top-context));
      var fill=new SolidColorBrush(Color.FromRgb(33,120,225));
      bubble.Background=fill;
      fill.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(
         fill.Color,((SolidColorBrush)B("6952B5")).Color,TimeSpan.FromSeconds(1.25)));
   }
   static Border NoticePill(UIElement child){
      return new Border{Child=child,Background=B("D9FFFFFF"),CornerRadius=new CornerRadius(16),
         Padding=new Thickness(11,4,10,4),Margin=new Thickness(0,12,0,1),HorizontalAlignment=HorizontalAlignment.Center};
   }
   void AddNotice(int code){
      var list=SongPart<StackPanel>("notices");
      var now=DateTime.Now;
      if(lastNotice!=DateTime.MinValue && (now-lastNotice).TotalMinutes>=5)
         list.Children.Add(NoticePill(new TextBlock{Text=now.ToString("HH:mm"),Foreground=B("8E9198"),FontSize=13}));
      lastNotice=now;
      var row=new StackPanel{Orientation=Orientation.Horizontal};
      var linkColor=B("2478ED");
      row.Children.Add(new TextBlock{Text="古德",Foreground=linkColor,VerticalAlignment=VerticalAlignment.Center});
      row.Children.Add(new TextBlock{Text=" 回复了你的 ",Foreground=B("858990"),VerticalAlignment=VerticalAlignment.Center});
      var link=FaceButton("跳转到你的原消息",40,21);
      link.Foreground=linkColor;link.Content="消息:";
      link.Click+=delegate{JumpToReply();};
      row.Children.Add(link);
      var icon=FaceIcon(code,20);
      icon.ToolTip=faceNames[code];icon.Margin=new Thickness(1,0,0,0);
      System.Windows.Automation.AutomationProperties.SetName(icon,faceNames[code]);
      row.Children.Add(icon);
      var pill=NoticePill(row);
      pill.Tag=code;
      list.Children.Add(pill);
      if(!testing)pill.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.35,1,TimeSpan.FromMilliseconds(155)));
      var view=SongPart<ScrollViewer>("chatScroll");
      if(followNotices&&pickerTarget==null)view.ScrollToBottom();
      else if(pickerTarget!=null && view.ScrollableHeight>0)followNotices=false;
   }

   void TestNotices(){
      NewSongRound();AnswerSong(0);ResetStamps();
      var list=SongPart<StackPanel>("notices");
      var view=SongPart<ScrollViewer>("chatScroll");
      var latest=SongPart<Button>("toLatest");
      SetStamp("reason",147,true,true);SetStamp("reply",147,true,true);
      SetStamp("selected",147,false,true);SetStamp("selected",147,false,false);
      Check(list.Children.Count==0,"自己和古德自贴不提示");
      SetStamp("reason",147,true,false);SetStamp("reply",147,true,false);
      var rolls=stampRandom;double love=book.Love,sugar=book.Sugar;
      stampRandom=new FixedStampRoll(50);book.Love=500;book.Sugar=20;
      ChooseStamp("selected",147,false);DrainReactions();
      Check(StampsFor("selected").Pet.Contains(147) && list.Children.Count==1,"古德跟贴提示");
      Check(!SetStamp("selected",147,true,true)&&list.Children.Count==1,"重复贴失败无提示");
      ChooseStamp("selected",147,false);DrainReactions();
      Check(!StampsFor("selected").Pet.Contains(147)&&list.Children.Count==1,"撤回保留提示");
      ChooseStamp("selected",147,false);DrainReactions();
      Check(StampsFor("selected").Pet.Contains(147)&&list.Children.Count==2,"重新贴出同款再次通知");
      stampRandom=rolls;book.Love=love;book.Sugar=sugar;
      foreach(Border notice in list.Children)Check((int)notice.Tag==147,"通知显示同一表情");
      SetStamp("selected",476,true,true);
      SetStamp("selected",Chin,true,true);
      FitSongDialog();SnapshotSong("notices");
      lastNotice=DateTime.Now.AddMinutes(-6);
      SetStamp("selected",352,true,true);
      Check(list.Children.Count==6&&((Border)list.Children[4]).Tag==null,"间隔后加入时间");
      Burst("selected",20,SongFaces(null));DrainReactions();
      songDialog.UpdateLayout();songDialog.UpdateLayout();
      Check(StampsFor("selected").Pet.Count==20&&list.Children.Count==22,"二十种、一次重贴和时间");
      Check(!SetStamp("selected",Monkey,true,true)&&!SetStamp("selected",OriginalFace+7,true,true)&&list.Children.Count==22,"失败无提示");
      Check(view.ScrollableHeight>0 && view.VerticalOffset>=view.ScrollableHeight-1,"自动跟随新回复");
      SnapshotSong("noticeList");
      var row=(StackPanel)((Border)list.Children[list.Children.Count-1]).Child;
      ((Button)row.Children[2]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      songDialog.UpdateLayout();songDialog.UpdateLayout();
      var bubble=SongPart<Border>("selectedBubble");
      double y=bubble.TranslatePoint(new Point(),view).Y;
      Check(y>=0 && y+bubble.ActualHeight<=view.ViewportHeight && !followNotices && latest.IsVisible,"蓝色消息定位到原气泡");
      SnapshotSong("jump");
      double old=view.VerticalOffset;
      SetStamp("selected",147,true,false);SetStamp("selected",147,true,true);
      FitSongDialog();songDialog.UpdateLayout();
      Check(Math.Abs(view.VerticalOffset-old)<1,"定位后不强制拉回底部");
      latest.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));songDialog.UpdateLayout();songDialog.UpdateLayout();
      Check(followNotices&&view.VerticalOffset>=view.ScrollableHeight-1,"返回最新提示");
      NewSongRound();songDialog.UpdateLayout();
      Check(list.Children.Count==0&&latest.Visibility==Visibility.Collapsed,"换歌清空提示");
      AnswerSong(0);ResetStamps();
   }
}
