using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Win32;

partial class Good {
    static readonly Dictionary<string,int> dialogueFaces=new Dictionary<string,int>{
       {"/咦",352},{"/棒棒糖",147},{"/问号脸",268}
    };
    // Capturing the matched tokens keeps text in even slots and faces in odd ones.
    static readonly Regex dialoguePattern=new Regex("("+string.Join("|",dialogueFaces.Keys.Select(Regex.Escape))+")");
    string[] DialogueParts(string value){
       if(value.IndexOf('/')<0)return null;
       var parts=dialoguePattern.Split(value);
       if(parts.Length==1)return null;
       ReadFaces();
       return parts;
    }
    void SetDialogue(TextBlock block,string value){
       var parts=DialogueParts(value);
       block.Inlines.Clear();
       System.Windows.Automation.AutomationProperties.SetName(block,value);
       if(parts==null){block.Text=value;return;}
       int size=(int)Math.Round(block.FontSize*1.32);
       for(int i=0;i<parts.Length;i++){
          if(i%2==1){
             var face=FaceIcon(dialogueFaces[parts[i]],size);
             face.Margin=new Thickness(1,0,1,0);
             face.IsHitTestVisible=false;
             block.Inlines.Add(new InlineUIContainer(face){BaselineAlignment=BaselineAlignment.Center});
          }else if(parts[i].Length>0)block.Inlines.Add(new Run(parts[i]));
       }
    }
    string lastFaceLine;
    DrawingGroup faceLine;
    void DrawDialogue(string value){
       // The pet redraws every frame. Measure and compose each mixed line just once.
       if(lastFaceLine!=value){
          var parts=DialogueParts(value);
          if(parts==null){
             label(value,120,22,Math.Min(15,195.0/Math.Max(1,value.Length)),ink);
             return;
          }
          var type=new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
          var runs=parts.Select((s,i)=>i%2==1||s.Length==0?null:new FormattedText(s,CultureInfo.CurrentCulture,
             FlowDirection.LeftToRight,type,15,B(ink),1.0)).ToArray();
          double size=dialogueFaces.ContainsKey(value)?27:22,slot=size+2;
          double width=slot*(parts.Length/2)+runs.Sum(r=>r==null?0:r.WidthIncludingTrailingWhitespace);
          double scale=Math.Min(1,196/width);
          var group=new DrawingGroup();
          RenderOptions.SetBitmapScalingMode(group,BitmapScalingMode.HighQuality);
          using(var dc=group.Open()){
             dc.PushTransform(new TranslateTransform(120,22));
             dc.PushTransform(new ScaleTransform(scale,scale));
             double x=-width/2;
             for(int i=0;i<runs.Length;i++){
                if(i%2==1){
                   dc.DrawImage(FaceImage(dialogueFaces[parts[i]]),new Rect(x+1,-size/2,size,size));
                   x+=slot;continue;
                }
                var run=runs[i];
                if(run==null)continue;
                dc.DrawText(run,new Point(x,-run.Height/2));x+=run.WidthIncludingTrailingWhitespace;
             }
             dc.Pop();dc.Pop();
          }
          group.Freeze();faceLine=group;lastFaceLine=value;
       }
       d.DrawDrawing(faceLine);
    }
    readonly Random voice=new Random();
    sealed class VoiceLines:Dictionary<string,List<string>> {
       public int Total {get{return Values.Sum(lines=>lines.Count);}}
       public VoiceLines Copy(){
          var result=new VoiceLines();
          foreach(var p in this)result[p.Key]=new List<string>(p.Value);
          return result;
       }
    }
    VoiceLines script,defaultsTalk;
    string ScriptPath {get{return Path.Combine(Path.GetDirectoryName(savePath),"dialogue.xlsx");}}
    Stream VoiceTemplate(){return typeof(Good).Assembly.GetManifestResourceStream("Dialogue.xlsx");}
    static readonly System.Text.RegularExpressions.Regex tokenPattern=new System.Text.RegularExpressions.Regex(@"\{[^{}]*\}");
    static bool ProgramKey(string key){return key.StartsWith("G",StringComparison.Ordinal);}
    static bool ReferenceOnly(string key){
       int n;
       return ProgramKey(key)&&key.Length==4&&int.TryParse(key.Substring(1),out n)&&n>=58&&n<=80;
    }
    static bool ReasonKey(string key){
       return ProgramKey(key)&&string.CompareOrdinal(key,"G042")>=0&&string.CompareOrdinal(key,"G050")<=0;
    }
    static string[] VoiceShared(ZipArchive z){
       return z.GetEntry("xl/sharedStrings.xml")==null?new string[0]:XmlPart(z,"xl/sharedStrings.xml").Descendants(ns+"si").Select(Rich).ToArray();
    }
    // Use worksheet relationships, since Excel can renumber the parts after a sheet is moved.
    static Dictionary<string,string> VoiceSheets(ZipArchive z){
       XNamespace rel="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
       var links=XmlPart(z,"xl/_rels/workbook.xml.rels").Root.Elements()
          .ToDictionary(e=>(string)e.Attribute("Id"),e=>(string)e.Attribute("Target"));
       var paths=new Dictionary<string,string>();
       foreach(var e in XmlPart(z,"xl/workbook.xml").Descendants(ns+"sheet")){
          string name=(string)e.Attribute("name");
          if(name!="互动台词"&&name!="程序台词")continue;
          string path=links[(string)e.Attribute(rel+"id")];
          paths.Add(name,path.StartsWith("/")?path.Substring(1):"xl/"+path);
       }
       if(!paths.ContainsKey("互动台词"))throw new InvalidDataException("未找到「互动台词」工作表，请用导出的模板。");
       return paths;
    }
    VoiceLines ReadScript(Stream source,VoiceLines original){
       var result=new VoiceLines();
       if(original!=null)foreach(string key in original.Keys)result[key]=new List<string>();
       using(var z=new ZipArchive(source,ZipArchiveMode.Read)){
          var shared=VoiceShared(z);
          var sheets=VoiceSheets(z);
          // Legacy one-sheet exports do not affect the newer program dialogue.
          if(original!=null&&!sheets.ContainsKey("程序台词"))
             foreach(string key in original.Keys.Where(ProgramKey))result[key]=new List<string>((script??original)[key]);
          foreach(var sheet in sheets){
             bool program=sheet.Key=="程序台词";
             int column=program?4:5;
             var rows=XmlPart(z,sheet.Value).Descendants(ns+"row").ToList();
             bool legacyPm=original!=null&&!program&&rows.Count>0&&
                !(Fields(rows[0],shared)[0]??"").Contains("PM 分档");
             var header=rows.FirstOrDefault(r=>(string)r.Attribute("r")=="3");
             if(header==null || Fields(header,shared)[0]!=(program?"参考号":"编号") ||
                !(Fields(header,shared)[column]??"").Contains(program?"文字":"台词"))
                throw new InvalidDataException(sheet.Key+" 的第 3 行表头不匹配，请保留原列顺序。");
             foreach(var row in rows.SkipWhile(r=>r!=header).Skip(1)){
                var f=Fields(row,shared);
                string key=(f[0]??"").Trim(),v=(f[column]??"").Trim();
                string where=sheet.Key+" 第 "+(string)row.Attribute("r")+" 行";
                if(program&&ReferenceOnly(key))continue;
                if(row.Elements(ns+"c").Any(c=>c.Element(ns+"f")!=null &&
                   ((string)c.Attribute("r")=="A"+row.Attribute("r").Value ||
                    (string)c.Attribute("r")==(program?"E":"F")+row.Attribute("r").Value)))
                   throw new InvalidDataException(where+" 的编号和台词只接受纯文字。");
                if(key==""&&v=="")continue;
                if(key=="PM.max"||key=="PM.near")legacyPm=false;
                if(key=="" || ProgramKey(key)!=program || original!=null&&!original.ContainsKey(key))
                   throw new InvalidDataException(where+" 编号无效。请复制同一条件的 A 列编号。");
                if(!result.ContainsKey(key))result.Add(key,new List<string>());
                if(v=="")continue;
                int limit=ReasonKey(key)?120:36;
                if(v.Length>limit||v.Any(char.IsControl))
                   throw new InvalidDataException(where+" 请填写不超过 "+limit+" 个字符的单行文字。");
                if(original!=null){
                   string text=original[key][0];
                   string rest=tokenPattern.Replace(v,m=>text.Contains(m.Value)?"":m.Value);
                   if(rest.Contains("{")||rest.Contains("}"))throw new InvalidDataException(where+" 含有未知占位符，请核对 "+key+"。");
                }
                result[key].Add(v);
             }
             // Older spreadsheets had only PM.3. Preserve intentional mutes on import.
             if(legacyPm&&result["PM.3"].Count>0){
                foreach(string key in new[]{"PM.max","PM.near"})
                   result[key]=new List<string>((script??original)[key]);
             }
          }
       }
       return result;
    }
    void InitVoices(){
       using(var file=VoiceTemplate())defaultsTalk=ReadScript(file,null);
       script=defaultsTalk;
       if(!File.Exists(ScriptPath))return;
       try{using(var file=File.OpenRead(ScriptPath))script=ReadScript(file,defaultsTalk);}
       catch(Exception){script=defaultsTalk;voiceWarning="自定义台词无法读取，已临时使用内置台词。";}
    }
    string voiceWarning="";
    // Rebuild from trusted template rows. Keep a blank slot for disabled triggers.
    byte[] VoiceBook(VoiceLines source){
       using(var buffer=new MemoryStream()){
          using(var file=VoiceTemplate())file.CopyTo(buffer);
          buffer.Position=0;
          using(var z=new ZipArchive(buffer,ZipArchiveMode.Update,true)){
             var shared=VoiceShared(z);
             foreach(var part in VoiceSheets(z)){
                bool program=part.Key=="程序台词";
                int col=program?4:5,last=3;
                var doc=XmlPart(z,part.Value);
                var body=doc.Descendants(ns+"sheetData").Single();
                var written=new HashSet<string>();
                foreach(var row in body.Elements(ns+"row").Skip(3).ToList()){
                   var fields=Fields(row,shared);
                   string key=fields[0];
                   row.Remove();
                   // One template row per key supplies the style for the whole group.
                   if(!written.Add(key))continue;
                   IEnumerable<string> lines=ReferenceOnly(key)?new[]{fields[col]}:source[key].DefaultIfEmpty("");
                   foreach(string value in lines){
                      var next=new XElement(row);
                      next.SetAttributeValue("r",++last);
                      foreach(var c in next.Elements(ns+"c"))
                         c.SetAttributeValue("r",((string)c.Attribute("r")).TrimEnd("0123456789".ToCharArray())+last);
                      PutCell(next,col,value,false);
                      if(value.Length>(program?24:20))
                         next.SetAttributeValue("ht",Math.Max((double?)next.Attribute("ht")??26,20*Math.Ceiling(value.Length/(program?24.0:20.0))+10));
                      body.Add(next);
                   }
                }
                string end=(program?"G":"H")+last;
                var dim=doc.Root.Element(ns+"dimension");
                if(dim!=null)dim.SetAttributeValue("ref","A1:"+end);
                StorePart(z,part.Value,doc);
                string path="xl/tables/table"+(program?2:1)+".xml";
                var table=XmlPart(z,path);
                table.Root.SetAttributeValue("ref","A3:"+end);
                table.Root.Element(ns+"autoFilter").SetAttributeValue("ref","A3:"+end);
                StorePart(z,path,table);
             }
          }
          return buffer.ToArray();
       }
    }
    void InstallScript(VoiceLines data){
       Directory.CreateDirectory(Path.GetDirectoryName(ScriptPath));
       var tmp=ScriptPath+".tmp";
       byte[] bytes=VoiceBook(data);
       using(var file=new MemoryStream(bytes)){
          var saved=ReadScript(file,defaultsTalk);
          if(data.Any(p=>!saved[p.Key].SequenceEqual(p.Value)))throw new InvalidDataException("台词写入校验失败。");
       }
       File.WriteAllBytes(tmp,bytes);
       if(File.Exists(ScriptPath))File.Replace(tmp,ScriptPath,ScriptPath+".bak");else File.Move(tmp,ScriptPath);
       script=data;voiceWarning="";festivalCache=null;followWords.Clear();
    }
    void VoiceFile(bool import){
       try{
          if(import){
             var dlg=new OpenFileDialog{Filter="Excel (*.xlsx)|*.xlsx",Title="导入互动台词"};
             if(dlg.ShowDialog(desk)!=true)return;
             VoiceLines data;
             using(var file=File.OpenRead(dlg.FileName))data=ReadScript(file,defaultsTalk);
             InstallScript(data);VoiceSample(false);
             Setting<TextBlock>("status").Text="已导入 "+script.Total+" 句，"+script.Values.Count(v=>v.Count==0)+" 个条件已停用。";
          }else{
             var dlg=new SaveFileDialog{Filter="Excel (*.xlsx)|*.xlsx",FileName="古德互动台词.xlsx"};
             if(dlg.ShowDialog(desk)!=true)return;
             File.WriteAllBytes(dlg.FileName,VoiceBook(script));
             Setting<TextBlock>("status").Text="已导出。互动台词改 F 列，程序台词改 E 列。";
          }
       }catch(Exception e){Setting<TextBlock>("status").Text="操作失败，原台词未变。"+e.Message;}
    }
    static readonly string[] TalkNames={"初相识","好朋友","最佳搭档","心有灵犀","损友","老登级损友"};
    static readonly int[] LoveLevels={0,35,65,90,200,500};
    int Relation {get{return !prefs.TalkLove?0:prefs.TalkTier<0?Affinity:Math.Min(Affinity,prefs.TalkTier);}}
    int unlockedTier;
    bool settingTier;
    int SelectedTalkTier(){
       int selected=(int)Setting<Slider>("talkLevel").Value;
       return selected>=unlockedTier?-1:selected;
    }
    int PreviewTier {get{return Flag("TalkLove")?Math.Min(Affinity,(int)Setting<Slider>("talkLevel").Value):0;}}
    void SetTalkLevel(int choice){
       var slider=Setting<Slider>("talkLevel");
       unlockedTier=Affinity;
       settingTier=true;
       slider.Maximum=unlockedTier;
       slider.Value=choice<0?unlockedTier:Math.Min(choice,unlockedTier);
       settingTier=false;
       var labels=Setting<Grid>("levelLabels");
       labels.Children.Clear();labels.ColumnDefinitions.Clear();
       for(int i=0;i<unlockedTier;i++)labels.ColumnDefinitions.Add(new ColumnDefinition());
       for(int i=0;i<=unlockedTier;i++){
          bool end=i==unlockedTier;
          var label=new TextBlock{Text=TalkNames[i]+(end?" · 默认":""),FontSize=end&&i==5?11:12,
             TextAlignment=TextAlignment.Center,Width=86,Margin=new Thickness(-43,0,-43,0),
             HorizontalAlignment=end?HorizontalAlignment.Right:HorizontalAlignment.Left,
             ToolTip="好感度达到 "+LoveLevels[i]+" 解锁"+(end?"，默认跟随最高档":"")};
          Grid.SetColumn(label,end?Math.Max(0,i-1):i);
          int index=i;
          label.Cursor=System.Windows.Input.Cursors.Hand;
          label.MouseLeftButtonDown+=delegate{if(slider.IsEnabled)slider.Value=index;};
          labels.Children.Add(label);
       }
       UpdateTalkLevel();
    }
    void UpdateTalkLevel(){
       var slider=Setting<Slider>("talkLevel");
       var labels=Setting<Grid>("levelLabels");
       int chosen=(int)slider.Value;
       bool enabled=Flag("TalkLove");
       slider.IsEnabled=enabled&&unlockedTier>0;
       labels.IsHitTestVisible=slider.IsEnabled;
       slider.Opacity=slider.IsEnabled?1:.5;
       labels.Opacity=enabled?1:.55;
       Setting<TextBlock>("levelTitle").Text=!enabled?"已关闭":unlockedTier==0?"好感 35 解锁下一档":
           (chosen==unlockedTier?"自动跟随最高档":"固定为"+TalkNames[chosen]);
       slider.ToolTip="实际好感 "+Math.Round(book.Love)+"，默认跟随已解锁的最高档";
       for(int i=0;i<labels.Children.Count;i++){
          var label=(TextBlock)labels.Children[i];
          label.Foreground=B(i==chosen?"6144AC":"726E89");
          label.FontWeight=i==chosen?FontWeights.SemiBold:FontWeights.Normal;
       }
       VoiceSample(false);
    }
    int Taste {get{return prefs.TalkSugar?Sweet:30;}}
    string Line(string key){
       var choices=script[key];
       return choices.Count==0?"":choices.Count==1?choices[0]:choices[voice.Next(choices.Count)];
    }
    bool Tease {get{return prefs.TalkTease && Relation>=4;}}
    int voiceCursor;
    void VoiceSample(bool next){
       string[] ids={"pet","tomato","candy","play","poke5","water","PM","wake","milk","PB","bread","chat"};
       string[] names={"摸头","扔番茄","棒棒糖","打歌","连续戳脸","大水","达成 PM","叫醒","牛奶","刷新纪录","面包","闲聊"};
       if(next)voiceCursor=(voiceCursor+1)%ids.Length;
       Setting<TextBlock>("voiceState").Text=names[voiceCursor]+"预览   ·   "+(Flag("TalkLove")?TalkNames[PreviewTier]:"好感影响已关")+"   ·   糖度 "+Sweet;
       string preview=SpeakFor(ids[voiceCursor],null,true);
       SetDialogue(Setting<TextBlock>("voiceSample"),preview==""?"（此条件已停用）":preview);
    }
    static string HeadVoiceKey(int relation,int tier,int roll,bool tease,bool combo){
       if(relation==0)return "pet."+tier;
       if(combo && tease && relation>=4 && roll<(relation==5?52:32))return "pet.5";
       if(relation>=2 && roll<15)return "pet.4";
       if(relation>=3 && tier==3 && !combo)return "pet.4";
       return "pet."+(relation>=3?"2":"1")+(tier-1);
    }
    static string HighSugarPmKey(int score,int notes){
       int extra=score-10000000;
       if(extra<=0)return null;
       if(extra==notes)return "PM.max";
       // Include exactly 99.5% (199/200) without floating point rounding.
       return extra*200L>=notes*199L?"PM.near":"PM.3";
    }
    string SpeakFor(string id,int? prior=null,bool preview=false,bool headCombo=false,int score=0,int notes=0){
       int s=(preview?Flag("TalkSugar"):prefs.TalkSugar)?(prior??Sweet):30;
       int l=preview?PreviewTier:Relation;
       int tier=s<20?1:s<60?2:3;
       int roll=voice.Next(100);
       bool tease=preview?Flag("TalkTease")&&l>=4:Tease;
       if(id=="pet")return Line(HeadVoiceKey(l,tier,roll,tease,headCombo));
       if(tease && script.ContainsKey(id+".5") && roll<(l==5?52:32))return Line(id+".5");
       if(id=="tomato" && l>0 && roll<82)
          return Line("tomato."+(s<60?"t":"h")+(l<3?1:l<5?2:3));
       if(l>=2 && roll<18+l*6 && script.ContainsKey(id+".4"))return Line(id+".4");
       if(id=="PM" && tier==3 && notes>0){
          var key=HighSugarPmKey(score,notes);
          return key==null?"":Line(key);
       }
       return Line(id+"."+tier);
    }
    string Persona(){
       if(!prefs.TalkPersona||!prefs.TalkSugar||Relation<4)return null;
       int s=Taste;
       return s==100&&Relation==5?"ultimate":s>=90?"hype":s<=10?"cold":s>=40&&s<=60?"kind":null;
    }
    int IdleSeconds(){
       if(!prefs.TalkSugar)return 900;
       int[] min={20,15,10,8,5,3},max={30,25,20,15,10,8};
       int i=Taste/20;return voice.Next(min[i]*60,max[i]*60+1);
    }
    string VoiceChat(){bool ultimate;return VoiceChat(out ultimate);}
    string VoiceChat(out bool ultimate){
       ultimate=false;
       string persona=Persona();
       if(persona!=null && voice.Next(100)<(persona=="ultimate"?55:30)){ultimate=persona=="ultimate";return Line(persona);}
       if(Relation>=2 && engine!=null && voice.Next(4)==0){
          var near=engine.Best.Values.Where(e=>e.Points>=9750000&&e.Points<9800000).OrderByDescending(e=>e.Points).FirstOrDefault();
          if(near!=null)return Line("best").Replace("{分差}",(9800000-near.Points).ToString());
       }
       if(Relation>0 && book.Nick!="" && voice.Next(5)==0)return Line("nick").Replace("{昵称}",book.Nick);
       if(Relation>0 && book.Favorite!="" && voice.Next(5)==0)return Line("fav").Replace("{喜欢的歌}",book.Favorite);
       switch(voice.Next(5)){
          case 0:return Line("bond."+Relation);
          case 1:return Line("mood."+(Taste/20));
          case 2:return SpeakFor("chat");
          default:return Chat();
       }
    }
    readonly Queue<string> followWords=new Queue<string>();
    void IdleChat(){
       Active();
       bool ultimate;var line=VoiceChat(out ultimate);
       bool chain=prefs.TalkChain&&Taste>=80&&!book.Quiet;
       if(chain && ultimate){
          Say(line);followWords.Enqueue(Line("ultimate2"));
       }else if(chain && voice.Next(100)<35){
          Say(Line("chain"));followWords.Enqueue(Line("chain2"));
          if(voice.Next(2)==0)followWords.Enqueue(Line("chain3"));
       }else Say(line);
       if(words!="")until=t+4;
    }
    void ContinueChat(){
       if(followWords.Count==0)return;
       if(book.Quiet||!prefs.TalkChain||sleep||menu.IsOpen||desk!=null||hub!=null||panel!=null||songDialog!=null||drag){
          followWords.Clear();return;
       }
       while(t>=until && followWords.Count>0){words=followWords.Dequeue();if(words!="")until=t+3.6;}
    }
    double nextWalkLine;
    void WalkLine(string id,bool automatic){
       if(!prefs.TalkWalk)return;
       if(automatic && (book.Quiet||t<nextWalkLine||t<until||sleep||desk!=null||hub!=null||songDialog!=null||panel!=null||voice.Next(100)>=35))return;
       Say(SpeakFor(id),true);nextWalkLine=t+45;
    }
    readonly Dictionary<string,double> eggAfter=new Dictionary<string,double>();
    bool fromFull,fromHigh;
    double napSugar=-1;
    bool Eggs {get{return prefs.TalkEggs && prefs.TalkSugar;}}
    string SugarEgg(double before,bool natural=false){
       int a=(int)Math.Round(before,MidpointRounding.AwayFromZero),b=Sweet;
       if(a>=80||b>=80)fromHigh=true;
       if(a==100||b==100)fromFull=true;
       if(a==b)return null;
       string key=null;
       if(b>a)key=b==100?"up100":a<80&&b>=80?"up80":a<60&&b>=60?"up60":null;
       else{
          if(b<=80 && fromFull){fromFull=false;if(natural)key="down80";}
          if(b<20 && fromHigh){fromHigh=false;key="down20";}
          if(b==0)key="zero";
       }
       if(!Eggs||key==null||natural&&(book.Quiet||sleep||t<until||menu.IsOpen||panel!=null||songDialog!=null||desk!=null||hub!=null))return null;
       double after;
       if(eggAfter.TryGetValue(key,out after)&&t<after)return null;
       eggAfter[key]=t+300;
       return Line(key);
    }
    string WakeLine(){
       bool rested=napSugar>=0&&napSugar-book.Sugar>30;
       napSugar=-1;
       return rested&&Eggs?Line("longnap"):SpeakFor("wake");
    }
    void TestInlineFaces(){
       var block=new TextBlock{FontSize=16};
       SetDialogue(block,"/咦古德/棒棒糖/问号脸/问号脸");
       Check(dialogueFaces.All(p=>faceNames[p.Value]==p.Key.Substring(1)) &&
          block.Inlines.OfType<InlineUIContainer>().Select(c=>((Image)c.Child).Source)
             .SequenceEqual(new[]{352,147,268,268}.Select(FaceImage)) &&
          block.Inlines.OfType<Run>().Single().Text=="古德","三种行内表情的名称、顺序与连续混排");
       SetDialogue(block,"/其他／咦/问号/棒棒");
       Check(block.Text=="/其他／咦/问号/棒棒"&&!block.Inlines.OfType<InlineUIContainer>().Any(),"非指定文本保持原样");
       var visual=new DrawingVisual();
       string[] samples={"给你吃/棒棒糖","/问号脸","/咦/棒棒糖/问号脸"};
       using(var ctx=visual.RenderOpen()){
          d=ctx;d.DrawRoundedRectangle(B("F4F1FB"),null,new Rect(0,0,780,324),18,18);
          for(int i=0;i<samples.Length;i++){
             T(10+i*260,10);Say(samples[i]);DrawPet();Pop();
             Check(faceLine.Bounds.Width<=197 && faceLine.Bounds.Height<=32,"表情气泡不溢出");
          }
          d=null;
       }
       var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(1560,648,192,192,PixelFormats.Pbgra32);
       bmp.Render(visual);SavePng(bmp,"inline.png");
       Say("");
    }
    void TestHeadCombo(){
       for(int l=0;l<=5;l++)for(int tier=1;tier<=3;tier++)for(int roll=0;roll<100;roll++){
          foreach(bool tease in new[]{true,false}){
             var plain=HeadVoiceKey(l,tier,roll,tease,false);
             Check(plain!="pet.5"&&plain!="pet.22"&&script.ContainsKey(plain),"非连点禁止连击台词");
             var combo=HeadVoiceKey(l,tier,roll,tease,true);
             bool special=tease&&l>=4&&roll<(l==5?52:32);
             Check((combo=="pet.5")==special && (combo=="pet.22")==(!special&&l>=3&&tier==3&&roll>=15),
                "连续点击保留原好感糖度与吐槽概率");
          }
       }
       double now=t,due=rewardAt;
       book.Love=500;book.Sugar=100;rewardAt=t+20;
       React(Mood.Idle,0);
       for(int i=0;i<5;i++){Tap(120,95);Check(words==Line("pet.4"),"反复划过和手账摸头不算点击");}
       Tap(120,95,true);Check(words==Line("pet.4"),"首次点击不连击");
       t+=1.599;Tap(120,95,true);
       Check(words==Line("pet.5")||words==Line("pet.22"),"第二次点击可进入连击分支");
       t+=TapInterval;Tap(120,95,true);Check(words==Line("pet.4"),"到达间隔边界不连击");
       Tap(120,95);Tap(120,95,true);Check(words==Line("pet.4"),"划过中断连点");
       Tap(100,170,true);Tap(120,95,true);Check(words==Line("pet.4"),"戳脸中断连点");
       sleep=true;Tap(120,95,true);Tap(120,95,true);Check(words==Line("pet.4"),"唤醒点击不计入连击");
       rewardAt=due;t=now;React(Mood.Idle,0);
    }
    void TestPmLines(){
       book.Love=0;book.Sugar=60;
       int[] extra={1000,999,996,995,994,1,0};
       string[] messages={"埋偷值都给看/问号脸","没理论也发？/咦","没理论也发？/咦",
          "没理论也发？/咦","没0ls也发？/咦","没0ls也发？/咦",""};
       for(int i=0;i<extra.Length;i++){
          ReactMusic("PM",10000000+extra[i],1000);
          Check(response=="PM"&&words==messages[i],"高糖 PM 分数边界 "+extra[i]);
       }
       Check(HighSugarPmKey(10000920,925)=="PM.3"&&HighSugarPmKey(10000921,925)=="PM.near","非整数阈值");
       book.Sugar=59;Check(SpeakFor("PM",score:10001000,notes:1000)==Line("PM.2"),"中糖 PM 保持原样");
       book.Sugar=0;Check(SpeakFor("PM",score:10001000,notes:1000)==Line("PM.1"),"低糖 PM 保持原样");
       book.Sugar=100;book.Love=500;
       prefs.TalkSugar=false;prefs.TalkLove=false;
       Check(SpeakFor("PM",score:10001000,notes:1000)==Line("PM.2"),"关闭糖度影响");
       prefs.TalkSugar=prefs.TalkLove=true;
       response="";musicEnd=0;React(Mood.Idle,0);
    }
    void TestVoices(){
       var oldBook=book;var old=prefs;
       book=new Diary();prefs=new DesktopPrefs();
       TestHeadCombo();book=new Diary();
       TestPmLines();book=new Diary();
       var copy=script.Copy();
       Check(copy.Count==247&&copy.Total==250,"默认条件和台词数量");
       Check(copy["chat.3"].SequenceEqual(new[]{"古德一点也不糖！","国四饼二","夸特没人，快来"}) &&
          copy["chat.5"].SequenceEqual(new[]{"你是不是又在摸鱼？","醒了就推制霸，别过少爷生活"}),"新增闲聊保留原句");
       const string mixed="一串番茄！/咦/棒棒糖/问号脸";
       copy["red3"].Add(mixed);
       copy["G054"].Add("真的要打？");
       copy["G015"].Add("新年好！");
       copy["pet.1"].Clear();copy["G005"].Clear();
       using(var f=new MemoryStream(VoiceBook(copy))){
          var roundTrip=ReadScript(f,defaultsTalk);
          Check(copy.All(p=>roundTrip[p.Key].SequenceEqual(p.Value)),"两页台词增删往返");
       }
       InstallScript(copy);InitVoices();
       Check(Line("G005")==""&&Line("pet.1")==""&&script["red3"].Count==2,"重启保留停用和多句");
       foreach(string key in new[]{"red3","G054","G015","chat.3","chat.5"}){
          var picked=new HashSet<string>();
          for(int i=0;i<100;i++)picked.Add(Line(key));
          Check(picked.SetEquals(copy[key]),"同条件随机选择 "+key);
       }
       copy["red3"].RemoveAt(0);
       InstallScript(copy);InitVoices();
       Check(Line("red3")==mixed&&File.Exists(ScriptPath+".bak"),"删除单句和自动备份");
       var invalid=script.Copy();invalid["nick"][0]="{错误昵称}";
       bool rejected=false;
       try{InstallScript(invalid);}catch(InvalidDataException){rejected=true;}
       Check(rejected&&Line("red3")==mixed,"无效导入不覆盖原台词");
       TestInlineFaces();
       File.Delete(ScriptPath);File.Delete(ScriptPath+".bak");InitVoices();
       foreach(int l in new[]{0,35,65,90,200,500})
       foreach(int s in new[]{0,20,40,60,80,100}){
          book.Love=l;book.Sugar=s;
          foreach(var id in script.Keys.Where(k=>k.EndsWith(".1") && k!="bond.1" && k!="mood.1"))
             Check(SpeakFor(id.Substring(0,id.Length-2)).Length>0,"台词分档");
          Check(IdleSeconds()>=180&&IdleSeconds()<=1800,"主动间隔");
       }
       Check(Persona()=="ultimate","完全体");
       prefs.TalkTease=false;for(int i=0;i<100;i++)Check(SpeakFor("PM")!=Line("PM.5"),"关闭吐槽");
       prefs.TalkSugar=false;Check(Persona()==null&&Taste==30&&IdleSeconds()==900,"关闭糖度对话");
       prefs.TalkSugar=true;book.Sugar=100;
       Check(SugarEgg(96)==Line("up100")&&SugarEgg(99)==null,"阈值保护");
       book.Sugar=0;Check(SugarEgg(2)==Line("zero"),"降至零");
       napSugar=42;Check(WakeLine()==Line("longnap"),"长睡眠");
       followWords.Enqueue("测试");book.Quiet=true;ContinueChat();Check(followWords.Count==0,"安静模式");
       fromFull=fromHigh=false;eggAfter.Clear();prefs=old;book=oldBook;
    }
}
