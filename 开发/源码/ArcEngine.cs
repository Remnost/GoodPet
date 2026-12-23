using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Xml.Serialization;
using System.Reflection;
using System.Text;

public class ArcPlay {
   public string Key,Time,Mark;
   public int Score;
   public bool Bonus;
}
public class ArcFix { public string Key;public decimal Value; }
public class ChartTag {public string Key,Value;}
public class ArcLog {
   public List<ChartTag> SVTags=new List<ChartTag>();
   public List<ChartTag> SideTags=new List<ChartTag>();
   public List<string> Additions=new List<string>();
   public List<ArcPlay> Plays=new List<ArcPlay>();
   public List<ArcFix> Fixes=new List<ArcFix>();
   public List<string> Wins=new List<string>();
   public string Date="",TaskKey="",LastKey="",Theme="跟随曲目";
   public string[] SortOrders;
   public bool Frame=true;
   public int Goal;
   public decimal Official=-1;
   public ArcLog CopyForImport(){
      var draft=(ArcLog)MemberwiseClone();
      draft.Additions=new List<string>(Additions);
      draft.SVTags=new List<ChartTag>(SVTags);
      draft.Fixes=new List<ArcFix>(Fixes);
      return draft;
   }
   public static ArcLog Read(string file){
      using(var s=File.OpenRead(file))return (ArcLog)new XmlSerializer(typeof(ArcLog)).Deserialize(s);
   }
   public void Write(string file){
      Directory.CreateDirectory(Path.GetDirectoryName(file));
      using(var s=File.Create(file+".tmp"))new XmlSerializer(typeof(ArcLog)).Serialize(s,this);
      if(File.Exists(file))File.Replace(file+".tmp",file,file+".bak");else File.Move(file+".tmp",file);
   }
}
class Chart {
   public const decimal Cut=11.4m;
   public static readonly string[] Sides={"光侧","暗侧","消色侧","殸侧","灾厄侧","侧别待定"};
   public string SV="",BaseSV="",SourceSide;
   public bool CanTag {get{return Diff=="FTR"||Diff=="ETR"||Diff=="BYD"||Diff=="INS";}}
   public string Group {get{return CC>=Cut?"大歌":"小歌";}}
   public string SongKey {get{return Name+"|"+Artist;}}
   public string SideText {get{return Sides[Side=="-1"?5:int.Parse(Side)];}}
   public string Speed {get{return !CanTag?"不适用":SV==""?"SV 待确认":SV+" SV";}}
   public string Tags {get{return SideText+" · "+Group+(CanTag?" · "+Speed:"");}}
   public string Name,Artist,Diff,Level,Pack,Side,Search,Key;
   public int Notes;
   public decimal CC,Base;
   public string Label {get{return Diff+" "+Level;}}
   public string Title {get{return Name+"  ·  "+Label;}}
   public Chart(string line){
      var s=line.Split('\t');Name=s[0];Artist=s[1];Diff=s[2];Level=s[3];CC=Base=decimal.Parse(s[4],CultureInfo.InvariantCulture);
      Notes=int.Parse(s[5]);Pack=s[6];Side=s[7];Key=Name+"|"+Artist+"|"+Diff;
      SourceSide=Side;
      if(CanTag&&s.Length>9)SV=BaseSV=s[9];
      Search=(Name+" "+Artist+" "+Diff+" "+Pack+" "+s[8]).ToLowerInvariant();
   }
}
class Entry {
   public Chart C;
   public int Points,Target;
   public bool Bonus;
   public decimal Rating,Gain;
   public ArcPlay Log;
   public string Detail,Number,Value,Rank,Hint;
   public string Song {get{return C.Name;}}
   public string Info {get{return Detail;}}
   public string Order {get{return Rank;}}
   public string Type {get{return C.Label;}}
   public string Constant {get{return C.CC.ToString("0.0",CultureInfo.InvariantCulture);}}
   public string ScoreText {get{return Number;}}
   public string Potential {get{return Value;}}
   public string Color {get{switch(C.Diff){
      case "PST":return "#277993";case "PRS":return "#39826B";case "BYD":return "#BD4768";case "ETR":return "#9D5B20";case "INS":return "#884057";default:return "#7552AD";}}}
}
class ArcEngine {
   public Dictionary<string,Chart> Charts=new Dictionary<string,Chart>();
   public Dictionary<string,Entry> Best=new Dictionary<string,Entry>();
   public List<Entry> Top;
   public ArcLog Data;
   public decimal Ptt,B30;
   public int Steps {get{return Data.Plays.Count+Data.Wins.Count*3;}}
   public static string Resource(string name){
      using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name),Encoding.UTF8))return reader.ReadToEnd();
   }
   public ArcEngine(ArcLog log){
      Data=log;
      foreach(var line in Resource("charts.tsv").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
         var c=new Chart(line);Charts.Add(c.Key,c);
      }
      foreach(string line in Data.Additions){
         var c=new Chart(line);if(!Charts.ContainsKey(c.Key))Charts.Add(c.Key,c);
      }
      foreach(var f in Data.Fixes)if(Charts.ContainsKey(f.Key))Charts[f.Key].CC=f.Value;
      foreach(var f in Data.SVTags)if(Charts.ContainsKey(f.Key)&&Charts[f.Key].CanTag)Charts[f.Key].SV=f.Value;
      foreach(var f in Data.SideTags)foreach(var c in Charts.Values.Where(v=>v.SongKey==f.Key))c.Side=f.Value;
      Rebuild();
   }
   public static decimal Rate(decimal cc,int s,bool bonus){
      decimal diff=s>=10000000?2m:s>=9800000?1m+(s-9800000)/200000m:(s-9500000)/300000m;
      return Math.Max(0m,cc+diff)+(bonus?.2m:0m);
   }
   public static string F(decimal d){return (Math.Floor(d*1000+.0000000001m)/1000m).ToString("0.000",CultureInfo.InvariantCulture);}
   public static string N(int v){return v.ToString("N0",CultureInfo.InvariantCulture);}
   public static string Grade(int s){return s>=10000000?"EX+":s>=9900000?"EX+":s>=9800000?"EX":s>=9500000?"AA":s>=9200000?"A":s>=8900000?"B":s>=8600000?"C":"D";}
   public static decimal Weighted(IEnumerable<decimal> values){
      var best=values.OrderByDescending(x=>x).Take(50).ToList();return (best.Sum()+best.Take(10).Sum())/60;
   }
   public void Rebuild(){
      Best.Clear();
      foreach(var p in Data.Plays){
         if(!Charts.ContainsKey(p.Key))continue;
         Entry e;
         if(!Best.TryGetValue(p.Key,out e))Best[p.Key]=e=new Entry{C=Charts[p.Key]};
         if(p.Score>=e.Points){e.Points=p.Score;e.Log=p;}
         e.Bonus|=p.Bonus;
      }
      foreach(var e in Best.Values)e.Rating=Rate(e.C.CC,e.Points,e.Bonus);
      Top=Best.Values.OrderByDescending(e=>e.Rating).ThenByDescending(e=>e.Points).ThenBy(e=>e.C.Key).ToList();
      Ptt=Weighted(Top.Select(e=>e.Rating));B30=Top.Take(30).Sum(e=>e.Rating)/30;
   }
   public decimal Delta(Chart c,decimal cc,int pts,bool bonus){
      Entry old;Best.TryGetValue(c.Key,out old);
      var value=Rate(cc,Math.Max(pts,old==null?0:old.Points),bonus||old!=null&&old.Bonus);
      return Weighted(Top.Take(51).Where(x=>x.C!=c).Select(x=>x.Rating).Concat(new[]{value}))-Ptt;
   }
   public string Day {get{return Diary.Key(DateTime.Today);}}
   public static int Seed(string str){
      int n=19;foreach(char ch in str)n=unchecked(n*31+ch);return n&0x7fffffff;
   }
   public string Fortune(){
      string[] hints={"手感正热，先拿一首 EX！","今天适合读谱，留意交叉手。","先稳住左手，再追一次新纪录。","节奏很稳，试试收掉那一个 FAR。","放松手腕，跟着鼓点走。","今天适合复习老歌，看看能否全连。","从慢歌热身，给红蓝蛇留点余力。"};
      return hints[Seed(Day)%hints.Length];
   }
   public int GoalFor(Chart c){
      Entry b;
      if(!Best.TryGetValue(c.Key,out b))return 9500000;
      if(b.Points>=10000000)return 10000000;
      int step=b.Points<9800000?50000:b.Points<9950000?20000:5000;
      return Math.Min(10000000,((b.Points/step)+1)*step);
   }
   public List<Entry> Recommend(IEnumerable<Chart> pool){
      var items=new List<Entry>();
      var candidates=pool.ToList();
      decimal center=Top.Count==0?9.0m:Top.Take(12).Average(b=>b.C.CC);
      if(candidates.Count>0)center=Math.Max(candidates.Min(c=>c.CC),Math.Min(center,candidates.Max(c=>c.CC)));
      foreach(Chart c in candidates){
         Entry b;Best.TryGetValue(c.Key,out b);
         if(b!=null&&b.Points>=10000000&&b.Bonus)continue;
         int pts=b==null?0:b.Points;
         int target=b==null?(c.CC<=center-.3m?9800000:9500000):GoalFor(c);
         if(b==null&&Math.Abs(c.CC-center)>1.1m)continue;
         decimal gain=Delta(c,c.CC,target,true);
         if(gain<.00000001m)continue;
         var rec=new Entry{C=c,Points=pts,Target=target,Gain=gain,Rating=Rate(c.CC,target,true)};
         rec.Detail=pts==0?"未录入 · 试试 "+Grade(target):"个人最佳 "+N(pts)+"   ·   再提 "+N(Math.Max(0,target-pts));
         rec.Hint=pts==0?"按所选范围和已有成绩推荐，需普通通关。":"按普通通关估算，尝试提高这张谱面的成绩。";
         items.Add(rec);
      }
      return items.OrderByDescending(i=>i.Points>0).ThenByDescending(i=>i.Points>0?i.Gain/(1+(i.Target-i.Points)/20000m):i.Gain/(1+Math.Abs(center-i.C.CC)*4))
         .ThenBy(i=>Seed(Day+i.C.Key)).Take(30).ToList();
   }
   public void SetTask(Chart c){
      Data.Date=Day;Data.TaskKey=c.Key;Data.Goal=GoalFor(c);
   }
   public bool Record(Chart c,int score,string mark,bool bonus){
      Data.Plays.Add(new ArcPlay{Key=c.Key,Time=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture),Score=score,Mark=mark,Bonus=bonus});
      Data.LastKey=c.Key;
      bool won=Data.Date==Day&&Data.TaskKey==c.Key&&score>=Data.Goal&&!Data.Wins.Contains(Day);
      if(won)Data.Wins.Add(Day);
      Rebuild();return won;
   }
}
