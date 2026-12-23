using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media.Imaging;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class Good {
   static readonly string[] stampNames={"喜欢","好耶","笑哭","得意","无语","委屈","生气","番茄","托脸","红圈"};
   static readonly string[] songMessages={"reason","selected","reply"};
   readonly DrawingImage[] stampArt=new DrawingImage[stampNames.Length];
   Random stampRandom=new Random();
   string pickerTarget;
   const int OriginalFace=2000000;
   readonly Dictionary<int,string> faceNames=new Dictionary<int,string>();
   readonly List<int> allFaces=new List<int>(),recentFaces=new List<int>();
   readonly Dictionary<int,BitmapImage> faceImages=new Dictionary<int,BitmapImage>();
   static readonly int[] defaults={147,106,212,481,33,320,138293,76,79,179,66};
   ZipArchive facePack;
   string RecentPath { get{return Path.Combine(Path.GetDirectoryName(savePath),"recent-faces.txt");} }
   const int MaxStampKinds=20;
   const long StampGap=TimeSpan.TicksPerSecond/2;
   readonly System.Diagnostics.Stopwatch stampClock=System.Diagnostics.Stopwatch.StartNew();
   long nextPetStamp,testStampTime;
   long StampNow {get{return testing?testStampTime:stampClock.Elapsed.Ticks;}}

   class MessageStamps {
      public readonly List<int> Order=new List<int>();
      public readonly HashSet<int> Mine=new HashSet<int>(),Pet=new HashSet<int>();
      public readonly Dictionary<int,long> EchoAfter=new Dictionary<int,long>();
      public bool CanUse(int code){
         return Order.Count<MaxStampKinds || Mine.Contains(code) || Pet.Contains(code);
      }
      public bool Set(int code,bool byPet,bool on){
         if(byPet && on && code==Monkey)return false;
         var set=byPet?Pet:Mine;
         if(on){
            if(!CanUse(code)||set.Contains(code))return false;
            if(!Mine.Contains(code)&&!Pet.Contains(code))Order.Add(code);
            set.Add(code);
         }else{
            if(!set.Remove(code))return false;
            if(!Mine.Contains(code)&&!Pet.Contains(code))Order.Remove(code);
         }
         return true;
      }
   }
   void TestStampLimits(){
      var pair=StampsFor("selected");
      int pet=pair.Pet.Single();
      int[] faces=allFaces.Where(c=>c!=pet).Take(MaxStampKinds).ToArray();
      long due=nextPetStamp;
      foreach(int code in faces.Take(19))ChooseStamp("selected",code,false);
      Check(pair.Order.Count==20 && pair.Mine.Count==20 && due==nextPetStamp,"用户连贴不占用古德的间隔");
      int extra=faces[19],recent=recentFaces[0];
      ChooseStamp("selected",extra,true);
      Check(pair.Order.Count==20 && !pair.Mine.Contains(extra) && recentFaces[0]==recent,"第 21 种不添加也不写入最近使用");
      OpenFaces("selected",new Point(80,80),false);
      var buttons=SongPart<WrapPanel>("stampChoices").Children.Cast<Button>();
      Check(!buttons.Single(b=>(int)b.Tag==extra).IsEnabled && buttons.Single(b=>(int)b.Tag==pet).IsEnabled,"满额时禁用新表情");
      HideStampPicker();
      ChooseStamp("selected",pet,false);
      Check(pair.Order.Count==20 && !pair.Mine.Contains(pet) && !pair.CanUse(extra),"仍有人贴时保留种类");
      ChooseStamp("selected",pet,false);
      Check(pair.Order.Count==20 && pair.Mine.Contains(pet),"满额跟贴");
      pendingPetStamps.AddLast(new PetStep("selected",extra));
      pendingPetStamps.AddLast(new PetStep("selected",faces[1]));
      testStampTime=Math.Max(due,StampNow+EchoDelay);
      Check(FlushPetStamps() && !pair.Pet.Contains(extra) && pair.Pet.Contains(faces[1]) && pair.Order.Count==20,"古德也受种类限制，可跟贴同款");
      ChooseStamp("selected",faces[0],false);
      Check(pair.Order.Count==19 && pair.CanUse(extra),"人数归零才释放名额");
      ChooseStamp("selected",extra,false);
      Check(pair.Order.Count==20 && pair.Mine.Contains(extra) && StampsFor("reply").CanUse(faces[0]),"释放后补贴及各消息独立");
      Schedule("reply",137822);
      Check(pendingPetStamps.Count==1,"等待下一次贴表情");
   }
   void ReadFaces(){
      if(facePack!=null)return;
      facePack=new ZipArchive(typeof(Good).Assembly.GetManifestResourceStream("Faces.zip"),ZipArchiveMode.Read);
      using(var input=new StreamReader(facePack.GetEntry("faces.tsv").Open())){
         string line;
         while((line=input.ReadLine())!=null){
            var fields=line.Split('\t');
            int code=int.Parse(fields[0]);
            allFaces.Add(code);faceNames.Add(code,fields[1]);
         }
      }
      for(int i=0;i<stampNames.Length;i++){
         allFaces.Add(OriginalFace+i);faceNames.Add(OriginalFace+i,stampNames[i]);
      }
      try{
         if(File.Exists(RecentPath))foreach(string item in File.ReadLines(RecentPath)){
            int code;
            if(int.TryParse(item,out code)&&faceNames.ContainsKey(code)&&!recentFaces.Contains(code))recentFaces.Add(code);
            if(recentFaces.Count==35)break;
         }
      }catch(IOException){}catch(UnauthorizedAccessException){}
      if(recentFaces.Count==0)recentFaces.AddRange(defaults);
   }
   void RememberFace(int code){
      recentFaces.Remove(code);
      recentFaces.Insert(0,code);
      if(recentFaces.Count>35)recentFaces.RemoveAt(35);
      try{
         Directory.CreateDirectory(Path.GetDirectoryName(savePath));
         File.WriteAllLines(RecentPath,recentFaces.Select(v=>v.ToString()));
      }catch(IOException){}catch(UnauthorizedAccessException){}
   }
   ImageSource FaceImage(int code){
      if(code>=OriginalFace)return StampArt(code-OriginalFace);
      BitmapImage bmp;
      if(!faceImages.TryGetValue(code,out bmp)){
         using(var source=facePack.GetEntry(code+".png").Open())
         using(var stream=new MemoryStream()){
            source.CopyTo(stream);stream.Position=0;
            bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth=48;bmp.StreamSource=stream;bmp.EndInit();bmp.Freeze();
         }
         faceImages.Add(code,bmp);
      }
      return bmp;
   }
   Image FaceIcon(int code,int size){
      var image=new Image{Source=FaceImage(code),Width=size,Height=size,Stretch=Stretch.Uniform};
      RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
      return image;
   }
   MessageStamps StampsFor(string id){
      return (MessageStamps)SongPart<WrapPanel>(id+"Stamps").Tag;
   }
   void ResetStamps(){
      ClearReactionPlans();
      ResetNotices();
      HideStampPicker();
      foreach(string id in songMessages){
         var row=SongPart<WrapPanel>(id+"Stamps");
         row.Children.Clear();row.Tag=new MessageStamps();
         SongPart<ScrollViewer>(id+"Tray").Visibility=Visibility.Collapsed;
      }
   }
   // All messages share one clock. Discard stale requests, never the cooldown.
   bool FlushPetStamps(){
      if(songView==null||StampNow<nextPetStamp)return false;
      if(followSeeds.Count!=0 && StampNow>=quietUntil && !pendingPetStamps.Any(p=>p.Echo))
         PlanExtraFaces();
      while(pendingPetStamps.Count!=0){
         var node=NextStamp(StampNow);
         if(node==null)return false;
         var request=node.Value;
         pendingPetStamps.Remove(node);
         if(request.Id!="selected" && SongPart<DockPanel>(request.Id+"Message").Visibility!=Visibility.Visible)continue;
         if(request.Echo && !StampsFor(request.Id).Mine.Contains(request.Code))continue;
         if(!SetStamp(request.Id,request.Code,true,request.On))continue;
         nextPetStamp=StampNow+StampGap;
         if(request.On && request.Burst!=null && ++request.Burst.Sent==6){
            double before=book.Sugar;
            book.Change(0,0,0,0,random.Next(5,11));
            Keep();SugarNotice("古德连贴",before);
            string egg=SugarEgg(before);if(egg!=null && t>=until && !book.Quiet)Say(egg);
         }
         return true;
      }
      return false;
   }
   Button FaceButton(string text,int w,int h){
      var b=new Button{Style=(Style)songView.FindResource("reaction"),Width=w,Height=h,ToolTip=text};
      System.Windows.Automation.AutomationProperties.SetName(b,text);
      ToolTipService.SetInitialShowDelay(b,350);
      return b;
   }
   Button MoreButton(string id,bool fromQuick){
      var b=FaceButton("贴表情",34,fromQuick?34:24);
      b.Content="+";b.ContentTemplate=(DataTemplate)songView.FindResource("moreFaces");
      if(!fromQuick){b.Background=B("10000000");b.Margin=new Thickness(0,0,0,5);}
      b.Click+=delegate{
         if(!fromQuick&&pickerTarget==id){HideStampPicker();return;}
         Point p=fromQuick?new Point(Canvas.GetLeft(SongPart<StackPanel>("quickCard")),Canvas.GetTop(SongPart<StackPanel>("quickCard"))):
                          b.TranslatePoint(new Point(),songView);
         OpenFaces(id,p,false);
      };
      return b;
   }
   bool SetStamp(string id,int code,bool byPet,bool on){
      var pair=StampsFor(id);
      if(!pair.Set(code,byPet,on))return false;
      if(byPet && on && id=="selected")AddNotice(code);
      var row=SongPart<WrapPanel>(id+"Stamps");
      var tray=SongPart<ScrollViewer>(id+"Tray");
      row.Children.Clear();
      tray.Visibility=pair.Order.Count>0?Visibility.Visible:Visibility.Collapsed;
      foreach(int key in pair.Order){
         int face=key;
         bool mine=pair.Mine.Contains(face),pet=pair.Pet.Contains(face);
         string who=mine?(pet?"你、古德":"你"):"古德";
         var button=FaceButton(who+"  ·  "+faceNames[face],45,24);
         button.Tag=face;
         button.Margin=new Thickness(0,0,6,5);
         button.Background=B(mine?"96D6FF":"10000000");
         var content=new StackPanel{Orientation=Orientation.Horizontal};
         content.Children.Add(FaceIcon(face,17));
         content.Children.Add(new TextBlock{Text=mine&&pet?"2":"1",FontSize=12,
            Margin=new Thickness(5,0,0,0),VerticalAlignment=VerticalAlignment.Center,Foreground=B(mine?"174F78":"7A7D83")});
         button.Content=content;
         button.Click+=delegate{ChooseStamp(id,face,false);};
         row.Children.Add(button);
      }
      if(pair.Order.Count>0)row.Children.Add(MoreButton(id,false));
      if(on)tray.ScrollToBottom();
      if(id==pickerTarget){
         if(SongPart<StackPanel>("quickCard").IsVisible)UpdateFaceButtons(SongPart<StackPanel>("quickFaces"));
         else{
            UpdateFaceButtons(SongPart<WrapPanel>("recentFaces"));
            UpdateFaceButtons(SongPart<WrapPanel>("stampChoices"));
         }
      }
      return true;
   }
   void ChooseStamp(string id,int code,bool fromPicker){
      bool on=!StampsFor(id).Mine.Contains(code);
      HideStampPicker();
      if(!SetStamp(id,code,false,on))return;
      if(on&&fromPicker)RememberFace(code);
      OnUserStamp(id,code,on);
      FitSongDialog();
   }


   // Vector faces stay in color on versions of WPF that render emoji fonts in monochrome.
   DrawingImage StampArt(int id){
      if(stampArt[id]!=null)return stampArt[id];
      var group=new DrawingGroup();
      using(var dc=group.Open()){
         var line=new Pen(B("582E39"),2.35){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
         Action<string,string> fill=(path,color)=>dc.DrawGeometry(B(color),null,Geometry.Parse(path));
         Action<string> stroke=path=>dc.DrawGeometry(null,line,Geometry.Parse(path));
         Action<double,double,double,double,string> oval=(x,y,w,h,c)=>dc.DrawEllipse(B(c),null,new Point(x,y),w,h);
         dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,40,40));
         if(id==0){
            fill("M20 36 C15 33 1 24 2 14 C2 4 14 1 20 10 C26 1 38 4 38 14 C39 24 25 33 20 36Z","E63F70");
            fill("M20 32 Q5 22 5 14 C5 5 15 5 20 13 C25 5 35 5 35 14 Q35 22 20 32Z","FF698A");
            fill("M7 15 Q7 8 14 10 Q10 12 10 16 Q8 18 7 15","FFE1E7");
         }else if(id==9){
            dc.DrawEllipse(null,new Pen(B("E60000"),6),new Point(20,20),16.5,16.5);
         }else if(id==8){
            oval(21,22,16,15.5,"D78727");oval(21,21,15.3,14.6,"FFD04B");oval(20,18,13,11,"FFE386");
            stroke("M16 8 C19 2 11 1 12 5 M22 8 C26 1 19 0 19 4 M28 9 C33 4 28 1 26 5");
            oval(14,17,1.55,2,"523120");oval(24,16,1.55,2,"523120");
            oval(10,21,3,1.6,"FFAB58");oval(29,20,3,1.6,"FFAB58");
            stroke("M15 22 Q20 26 24 21");
            fill("M9 25 Q-1 26 1 35 Q3 39 17 38 Q21 34 9 25 M35 23 Q44 24 37 33 Q26 40 23 36 Q23 32 35 23","D78727");
            fill("M9 26 Q1 25 2 34 Q5 37 17 37 Q18 33 9 26 M35 24 Q42 24 36 32 Q27 39 24 36 Q24 32 35 24","FFD34F");
         }else if(id==7){
            oval(20,22,18,16,"D94243");oval(20,20,17,14,"FF6154");
            fill("M20 11 Q20 4 24 1 L27 3 L23 10 Q31 6 36 10 L26 13 L31 19 L20 15 L11 20 L15 13 L4 10 Q10 6 17 10 L14 4Z","418856");
            fill("M7 22 Q7 16 12 16 Q10 19 10 22 Q8 25 7 22","FFBE98");
            oval(15,23,1.6,2,"582E39");oval(26,23,1.6,2,"582E39");stroke("M18 27 Q20 30 23 27");
         }else{
            oval(20,20,18,18,id==6?"E95A41":"F09A32");
            oval(20,19,17,16.5,id==6?"FF8861":"FFCF51");
            oval(20,15,15,12,id==6?"FF9670":"FFDB66");
            oval(8.5,23,3.5,1.9,"FF9778");oval(31.5,23,3.5,1.9,"FF9778");
            if(id==1){
               fill("M12 6 L14 12 20 13 15.5 17 17 23 12 19.5 6 23 8 17 3 13 10 12Z M28 6 L30 12 37 13 32 17 34 23 28 19.5 23 23 24.5 17 20 13 26 12Z","DD4D38");
               fill("M12 24 Q20 26 28 24 C26 35 14 35 12 24","582E39");
               fill("M16 30 Q20 27 24 30 Q20 34 16 30","FA7981");
            }else if(id==2){
               stroke("M6 18 Q10 10 16 17 M24 17 Q30 10 34 18");
               fill("M10 21 Q20 24 30 21 C28 37 12 37 10 21","582E39");
               fill("M14 29 Q20 25 26 29 Q20 36 14 29","FF7A7D");
               fill("M8 18 C-9 26 8 37 8 18 M32 18 C49 26 32 37 32 18","4DADF4");
            }else if(id==3){
               stroke("M7 15 Q12 19 17 15 M23 15 Q28 19 33 15 M13 23 Q21 31 28 21");
               fill("M29 5 L30.5 9 35 10 30.5 11.5 29 16 27.5 11.5 23 10 27.5 9Z","FFFFFF");
            }else if(id==4){
               stroke("M7 17 H16 M24 17 H33 M15 27 H25");
               fill("M31 4 C18 22 44 22 31 4","6ABBF7");
            }else if(id==5){
               stroke("M7 13 Q11 13 14 10 M26 10 Q29 13 33 13 M16 29 Q20 25 24 29");
               foreach(int x in new[]{12,28}){
                  oval(x,20,4.5,5.1,"583441");oval(x-1,18.4,1.8,1.8,"FFFFFF");oval(x,23,3.5,1.5,"82D3FF");
               }
            }else{
               stroke("M7 13 L16 17 M24 17 L33 13 M14 29 Q20 23 26 29");
               oval(13,19,2,3,"582E39");oval(27,19,2,3,"582E39");
            }
         }
      }
      var art=new DrawingImage(group);art.Freeze();return stampArt[id]=art;
   }
   void HideStampPicker(){
      pickerTarget=null;
      SongPart<Canvas>("stampLayer").Visibility=Visibility.Collapsed;
   }
   void PopulateFaces(Panel panel,IEnumerable<int> codes,bool quick){
      if(panel.Name!="stampChoices"||panel.Children.Count==0){
         panel.Children.Clear();
         foreach(int k in codes){
            int code=k;
            var button=FaceButton(faceNames[code],quick?34:32,quick?34:36);
            button.Tag=code;button.Content=FaceIcon(code,23);
            button.Click+=delegate{if(pickerTarget!=null)ChooseStamp(pickerTarget,code,true);};
            panel.Children.Add(button);
         }
      }
      UpdateFaceButtons(panel);
   }
   void UpdateFaceButtons(Panel panel){
      var pair=StampsFor(pickerTarget);
      foreach(Button b in panel.Children){
         if(!(b.Tag is int))continue;
         int code=(int)b.Tag;
         bool mine=pair.Mine.Contains(code);
         b.IsEnabled=pair.CanUse(code);
         b.Opacity=b.IsEnabled?1:.32;
         ToolTipService.SetShowOnDisabled(b,true);
         b.Background=mine?B("D9F0FF"):Brushes.Transparent;
         b.ToolTip=b.IsEnabled?faceNames[code]+(mine?" · 再点取消":""):"这条消息已有 20 种表情，可以跟贴已有表情或撤下自己的表情";
      }
   }
   void OpenFaces(string id,Point origin,bool quick){
      pickerTarget=id;
      var layer=SongPart<Canvas>("stampLayer");
      var bar=SongPart<StackPanel>("quickCard");
      var card=SongPart<Border>("stampCard");
      bar.Visibility=quick?Visibility.Visible:Visibility.Collapsed;
      card.Visibility=quick?Visibility.Collapsed:Visibility.Visible;
      if(quick){
         var choices=SongPart<StackPanel>("quickFaces");
         PopulateFaces(choices,recentFaces.Concat(defaults).Distinct().Take(6),true);
         choices.Children.Add(MoreButton(id,true));
      }else{
         PopulateFaces(SongPart<WrapPanel>("recentFaces"),recentFaces,false);
         PopulateFaces(SongPart<WrapPanel>("stampChoices"),allFaces,false);
         SongPart<ScrollViewer>("stampScroll").ScrollToTop();
      }
      layer.Visibility=Visibility.Visible;
      songView.UpdateLayout();
      FrameworkElement part=quick?(FrameworkElement)bar:card;
      double x=Limit(origin.X,10,layer.ActualWidth-part.ActualWidth-10);
      double y=quick?origin.Y-47:origin.Y;
      if(!quick&&y+part.ActualHeight>layer.ActualHeight-10){
         var bubble=SongPart<Border>(id+"Bubble");
         y=bubble.TranslatePoint(new Point(),layer).Y-part.ActualHeight-5;
      }
      Canvas.SetLeft(part,x);Canvas.SetTop(part,Limit(y,10,layer.ActualHeight-part.ActualHeight-10));
   }
   void InitStamps(){
      ReadFaces();
      foreach(string key in songMessages){
         string id=key;
         var bubble=SongPart<Border>(id+"Bubble");
         bubble.MouseRightButtonUp+=(o,e)=>{OpenFaces(id,e.GetPosition(songView),true);e.Handled=true;};
         bubble.Focusable=true;
         bubble.KeyDown+=(o,e)=>{
            if(e.Key==Key.Apps || e.Key==Key.Enter || (e.Key==Key.F10 && Keyboard.Modifiers==ModifierKeys.Shift)){
               OpenFaces(id,bubble.TranslatePoint(new Point(12,12),songView),true);e.Handled=true;
            }
         };
      }
      SongPart<Button>("copyMessage").Click+=delegate{
         if(pickerTarget==null)return;
         try{Clipboard.SetText(SongPart<TextBlock>(pickerTarget).Text);}
         catch(System.Runtime.InteropServices.ExternalException){return;}
         HideStampPicker();
      };
      songDialog.PreviewMouseDown+=delegate{
         if(pickerTarget==null||SongPart<Canvas>("stampLayer").IsMouseOver)return;
         if(!SongPart<WrapPanel>(pickerTarget+"Stamps").IsMouseOver)HideStampPicker();
      };
      songDialog.Deactivated+=delegate{if(songView!=null)HideStampPicker();};
   }
   void TestStamps(string id){
      var pair=StampsFor(id);
      var row=SongPart<WrapPanel>(id+"Stamps");
      var bubble=SongPart<Border>(id+"Bubble");
      int code=pair.Pet.Single();
      var before=words;
      Check(pair.Mine.Count==0&&row.Children.Count==2,"初始表情和添加入口");
      Action<Button> click=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      click((Button)row.Children[0]);
      Check(pair.Mine.Contains(code)&&pair.Order.Count==1&&
            ((TextBlock)((StackPanel)((Button)row.Children[0]).Content).Children[1]).Text=="2","同款表情合并计数");
      click((Button)row.Children[0]);
      Check(pair.Mine.Count==0&&pair.Pet.Contains(code)&&pair.Order.Count==1,"只撤下自己的一份");
      OpenFaces(id,bubble.TranslatePoint(new Point(12,12),songView),true);
      var quick=SongPart<StackPanel>("quickFaces");
      Check(quick.Children.Count==7,"右键六个快捷表情");
      click((Button)quick.Children[6]);
      songDialog.UpdateLayout();
      var card=SongPart<Border>("stampCard");
      var choices=SongPart<WrapPanel>("stampChoices");
      Check(card.IsVisible&&Canvas.GetTop(card)>=0&&Canvas.GetLeft(card)+card.ActualWidth<=songView.ActualWidth&&
            choices.Children.Count==allFaces.Count&&allFaces.Count>300,"全部表情面板位置和数量");
      int other=code==76?147:76;
      click(choices.Children.Cast<Button>().Single(b=>(int)b.Tag==other));
      Check(pair.Order.Count==2&&recentFaces[0]==other&&pickerTarget==null,"多表情和最近使用");
      click((Button)row.Children[2]);
      Check(SongPart<WrapPanel>("recentFaces").Children.Count>0&&card.IsVisible,"行尾展开");
      ChooseStamp(id,code,false);
      Check(pair.Mine.Count==2&&pair.Pet.Count==1&&pair.Order.Count==2&&words==before,"双向多选独立");
      ChooseStamp(id,other,false);
      Check(pair.Order.Count==1&&!pair.Mine.Contains(other)&&pair.Mine.Contains(code),"归零移除");
   }
}
