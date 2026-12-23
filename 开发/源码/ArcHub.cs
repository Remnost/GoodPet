using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Collections.Generic;

partial class Good {
    ArcEngine engine;
    ArcLog log {get{return engine.Data;}}
    Window hub;
    Border sheet;
    Chart chosen;
    string arcFile;
    bool mute,arcBad;
    int tab;
    List<Entry> visible;
    enum SongSort { Default,Title,Difficulty,Points,Rating }
    readonly SongSort[] sortBy=new SongSort[5];
    readonly bool[] ascending=new bool[5];
    static readonly string[] difficultyOrder={"PST","PRS","FTR","ETR","BYD","INS"};
    readonly string[] marks={"普通 / HARD 通关","EASY 通关","TRACK LOST","全连  ·  FR","差 1 FAR  ·  无 LOST","PURE MEMORY"};
    readonly string[] codes={"TC","EASY","LOST","FR","1FAR","PM"};
    T A<T>(string name) where T:FrameworkElement{return (T)sheet.FindName(name);}
    Button AB(string id){return A<Button>(id);}
    TextBox Box(string id){return A<TextBox>(id);}
    TextBlock Txt(string id){return A<TextBlock>(id);}
    ComboBox Combo(string id){return A<ComboBox>(id);}
    ListBox Rows {get{return A<ListBox>("rows");}}
    void Wire(string name,Action act){AB(name).Click+=delegate{Active();act();};}
    void Tip(string s){if(sheet!=null){Txt("toast").Text=s;Txt("toast").ToolTip=s;}}
    string CC(decimal v){return v.ToString("0.0",CultureInfo.InvariantCulture);}
    void StartMusic(){
       arcFile=Path.Combine(Path.GetDirectoryName(savePath),"arcaea.xml");
       ArcLog data=new ArcLog();
       if(File.Exists(arcFile)){
          try{data=ArcLog.Read(arcFile);}
          catch{
             try{data=ArcLog.Read(arcFile+".bak");File.Move(arcFile,arcFile+".error-"+DateTime.UtcNow.Ticks);}
             catch{arcBad=true;}
          }
       }
       engine=new ArcEngine(data);
       RestoreOrders(data.SortOrders);
       if(!engine.Charts.TryGetValue(log.LastKey,out chosen))chosen=engine.Charts.Values.First(c=>c.Name=="Grievous Lady"&&c.Diff=="FTR");
       EnsureDay();
    }
    void EnsureDay(){
       if(engine==null)return;
       if(log.Date!=engine.Day||!engine.Charts.ContainsKey(log.TaskKey)){
          var opt=engine.Recommend(engine.Charts.Values);
          var pick=opt.Count>0?opt[ArcEngine.Seed(engine.Day)%Math.Min(12,opt.Count)].C:chosen;
          engine.SetTask(pick);
          if(sheet!=null){Stats();RenderRows(false);Tip("新的一天，试试今天的挑战。");}
       }
    }
    bool StoreArc(){
       if(!arcBad){
          try{log.Write(arcFile);return true;}
          catch{}
       }
       Tip("写入失败，本次改动仅保留在内存中。请检查本地存档。");return false;
    }
    void OpenHub(){
       Active();
       if(hub!=null){hub.Activate();return;}
       mute=true;tab=0;
       sheet=(Border)XamlReader.Parse(ArcEngine.Resource("Arc.xaml"));
       double zoom=Math.Min(1,Math.Min((Area.Width-16)/974,(Area.Height-16)/682));
       sheet.LayoutTransform=new ScaleTransform(zoom,zoom);
       hub=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=null,Title="古德 · Arcaea 音游手账",Owner=win,ShowActivated=!testing,
          Topmost=win.Topmost,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight,Content=sheet,
          Left=Area.Left+(Area.Width-974*zoom)/2,Top=Area.Top+(Area.Height-682*zoom)/2,WindowStartupLocation=WindowStartupLocation.Manual};
       hub.Closed+=delegate{hub=null;sheet=null;Active();};
       hub.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Escape)hub.Close();};
       A<Border>("grip").MouseLeftButtonDown+=delegate{if(Mouse.LeftButton==MouseButtonState.Pressed)hub.DragMove();};
       Wire("close",()=>hub.Close());
       Combo("theme").ItemsSource=new[]{"跟随曲目","光明","对立"};Combo("theme").SelectedItem=log.Theme;
       Combo("diff").ItemsSource=new[]{"全部难度"}.Concat(difficultyOrder).ToArray();Combo("diff").SelectedIndex=0;
       Combo("level").ItemsSource=new[]{"全部等级","1","2","3","4","5","6","7","7+","8","8+","9","9+","10","10+","11","11+","12"};Combo("level").SelectedIndex=0;
       Combo("clear").ItemsSource=marks;Combo("clear").SelectedIndex=0;
       SetupTags();
       A<CheckBox>("badge").IsChecked=log.Frame;Box("actual").Text=log.Official<0?"":ArcEngine.F(log.Official);
       A<CheckBox>("badge").Click+=delegate{log.Frame=A<CheckBox>("badge").IsChecked==true;StoreArc();};
       Combo("theme").SelectionChanged+=delegate{if(mute)return;log.Theme=(string)Combo("theme").SelectedItem;Palette();StoreArc();};
       Combo("clear").SelectionChanged+=delegate{Calc();};
       Box("query").TextChanged+=delegate{if(!mute)RenderRows(true);};
       Combo("level").SelectionChanged+=delegate{if(!mute)RenderRows(true);};Combo("diff").SelectionChanged+=delegate{if(!mute)RenderRows(true);};
       Box("score").TextChanged+=delegate{Calc();};Box("cc").TextChanged+=delegate{Calc();};
       Rows.SelectionChanged+=delegate{if(!mute&&Rows.SelectedItem!=null)SelectEntry((Entry)Rows.SelectedItem);};
       for(int i=0;i<6;i++){int j=i;Wire("tab"+j,()=>ShowTab(j));}
       Wire("resetOrder",()=>ChangeOrder(SongSort.Default));
       Wire("songHead",()=>ChangeOrder(SongSort.Title));
       Wire("diffHead",()=>ChangeOrder(SongSort.Difficulty));
       Wire("ccHead",()=>ChangeOrder(SongSort.Difficulty));
       Wire("scoreHead",()=>ChangeOrder(SongSort.Points));
       Wire("rateHead",()=>ChangeOrder(SongSort.Rating));
       Wire("shuffle",Shuffle);
       Wire("taskBtn",()=>ShowTab(5));
       Wire("jump",()=>Go(engine.Charts[log.TaskKey]));
       Wire("assign",()=>TaskFor(chosen));
       Wire("roll",delegate{
          var list=Pool().Where(c=>c.Key!=log.TaskKey).ToList();
          if(list.Count==0){Tip("没有其他候选谱面，请先放宽曲库筛选。");return;}
          TaskFor(list[random.Next(list.Count)]);
       });
       Wire("record",RecordScore);Wire("fix",FixConstant);Wire("remove",RemovePlay);Wire("logPtt",Official);
       Wire("play",delegate{log.LastKey=chosen.Key;StoreArc();PlayTrack(chosen);Tip("古德正在接红蓝蛇。这次演示不计成绩。");});
       Wire("help",HelpArc);Wire("newChart",AddChart);Wire("transfer",()=>Transfer(false));Wire("export",()=>Transfer(true));
       mute=false;
       A<Image>("avatar").Source=Illustration(-1);
       Stats();Go(chosen);
       Tip(arcBad?"成绩存档异常，已阻止覆盖。":"点击谱面，输入分数即可试算。旅程页支持批量录入。");
       hub.Show();hub.UpdateLayout();
       if(Rows.SelectedItem!=null){Rows.ScrollIntoView(Rows.SelectedItem);Rows.UpdateLayout();}
       if(!File.Exists(arcFile))StoreArc();
    }
    bool Dark {
       get{
          if(engine==null)return false;
          if(log.Theme!="跟随曲目")return log.Theme=="对立";
          if(chosen==null)return false;
          // 光侧、消色侧和殸侧用光明主题，暗侧与灾厄侧用对立主题。
          if(chosen.Side=="-1")return chosen.CC>=10;
          return chosen.Side=="1"||chosen.Side=="4";
       }
    }
    void Palette(){
       if(sheet==null)return;
       string[] keys={"ground","card","text","hint","soft","accent"};
       string[] colors=Dark?new[]{"1D1A34","2B2745","F4F2FF","C3BDDB","443964","D3B6FF"}:new[]{"F1F4FC","FFFFFF","282449","6D6886","E5E6FB","5941A2"};
       for(int i=0;i<keys.Length;i++)sheet.Resources[keys[i]]=B(colors[i]);
       for(int i=0;i<6;i++){
          var b=AB("tab"+i);b.Background=i==tab?B("6C52BF"):B(colors[1]);b.Foreground=i==tab?Brushes.White:B(colors[2]);
       }
       if(tab==5)Map();
    }
    void Stats(){
       Txt("stat0").Text=ArcEngine.F(engine.Ptt);Txt("stat1").Text=ArcEngine.F(engine.B30);Txt("stat2").Text=engine.Top.Count.ToString();
       Txt("stat0").ToolTip="前 50 谱面与前 10 谱面的潜力值总和 ÷ 60，空位计 0";
       Txt("stat1").ToolTip="前 30 谱面的潜力值总和 ÷ 30，空位计 0";
       Txt("fortune").Text="今日运势   "+engine.Fortune()+"    ·    旅程 "+engine.Steps+" 步";
       var song=engine.Charts[log.TaskKey];
       bool done=log.Wins.Contains(engine.Day);
       Txt("task").Text=(done?"已完成   ":"")+song.Title+"   ·   目标 "+ArcEngine.N(log.Goal);
       Txt("task").ToolTip=Txt("task").Text;
       AB("assign").IsEnabled=AB("roll").IsEnabled=!done;
       AB("taskBtn").Content=done?"挑战已完成":"今日挑战";
       AB("taskBtn").ToolTip=Txt("task").Text;
       if(tab==5)Map();
    }
    void TaskFor(Chart c){
       if(log.Wins.Contains(engine.Day))return;
       engine.SetTask(c);Stats();if(StoreArc())Tip("挑战已更新。当天新录入目标成绩即可获得 3 步加成。");
    }
    IEnumerable<Chart> Pool(){
       string q=Box("query").Text.Trim().ToLowerInvariant();var terms=q.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
       string difficulty=Combo("diff").SelectedItem as string,level=Combo("level").SelectedItem as string;
       var sideTag=Combo("bySide").SelectedItem as string;var sizeTag=Combo("bySize").SelectedItem as string;var svTag=Combo("bySV").SelectedItem as string;
       return engine.Charts.Values.Where(c=>(Combo("diff").SelectedIndex<=0||difficulty==c.Diff)&&(Combo("level").SelectedIndex<=0||level==c.Level)
          &&(Combo("bySide").SelectedIndex<=0||c.SideText==sideTag)&&(Combo("bySize").SelectedIndex<=0||c.Group==sizeTag)
          &&(Combo("bySV").SelectedIndex<=0||c.CanTag&&c.Speed==svTag)
          &&terms.All(word=>c.Search.Contains(word)||CC(c.CC)==word));
    }
    void ShowTab(int index){
       tab=index;bool trip=tab==5;var v=trip?Visibility.Collapsed:Visibility.Visible;
       A<Border>("trip").Visibility=trip?Visibility.Visible:Visibility.Collapsed;
       A<DockPanel>("tools").Visibility=A<Border>("table").Visibility=v;
       A<DockPanel>("tagTools").Visibility=v;
       AB("remove").Visibility=index==4?Visibility.Visible:Visibility.Collapsed;
       mute=true;
       if(index!=0&&index!=5){Box("query").Clear();Combo("level").SelectedIndex=Combo("diff").SelectedIndex=0;}
       mute=false;Palette();
       if(trip){A<Border>("sideCard").IsEnabled=true;A<Border>("sideCard").Opacity=1;Stats();Tip("挑战不限制尝试次数。换一首会沿用曲库筛选条件。");return;}
       RenderRows(false);
       if(tab==1)Tip(engine.Top.Count==0?"暂无成绩，先从定数 9.0 附近开始。可筛选自己的常用等级。":"优先推已有成绩，再推荐定数相近的谱面。增量按普通通关估算。");
       if(tab==2||tab==3)Tip("同一谱面只占一席，空位按零分计算。B30 仅展示，不参与新版总值计算。");
       if(tab==4)Tip("每一行是一局成绩。选中后可以查看详情或删除误录。");
       if(tab==0)Tip("侧别、大小和 SV 可组合筛选。右侧修改标签后自动保存。");
    }
    void RestoreOrders(string[] orders){
       for(int i=0;i<sortBy.Length;i++){
          sortBy[i]=SongSort.Default;ascending[i]=false;
          if(orders==null||i>=orders.Length||string.IsNullOrEmpty(orders[i]))continue;
          var parts=orders[i].Split(':');
          if(parts.Length!=2||(parts[1]!="asc"&&parts[1]!="desc")||!Enum.IsDefined(typeof(SongSort),parts[0]))continue;
          sortBy[i]=(SongSort)Enum.Parse(typeof(SongSort),parts[0]);
          ascending[i]=sortBy[i]!=SongSort.Default&&parts[1]=="asc";
       }
    }
    void ChangeOrder(SongSort field){
       if(tab==5)return;
       ascending[tab]=field!=SongSort.Default&&sortBy[tab]==field&&!ascending[tab];
       sortBy[tab]=field;
       log.SortOrders=sortBy.Select((key,i)=>key==SongSort.Default?"":key+(ascending[i]?":asc":":desc")).ToArray();
       RenderRows(false,true);
       StoreArc();
    }
    void OrderHeader(string id,SongSort field,string label){
       var button=AB(id);
       bool active=sortBy[tab]==field;
       button.Tag=active?(ascending[tab]?"asc":"desc"):null;
       button.ToolTip=label+" · 点击"+(active&&!ascending[tab]?"升序":"降序");
    }
    static int LevelOrder(string level){
       int n;
       if(!int.TryParse(level.TrimEnd('+'),out n))return -1;
       return 2*n+(level.EndsWith("+")?1:0);
    }
    static IEnumerable<Entry> SortedRows(IEnumerable<Entry> rows,SongSort field,bool asc,int page){
       var names=StringComparer.OrdinalIgnoreCase;
       int dir=asc?1:-1;
       if(field==SongSort.Title || (field==SongSort.Default && page==0)){
          if(field==SongSort.Title&&!asc)
             return rows.OrderByDescending(e=>e.C.Name,names).ThenByDescending(e=>e.C.CC);
          return rows.OrderBy(e=>e.C.Name,names).ThenBy(e=>e.C.CC);
       }
       if(field==SongSort.Difficulty){
          return rows.OrderBy(e=>dir*e.C.CC)
             .ThenBy(e=>dir*LevelOrder(e.C.Level))
             .ThenBy(e=>dir*Array.IndexOf(difficultyOrder,e.C.Diff))
             .ThenBy(e=>e.C.Name,names);
       }
       if(field==SongSort.Default)return rows;
       // Use the numeric values behind the displayed columns. Missing scores always go last.
       return rows.OrderBy(e=>page==0 && e.Log==null)
          .ThenBy(e=>dir*(field==SongSort.Points?(page==1?e.Target:e.Points):(page==1?e.Gain:e.Rating)))
          .ThenBy(e=>e.C.Name,names).ThenBy(e=>e.C.CC);
    }
    void RenderRows(bool first,bool sorting=false){
       if(tab==5)return;
       var previous=sorting?Rows.SelectedItem as Entry:null;
       var matches=Pool().ToList();var keys=new HashSet<string>(matches.Select(c=>c.Key));
       Txt("watermark").Visibility=Box("query").Text.Length==0?Visibility.Visible:Visibility.Collapsed;
       string scoreLabel=tab==1?"目标分":tab==4?"本局":"最高分";
       string rateLabel=tab==1?"PTT 增量":"单曲";
       AB("scoreHead").Content=scoreLabel;AB("rateHead").Content=rateLabel;
       OrderHeader("songHead",SongSort.Title,"曲名");
       OrderHeader("diffHead",SongSort.Difficulty,"定数、等级、难度");
       OrderHeader("ccHead",SongSort.Difficulty,"定数、等级、难度");
       OrderHeader("scoreHead",SongSort.Points,scoreLabel);
       OrderHeader("rateHead",SongSort.Rating,rateLabel);
       visible=new List<Entry>();
       if(tab==0){
          foreach(var c in matches){
             Entry b;engine.Best.TryGetValue(c.Key,out b);
             visible.Add(new Entry{C=c,Detail=c.Tags+"   /   "+c.Artist,Log=b==null?null:b.Log,
                Points=b==null?0:b.Points,Rating=b==null?0:b.Rating,
                Number=b==null?"—":ArcEngine.N(b.Points),Value=b==null?"—":ArcEngine.F(b.Rating)});
          }
       }else if(tab==1){
          visible=engine.Recommend(matches);
          foreach(var e in visible){e.Number=ArcEngine.N(e.Target);e.Value=e.Gain<.0005m?"<0.001":"+"+e.Gain.ToString("0.000",CultureInfo.InvariantCulture);}
       }else if(tab==4){
          foreach(var p in log.Plays.AsEnumerable().Reverse().Where(x=>keys.Contains(x.Key))){
             var c=engine.Charts[p.Key];decimal rating=ArcEngine.Rate(c.CC,p.Score,p.Bonus);
             visible.Add(new Entry{C=c,Log=p,Points=p.Score,Rating=rating,Detail=p.Time+"   ·   "+p.Mark,Number=ArcEngine.N(p.Score),Value=ArcEngine.F(rating)});
          }
       }else{
          int rank=0;
          foreach(var b in engine.Top.Take(tab==2?30:50)){rank++;if(!keys.Contains(b.C.Key))continue;
             visible.Add(new Entry{C=b.C,Points=b.Points,Rating=b.Rating,Rank=rank.ToString(),Detail=b.C.Artist+(b.Bonus?"   ·   通关 +0.2":""),Number=ArcEngine.N(b.Points),Value=ArcEngine.F(b.Rating)});
          }
       }
       visible=SortedRows(visible,sortBy[tab],ascending[tab],tab).ToList();
       for(int i=0;i<visible.Count;i++)if(visible[i].Rank==null)visible[i].Rank=(i+1).ToString();
       mute=true;Rows.ItemsSource=visible;
       var item=first?visible.FirstOrDefault():visible.FirstOrDefault(e=>e.C==chosen&&(previous==null||tab!=4||previous.Log==e.Log));
       if(item==null&&visible.Count>0)item=visible[0];
       Rows.SelectedItem=item;
       if(item!=null){
          Rows.ScrollIntoView(sorting?visible[0]:item);
          if(previous==null||previous.C!=item.C||previous.Log!=item.Log)SelectEntry(item);
       }
       mute=false;
       AB("remove").IsEnabled=item!=null;AB("shuffle").IsEnabled=visible.Count>0;
       A<Border>("sideCard").IsEnabled=item!=null;
       A<Border>("sideCard").Opacity=item==null?.47:1;
       Txt("empty").Visibility=visible.Count==0?Visibility.Visible:Visibility.Collapsed;
       Txt("empty").Text=tab==1?"当前范围没有建议，试试其他定数或放宽筛选。":tab>1&&engine.Top.Count==0?"还没有成绩。去曲库记录第一局，或到旅程页批量录入。":"找不到匹配谱面，试试其他关键词。";
       string note=new[]{"社区曲库 7.1.0    /    本地估算，空位计 0","按当前筛选推荐，优先考虑已有成绩","最佳 30 张谱面，按单曲潜力值排序","最佳 50 张谱面，前 10 张权重翻倍","时间倒序    /    最近一次排在最前"}[tab];
       if(sortBy[tab]!=SongSort.Default){
          string field=new[]{"","曲目","定数与难度",scoreLabel,rateLabel}[(int)sortBy[tab]];
          note=field+(ascending[tab]?"升序":"降序")+"    ·    点击 # 恢复默认排序";
       }
       Txt("foot").Text=visible.Count+(tab==4?" 局":" 张谱面")+"    ·    "+note;
    }
    void Go(Chart c){
       mute=true;Box("query").Clear();Combo("level").SelectedIndex=Combo("diff").SelectedIndex=0;ResetTags();mute=false;
       chosen=c;ShowTab(0);
    }
    void Shuffle(){
       if(visible.Count==0)return;
       int j=random.Next(visible.Count);if(visible.Count>1&&j==Rows.SelectedIndex)j=(j+1)%visible.Count;
       Rows.SelectedIndex=j;Rows.ScrollIntoView(Rows.SelectedItem);Tip("这次抽到   "+chosen.Title+"    ·    "+chosen.Artist);Say(Line("G041"));
    }
    void SelectEntry(Entry e){
       bool was=mute;mute=true;chosen=e.C;var c=e.C;
       ShowTags();
       Txt("pack").Text=c.Pack==""?"独立谱面":c.Pack;Txt("pack").ToolTip=Txt("pack").Text;
       Txt("title").Text=c.Name;Txt("title").ToolTip=c.Name;Txt("artist").Text=c.Artist+"   ·   "+c.Notes+" 物量";Txt("artist").ToolTip=Txt("artist").Text;
       Txt("levelTag").Text=c.Label;
       Box("cc").Text=CC(c.CC);Box("score").Clear();Combo("clear").SelectedIndex=0;
       if(tab==4&&e.Log!=null){Box("score").Text=e.Log.Score.ToString();Combo("clear").SelectedIndex=Array.IndexOf(codes,e.Log.Mark);}
       if(tab==1)Tip(e.C.Name+"    ·    目标 "+e.Number+"    ·    "+e.Hint);
       Palette();mute=false;Calc();mute=was;
    }
    static bool ReadCC(string raw,out decimal value){
       return decimal.TryParse(raw.Trim(),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out value)&&value>=1&&value<=13&&decimal.Round(value,1)==value;
    }
    static string ValidateMark(Chart c,string value,int m,out int s){
       if(!int.TryParse(value.Replace(",","").Replace("，","").Replace(" ",""),NumberStyles.None,CultureInfo.InvariantCulture,out s)||s<0||s>10000000+c.Notes)
          return "分数范围为 0 至 "+ArcEngine.N(10000000+c.Notes)+"。";
       if(m<0||m>5)return "请选择结算状态。";
       if(m==5&&s<10000000)return "PM 的分数至少为 10,000,000。";
       if(m==4){
          int min=(int)Math.Floor(10000000m-5000000m/c.Notes);
          if(s<min||s>min+c.Notes-1)return "1 FAR 分数应在 "+ArcEngine.N(min)+" 至 "+ArcEngine.N(min+c.Notes-1)+"。";
       }
       return "";
    }
    string ParseInput(out int score,out decimal cc){
       score=0;
       if(!ReadCC(Box("cc").Text,out cc))return "定数请填 1.0 到 13.0，最多一位小数。";
       return ValidateMark(chosen,Box("score").Text,Combo("clear").SelectedIndex,out score);
    }
    void Calc(){
       if(mute||sheet==null||chosen==null)return;
       decimal cc;int score;string err=ParseInput(out score,out cc);
       var c=chosen;bool blank=Box("score").Text.Trim()=="";
       Txt("scoreHint").Visibility=blank?Visibility.Visible:Visibility.Collapsed;
       Entry old;engine.Best.TryGetValue(c.Key,out old);
       Txt("personal").Text=old==null?"还未录入这张谱面":"最佳 "+ArcEngine.N(old.Points)+"    ·    "+ArcEngine.F(old.Rating)+(old.Bonus?"  含通关加成":"");
       AB("record").IsEnabled=err=="";
       bool valid=ReadCC(Box("cc").Text,out cc);
       AB("fix").IsEnabled=valid&&cc!=c.CC;
       AB("fix").Content="保存定数修正    ·    原值 "+CC(c.Base);
       if(err!=""){
          Txt("rating").Text="—";Txt("grade").Text="";Txt("delta").Text="";
          var history=log.Plays.Where(p=>p.Key==c.Key).ToList();
          Txt("summary").Text=blank&&valid?(history.Count==0?"普通及以上通关加 0.2。试算不会写入成绩。":"已记录 "+history.Count+" 局，最近 "+ArcEngine.N(history.Last().Score)+"，平均 "+ArcEngine.N((int)history.Average(p=>p.Score))+"。"):err;
          return;
       }
       int m=Combo("clear").SelectedIndex;bool bonus=m!=1&&m!=2;
       decimal rating=ArcEngine.Rate(cc,score,bonus),delta=engine.Delta(c,cc,score,bonus);
       Txt("rating").Text=ArcEngine.F(rating);Txt("grade").Text=m==5?"PM":ArcEngine.Grade(score);
       Txt("delta").Text="预计总值 "+ArcEngine.F(engine.Ptt+delta);
       Txt("summary").Text=(old==null?"首次记录":score==old.Points?"追平最佳":score>old.Points?"超过最佳 "+ArcEngine.N(score-old.Points):"距最佳 "+ArcEngine.N(old.Points-score))
          +"   ·   本局 "+(bonus?"通关 +0.2":"无通关加成")+(cc!=c.CC?"。记录时将同步修正定数。":"");
    }
    void SetConstant(decimal value){
       log.Fixes.RemoveAll(f=>f.Key==chosen.Key);chosen.CC=value;
       if(value!=chosen.Base)log.Fixes.Add(new ArcFix{Key=chosen.Key,Value=value});
       engine.Rebuild();
    }
    void FixConstant(){
       decimal cc;if(!ReadCC(Box("cc").Text,out cc))return;
       SetConstant(cc);Stats();RenderRows(false);Calc();
       if(StoreArc())Tip("定数已更新，所有历史记录已按新定数重算。");
    }
    void RecordScore(){
       int s;decimal cc;string err=ParseInput(out s,out cc);
       if(err!=""){Tip(err);return;}
       var c=chosen;int m=Combo("clear").SelectedIndex;
       if(cc!=c.CC)SetConstant(cc);
       Entry best;engine.Best.TryGetValue(c.Key,out best);
       bool pb=best==null||s>best.Points,lower=best!=null&&s<best.Points;
       bool won=engine.Record(c,s,codes[m],m!=1&&m!=2);
       string text=(won?"挑战完成！额外 +3 步   ·   ":"")+(pb?"新纪录   ":"已记录   ")+c.Name+"   "+ArcEngine.N(s)+"   ·   "+codes[m];
       Stats();RenderRows(false);Box("score").Clear();Combo("clear").SelectedIndex=0;Calc();
       if(StoreArc())Tip(text);
       bool pm=m==5||m==0&&s>=10000000&&s>10000000-5000000.0/c.Notes+c.Notes-1;
       ReactMusic(pm?"PM":m==4?"FAR":won?"WIN":lower?"LOW":s>=9900000?"EX":DislikedSong(c)?"sv":pb?"PB":"OK",s,c.Notes);
    }
    void RemovePlay(){
       var e=Rows.SelectedItem as Entry;if(tab!=4||e==null||e.Log==null)return;
       if(MessageBox.Show(hub,e.C.Title+"\n"+e.Detail+"   "+e.Number+"\n确定删除这一局并重新计算排行吗？","移除误录",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
       log.Plays.Remove(e.Log);engine.Rebuild();Stats();RenderRows(false);if(visible.Count==0){Box("score").Clear();Calc();}
       if(StoreArc())Tip("已移除这一局。");
    }
    void Official(){
       decimal x=-1;
       if(Box("actual").Text.Trim()!=""&&(!decimal.TryParse(Box("actual").Text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out x)||x>15||x<0||decimal.Round(x,3)!=x)){
          Tip("请输入 0 至 15 之间的数值，最多三位小数。");return;
       }
       bool drop=x>=0&&log.Official>x;log.Official=x;Box("actual").Text=x<0?"":ArcEngine.F(x);
       if(StoreArc())Tip(x<0?"已切回本地估算。":"已记下游戏内 PTT   "+ArcEngine.F(x)+"，不影响本地估算。");
       if(drop)ReactMusic("DOWN");
    }
    void HelpArc(){
       MessageBox.Show(hub,"本地曲库为社区 7.1.0 快照，未连接游戏账号。可在右侧修正定数，也可点「导出谱面」，用 Excel 新增谱面或修改定数、SV，再点「导入谱面」。\n\n潜力值按 7.0 社区规则估算。单曲以 950 万为定数原点，980 万为 +1，1000 万封顶 +2。普通及以上通关再加 0.2。按谱面分别取最高分和最佳通关状态。\n\n总值 =（前 50 名总和 + 前 10 名总和）÷ 60。空位计 0，未录全时通常低于游戏。B30 独立展示。\n\n曲库来自 TechnicalVessel 和 Arcaea Toolbelt。支持在旅程页复制或批量粘贴成绩。手填 PTT 只影响徽章和掉分动画。","曲库与算法",MessageBoxButton.OK,MessageBoxImage.Information);
    }
    string Dump(){
       var b=new StringBuilder("曲名\t难度\t分数\t结算\t曲师\t时间\n");
       foreach(var p in log.Plays){
          Chart c;if(!engine.Charts.TryGetValue(p.Key,out c))continue;
          b.AppendLine(string.Join("\t",new[]{c.Name,c.Diff,p.Score.ToString(),p.Mark,c.Artist,p.Time}));
       }
       return b.ToString();
    }
    List<ArcPlay> ParseRows(string text){
       var list=new List<ArcPlay>();int n=0;
       foreach(var line in text.Replace("\r","").Split('\n')){
          n++;if(string.IsNullOrWhiteSpace(line)||line.StartsWith("曲名\t"))continue;
          var f=line.Split('\t').Select(s=>s.Trim()).ToArray();
          string err="第 "+n+" 行";
          if(f.Length<4||f.Length>6)throw new FormatException(err+"需要 4 至 6 列，请从表格复制。");
          var charts=engine.Charts.Values.Where(c=>c.Name.Equals(f[0],StringComparison.OrdinalIgnoreCase)&&c.Diff==f[1].ToUpperInvariant()&&(f.Length<5||f[4]==""||c.Artist==f[4])).ToList();
          if(charts.Count!=1)throw new FormatException(err+(charts.Count==0?"找不到对应谱面。":"有重名曲，请在第五列写曲师。"));
          int m=Array.IndexOf(codes,f[3].ToUpperInvariant());int score;
          string bad=ValidateMark(charts[0],f[2],m,out score);if(bad!="")throw new FormatException(err+bad);
          DateTime date=DateTime.Now;
          if(f.Length==6&&!DateTime.TryParseExact(f[5],"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out date))throw new FormatException(err+"时间格式应为 yyyy-MM-dd HH:mm:ss。");
          list.Add(new ArcPlay{Key=charts[0].Key,Time=date.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture),Score=score,Mark=codes[m],Bonus=m!=1&&m!=2});
       }
       return list;
    }
    Chart RegisterChart(string title,string artist,string diff,string level,decimal cc,int notes){
       string raw=string.Join("\t",new[]{title,artist,diff,level,CC(cc),notes.ToString(CultureInfo.InvariantCulture),"本地补充","-1",""});
       var item=new Chart(raw);
       if(engine.Charts.Keys.Any(k=>string.Equals(k,item.Key,StringComparison.OrdinalIgnoreCase)))return null;
       var related=engine.Charts.Values.FirstOrDefault(c=>c.SongKey==item.SongKey);
       if(related!=null){item.SourceSide=item.Side=related.Side;raw=raw.Replace("\t-1\t","\t"+item.Side+"\t");}
       engine.Charts.Add(item.Key,item);log.Additions.Add(raw);return item;
    }
    void AddChart(){
       var form=new Window{Title="补充本地谱面",Owner=hub,Width=416,Height=425,WindowStartupLocation=WindowStartupLocation.CenterOwner,
          ResizeMode=ResizeMode.NoResize,Background=B("F5F4FE")};
       var stack=new StackPanel{Margin=new Thickness(22)};form.Content=stack;
       var title=new TextBox{MaxLength=120};var artist=new TextBox{MaxLength=100};
       var diff=new ComboBox{ItemsSource=((string[])Combo("diff").ItemsSource).Skip(1),SelectedIndex=2};
       var level=new ComboBox{ItemsSource=((string[])Combo("level").ItemsSource).Skip(1),SelectedIndex=10};
       var cc=new TextBox{MaxLength=4};var notes=new TextBox{MaxLength=4};
       var labels=new[]{"曲名","曲师","难度","等级","定数","物量"};
       var inputs=new Control[]{title,artist,diff,level,cc,notes};
       for(int i=0;i<inputs.Length;i++){
          var row=new DockPanel{Height=32,Margin=new Thickness(0,0,0,10)};
          row.Children.Add(new TextBlock{Text=labels[i],Width=62,FontSize=14,VerticalAlignment=VerticalAlignment.Center});
          inputs[i].VerticalContentAlignment=VerticalAlignment.Center;inputs[i].Padding=new Thickness(6,3,6,3);
          row.Children.Add(inputs[i]);stack.Children.Add(row);
       }
       var message=new TextBlock{Text="成绩按曲名、曲师和难度区分，保存前请仔细核对。",Foreground=B("6C507E"),Height=32,TextWrapping=TextWrapping.Wrap};
       var save=new Button{Content="添加到曲库",Height=36};
       stack.Children.Add(message);stack.Children.Add(save);
       save.Click+=delegate{
          decimal v;int count;
          string name=title.Text.Trim(),who=artist.Text.Trim();
          if(name==""||who==""||(name+who).IndexOfAny(new[]{'|','\r','\n','\t'})!=-1){message.Text="请填写曲名和曲师，不含竖线、换行或制表符。";return;}
          if(!ReadCC(cc.Text,out v)||!int.TryParse(notes.Text,out count)||count<1||count>9999){message.Text="定数范围 1.0 至 13.0，物量范围 1 至 9999。";return;}
          var item=RegisterChart(name,who,(string)diff.SelectedItem,(string)level.SelectedItem,v,count);
          if(item==null){message.Text="曲库中已存在此谱面。";return;}
          form.Close();Go(item);if(StoreArc())Tip("已加入本地曲库   "+item.Title);
       };form.ShowDialog();
    }
    void Transfer(bool copy){
       if(copy){
          try{Clipboard.SetText(Dump());Tip("已复制全部 "+log.Plays.Count+" 条成绩，可粘贴进电子表格。");}
          catch{Tip("剪贴板被占用，请重试。");}
          return;
       }
       var form=new Window{Title="批量录入",Owner=hub,Width=590,Height=396,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=B("F6F4FC")};
       var stack=new StackPanel{Margin=new Thickness(20)};form.Content=stack;
       stack.Children.Add(new TextBlock{Text="从表格复制以下各列，用 Tab 分隔。重复导入前请先核对。\n曲名　难度　分数　结算　曲师（同名必填）　时间（选填）\n结算可用 TC、EASY、LOST、FR、1FAR、PM。批量录入不结算今日挑战。",FontSize=13,LineHeight=21});
       var box=new TextBox{Height=186,Margin=new Thickness(0,10,0,9),AcceptsReturn=true,AcceptsTab=true,FontSize=13,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
       stack.Children.Add(box);var status=new TextBlock{Foreground=B("983152")};stack.Children.Add(status);
       var add=new Button{Content="检查并录入",Width=125,Height=32,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,5,0,0)};
       stack.Children.Add(add);add.Click+=delegate{
          try{
             var plays=ParseRows(box.Text);if(plays.Count==0){status.Text="请先粘贴成绩。";return;}
             if(MessageBox.Show(form,"将追加 "+plays.Count+" 条，已有记录不会被覆盖。继续吗？","确认导入",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
             log.Plays.AddRange(plays);log.Plays=log.Plays.OrderBy(p=>p.Time).ToList();engine.Rebuild();Stats();ShowTab(4);if(StoreArc())Tip("已录入 "+plays.Count+" 条成绩。");form.Close();
          }catch(FormatException ex){status.Text=ex.Message;}
       };form.ShowDialog();
    }
    void Map(){
       var visual=new DrawingVisual();
       int at=engine.Steps/10;
       string[] names={"初光","云岸","星桥","夜航","月海","天穹"};
       Txt("dist").Text="第 "+(at+1)+" 站   "+names[at%6]+"    ·    "+engine.Steps+" 步";
       using(var ctx=visual.RenderOpen()){
          d=ctx;
          d.DrawRoundedRectangle(B(Dark?"211E39":"F1EFFD"),null,new Rect(0,0,552,97),12,12);
          int first=at/5*5;
          for(int i=0;i<6;i++){
             double x=41+94*i,y=i%2==0?45:28;
             if(i<5){
                var pt=new Point(x,y);var next=new Point(x+94,73-y);
                d.DrawLine(new Pen(B(Dark?"564F7B":"D1C6EE"),3),pt,next);
                double frac=Limit((engine.Steps-(first+i)*10)/10.0,0,1);
                d.DrawLine(new Pen(B("D779AA"),3),pt,pt+(next-pt)*frac);
             }
          }
          for(int i=0;i<6;i++){
             double x=41+94*i,y=i%2==0?45:28;
             bool current=first+i==at;
             E(x,y,current?15:11,current?15:11,current?"F39DBF":first+i<at?"8C6EC3":"ADA3CA");
             Star(x,y,current?1:.7,current?"FFE190":"FFFFFF");
             label(names[(first+i)%6]+" "+((first+i)*10),x,y+28,11,Dark?"E3DFFF":"544575");
          }
          d=null;
       }
       var bmp=new RenderTargetBitmap(1104,194,192,192,PixelFormats.Pbgra32);bmp.Render(visual);A<Image>("map").Source=bmp;
    }
    string response="";
    double musicEnd;
    void ReactMusic(string type,int score=0,int notes=0){
       response=type;musicEnd=t+4;
       React(type=="DOWN"?Mood.Idle:type=="FAR"?Mood.Mad:Mood.Happy,2.6);
       if(type=="DOWN")sleep=true;
       Say(SpeakFor(type=="LOW"?"DOWN":type,score:score,notes:notes));
       if(words!="")until=t+3.5;
    }
    void DrawMusic(bool dancing){
       if(engine==null)return;
       if(dancing){
          for(int i=-1;i<=1;i+=2){
             double a=(85+46*Sin(12*t)*i)*Math.PI/180;
             var hand=new Point(120+i*(26+44*Math.Sin(a)),222+44*Math.Cos(a));
             var ribbon=new StreamGeometry();
             using(var p=ribbon.Open()){
                p.BeginFigure(new Point(120+i*113,59),false,false);
                p.BezierTo(new Point(120+i*50,85+Sin(7*t)*35),new Point(120+i*150,152+Sin(9*t+i)*45),hand,true,true);
             }
             string c=i<0?"399FDA":"EA507F";
             d.DrawGeometry(null,new Pen(B("60"+c),11),ribbon);d.DrawGeometry(null,new Pen(B(c),5),ribbon);
             d.DrawGeometry(null,new Pen(B("D9FFFFFF"),1.2),ribbon);
             E(hand.X,hand.Y,7,7,c);E(hand.X,hand.Y,4,4,"FFFFFF");
          }
       }
       if(!drag&&(dancing||t<musicEnd)){
          for(int i=0;i<10;i++){
             double v=(t*86+i*61)%212;
             T(i%2==0?13+13*Sin(t*4+i):227+11*Sin(t*3+i),58+v);
             R(100*t+i*43,0,0);P("M0 -7 L4 0 0 7 -4 0Z",response=="DOWN"&&!dancing?"9991B8":i%3==0?"F987AB":i%3==1?"82CCEE":"F6D67C",1,"FFFFFF");Pop();Pop();
          }
       }
       if(log.Frame&&!drag&&t>=until&&mood==Mood.Idle&&pose!=Pose.Peek&&(log.Official>=0||engine.Top.Count>0)){
          string val=log.Official>=0?ArcEngine.F(log.Official):engine.Top.Count==0?"PTT":ArcEngine.F(engine.Ptt);
          T(120,24);P("M-38 0 L-27 -14 H27 L38 0 27 14 H-27Z",Dark?"403263":"F1F5FF",2,Dark?"CC96F2":"71B7E9");
          label(val,0,-.6,13,Dark?"F5EAFF":"453B74");Pop();
       }
    }
    void SnapshotArc(string name){
       hub.UpdateLayout();
       var target=new RenderTargetBitmap(1218,853,120,120,PixelFormats.Pbgra32);
       target.Render(sheet);SavePng(target,name+".png");
    }
    void TestSideThemes(){
       var original=chosen;
       string[] titles={"Sayonara Hatsukoi","Grievous Lady","Testify","Lament Rain","DEINOS PHAINEIN","DREAD AREA"};
       string[] sides={"光侧","暗侧","消色侧","殸侧","灾厄侧","消色侧"};
       bool[] expected={false,true,false,false,true,false};
       Combo("theme").SelectedItem="跟随曲目";
       for(int i=0;i<titles.Length;i++){
          Go(engine.Charts.Values.First(c=>c.Name==titles[i]&&c.Diff=="FTR"));
          Check(chosen.SideText==sides[i]&&Dark==expected[i],"自动配色 "+titles[i]);
          Check(sheet.Background==B(expected[i]?"1D1A34":"F1F4FC"),"界面背景 "+titles[i]);
          if(i>=2)SnapshotArc("side"+i);
          Combo("theme").SelectedItem="光明";Check(!Dark,"手动光明");
          Combo("theme").SelectedItem="对立";Check(Dark,"手动对立");
          Combo("theme").SelectedItem="跟随曲目";Check(Dark==expected[i],"恢复自动配色");
       }
       Go(original);
    }
    void TestRowSorting(){
       var expected=new[]{"INS 11","BYD 11","ETR 11","FTR 11","PRS 11","PST 11","INS 10+"};
       var cases=expected.Reverse().Select((label,i)=>new Entry{
          C=new Chart("T"+i+"\ta\t"+label.Replace(' ','\t')+"\t11.0\t1000\tpack\t1\t")
       }).ToList();
       foreach(bool asc in new[]{true,false}){
          var ordered=SortedRows(cases,SongSort.Difficulty,asc,0);
          Check(ordered.Select(e=>e.C.Label).SequenceEqual(asc?expected.Reverse():expected),"同定数的等级和难度顺序");
       }
       var first=cases[0];var second=cases[1];
       first.Log=new ArcPlay();first.Points=9999999;first.Rating=12.15m;
       second.Log=new ArcPlay();second.Points=10000000;second.Rating=9.3m;
       Check(SortedRows(cases,SongSort.Points,false,0).First()==second &&
          SortedRows(cases,SongSort.Rating,false,0).First()==first,"千万分与单曲数值排序");
       var original=visible.Select(e=>e.C.Key).ToArray();
       var current=chosen;
       Action<string> click=id=>AB(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
       Box("score").Text="9678901";
       click("diffHead");
       Check(visible.Select(e=>e.C.CC).SequenceEqual(visible.Select(e=>e.C.CC).OrderByDescending(x=>x)),"难度首击降序");
       SnapshotArc("sortedCC");
       click("ccHead");
       Check(ascending[0]&&visible.First().C.CC<visible.Last().C.CC,"定数和难度共享方向");
       click("songHead");Check(!ascending[0]&&visible.First().Song==original.Select(k=>engine.Charts[k].Name).Last(),"曲名降序");
       click("songHead");Check(visible.Select(e=>e.C.Key).SequenceEqual(original),"曲名升序与原逻辑相同");
       foreach(string id in new[]{"scoreHead","rateHead"}){
          foreach(bool asc in new[]{false,true}){
             click(id);
             var recorded=visible.TakeWhile(e=>e.Log!=null).ToList();
             var numbers=recorded.Select(e=>id=="scoreHead"?e.Points:e.Rating).ToList();
             Check(recorded.Count==engine.Best.Count && recorded.Count>1 &&
                numbers.SequenceEqual(asc?numbers.OrderBy(v=>v):numbers.OrderByDescending(v=>v)),"按数值排序且未录分始终置底");
          }
       }
       Check(current==chosen&&Box("score").Text=="9678901","切换排序保留录分草稿");
       Box("score").Clear();click("scoreHead");SnapshotArc("sortedScore");
       Combo("diff").SelectedItem="FTR";
       Check(sortBy[0]==SongSort.Points&&visible.All(e=>e.C.Diff=="FTR")&&visible.First().Points==visible.Max(e=>e.Points),"筛选保留排序");
       Combo("diff").SelectedIndex=0;click("resetOrder");
       Check(visible.Select(e=>e.C.Key).SequenceEqual(original),"恢复默认顺序");
       ShowTab(2);
       var top=engine.Top.Select(e=>e.C.Key).ToList();
       click("ccHead");
       Check(visible.All(e=>top[int.Parse(e.Rank)-1]==e.C.Key)&&top.SequenceEqual(engine.Top.Select(e=>e.C.Key)),"B30 保留排名");
       click("resetOrder");ShowTab(4);
       var item=visible.First(e=>visible.Count(v=>v.C==e.C)>1);
       Rows.SelectedItem=item;click("scoreHead");
       Check(((Entry)Rows.SelectedItem).Log==item.Log,"成绩簿同谱面保留选中局");
       ShowTab(0);click("diffHead");click("ccHead");
       hub.Close();
       RestoreOrders(null);
       Check(sortBy.All(s=>s==SongSort.Default)&&!ascending.Any(v=>v),"旧版存档使用默认排序");
       RestoreOrders(ArcLog.Read(arcFile).SortOrders);
       OpenHub();
       Check(sortBy[0]==SongSort.Difficulty&&ascending[0]&&visible.First().C.CC<visible.Last().C.CC&&
          (string)AB("diffHead").Tag=="asc"&&(string)AB("ccHead").Tag=="asc","重新打开曲库恢复排序和箭头");
       click("ccHead");Check(!ascending[0],"重开后点击反转已保存方向");
       click("resetOrder");ShowTab(4);
       Check(sortBy[4]==SongSort.Points&&!ascending[4]&&visible.First().Points==visible.Max(e=>e.Points),"成绩簿独立记忆降序");
       RestoreOrders(ArcLog.Read(arcFile).SortOrders);
       Check(sortBy[0]==SongSort.Default&&sortBy[4]==SongSort.Points,"重置仅影响当前页并持久化");
       click("resetOrder");
    }
    void TestMusic(){
       Check(engine.Charts.Count>1800,"曲库资源");
       Check(ArcEngine.Rate(10m,9500000,false)==10m&&ArcEngine.Rate(10m,9800000,true)==11.2m&&ArcEngine.Rate(10m,9900000,true)==11.7m&&ArcEngine.Rate(10m,10000100,true)==12.2m,"分段试算");
       Check(ArcEngine.Weighted(Enumerable.Repeat(10m,50))==10m&&ArcEngine.Weighted(Enumerable.Repeat(12m,10).Concat(Enumerable.Repeat(9m,40)))==10m,"B50 加权");
       OpenHub();SnapshotArc("hub");TestSideThemes();TestLabels();
       var extra=RegisterChart("Test Song","Test Artist","FTR","9",9.3m,925);
       Check(extra!=null&&RegisterChart("Test Song","Test Artist","FTR","9",9.3m,925)==null,"补充谱面去重");
       var exported=ReadCharts(new MemoryStream(NewChartBook()));
       Check(exported.Count==engine.Charts.Count&&exported.Changes==0&&exported.Pending==1,"新增谱面可导出");
       Box("query").Text="里黑";Combo("diff").SelectedItem="FTR";Check(visible.Count>0&&chosen.Name=="Grievous Lady","别名查曲");
       Box("query").Text="Testify";Combo("diff").SelectedItem="BYD";Check(chosen.Name=="Testify","难度过滤");
       var c=chosen;
       engine.SetTask(c);Box("score").Text="9,800,000";Check(AB("record").IsEnabled,"分数输入");
       RecordScore();Check(engine.Top.Count==1&&engine.Steps==4,"挑战结算");
       Box("score").Text="9,600,000";RecordScore();
       Check(engine.Top.Count==1&&engine.Top[0].Points==9800000&&log.Plays.Count==2&&engine.Steps==5,"重复成绩");
       Box("score").Text="10000000";Combo("clear").SelectedIndex=5;RecordScore();Check(response=="PM","PM");
       Box("score").Text="9998000";Combo("clear").SelectedIndex=4;Check(AB("record").IsEnabled,"1 FAR");
       RecordScore();Check(response=="FAR","FAR");
       Box("score").Text="99999999";Check(!AB("record").IsEnabled,"非法成绩");
       Box("actual").Text="11.55";Official();Box("actual").Text="11.4";Official();Check(response=="DOWN","掉分");
       React(Mood.Idle,0);
       var query=ParseRows(Dump());Check(query.Count==4&&query[0].Key==c.Key,"表格往返");
       var saved=ArcLog.Read(arcFile);Check(saved.Plays.Count==4&&saved.Wins.Count==1&&new ArcEngine(saved).Charts.ContainsKey(extra.Key),"成绩和补充谱面持久化");
       Check(ArcEngine.F(engine.Ptt)=="0.473","不足 50 首补零");
       SetConstant(11.5m);Check(engine.Top[0].Rating==13.7m,"修正定数重算");SetConstant(c.Base);
       Check(log.Fixes.Count==0,"还原定数");
       bool rejected=false;try{ParseRows("Testify\tBYD\t10000000\tPM\n缺少字段");}catch(FormatException){rejected=true;}
       Check(rejected&&log.Plays.Count==4,"导入整批校验");
       foreach(var song in engine.Charts.Values.Where(x=>x.CC>=9.8m&&x.CC<=10.6m).Take(61))
          engine.Record(song,9680000+engine.Data.Plays.Count*4300,"TC",true);
       Stats();ShowTab(2);Check(visible.Count==30,"B30");SnapshotArc("best");
       ShowTab(3);Check(visible.Count==50,"B50");
       ShowTab(1);Check(visible.Count>0&&visible.All(e=>e.Gain>0),"推荐");SnapshotArc("push");
       var check=new ArcEngine(ArcLog.Read(arcFile));
       check.Data.Plays=new List<ArcPlay>(log.Plays);check.Rebuild();
       var rec=visible[0];check.Record(rec.C,rec.Target,"TC",true);
       Check(Math.Abs(check.Ptt-engine.Ptt-rec.Gain)<.00000001m,"预测与实际录分增量相同");
       ShowTab(4);Check(visible.Count==65,"成绩记录");
       ShowTab(0);TestRowSorting();
       ShowTab(5);SnapshotArc("trip");
       Combo("theme").SelectedIndex=1;Go(engine.Charts.Values.First(x=>x.Name=="Sayonara Hatsukoi"&&x.Diff=="FTR"));SnapshotArc("light");
       var savedBook=book;var savedPrefs=prefs;
       book=new Diary{Love=0,Sugar=80};prefs=new DesktopPrefs();
       int[] added={920,921,925};
       string[] pmKeys={"PM.3","PM.near","PM.max"};
       for(int i=0;i<added.Length;i++){
          Go(extra);
          Box("score").Text=(10000000+added[i]).ToString();
          Combo("clear").SelectedIndex=i==2?0:5;
          RecordScore();
          Check(response=="PM"&&words==Line(pmKeys[i]),"录入 925 物量的 PM 及 TC 自动判断 "+pmKeys[i]);
       }
       book=savedBook;prefs=savedPrefs;
       hub.Close();
       TestPoses();
       foreach(string file in new[]{arcFile,arcFile+".bak"})if(File.Exists(file))File.Delete(file);
    }
    void TestPoses(){
       var v=new DrawingVisual();t=6000;gx=gy=0;drag=false;suit=0;pose=Pose.Stand;
       using(var ctx=v.RenderOpen()){
          d=ctx;
          d.DrawRectangle(B("FAF7FE"),null,new Rect(0,0,960,310));
          for(int i=0;i<4;i++){
             T(240*i,5);
             if(i==0){React(Mood.Dance,5);Say("红蓝蛇，接住啦！");}
             else ReactMusic(new[]{"","PM","FAR","DOWN"}[i]);
             t+=.64;DrawPet();Pop();
          }d=null;
       }
       var target=new RenderTargetBitmap(1200,388,120,120,PixelFormats.Pbgra32);
       target.Render(v);SavePng(target,"motions.png");
    }
}
