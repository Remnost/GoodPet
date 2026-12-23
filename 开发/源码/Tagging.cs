using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Reflection;
using Microsoft.Win32;

partial class Good {
   static string[] svList={"SV 待确认","有 SV","无 SV"};
   void SetupTags(){
      Combo("bySide").ItemsSource=new[]{"全部侧别"}.Concat(Chart.Sides).ToArray();
      Combo("bySize").ItemsSource=new[]{"大歌 / 小歌","大歌","小歌"};
      Combo("bySV").ItemsSource=new[]{"全部 SV","有 SV","无 SV","SV 待确认"};
      Combo("editSide").ItemsSource=Chart.Sides;
      foreach(string id in new[]{"bySide","bySize","bySV"}){
         Combo(id).SelectedIndex=0;
         Combo(id).SelectionChanged+=delegate{if(!mute)RenderRows(true);};
      }
      Wire("resetTags",delegate{
         mute=true;Box("query").Clear();Combo("diff").SelectedIndex=Combo("level").SelectedIndex=0;ResetTags();mute=false;RenderRows(false);
      });
      Wire("svOut",ExportCharts);Wire("svIn",ImportCharts);
      Combo("editSV").SelectionChanged+=delegate{
         int i=Combo("editSV").SelectedIndex;
         if(mute||i<0||!chosen.CanTag)return;
         var c=chosen;string v=i==0?"":i==1?"有":"无";
         if(c.SV==v)return;
         SetSV(c,v);UpdateLabels(c.Title+"    ·    "+c.Speed);
      };
      Combo("editSide").SelectionChanged+=delegate{
         int i=Combo("editSide").SelectedIndex;
         if(mute||i<0)return;
         var c=chosen;
         string side=i==5?"-1":i.ToString();
         if(c.Side==side)return;
         log.SideTags.RemoveAll(tag=>tag.Key==c.SongKey);
         log.SideTags.Add(new ChartTag{Key=c.SongKey,Value=side});
         foreach(var song in engine.Charts.Values.Where(k=>k.SongKey==c.SongKey))song.Side=side;
         UpdateLabels(c.Name+" 的各难度已更新为"+c.SideText+"。");
      };
   }
   void UpdateLabels(string text){
      var c=chosen;var pts=Box("score").Text;var cc=Box("cc").Text;int mode=Combo("clear").SelectedIndex;
      if(tab!=5)RenderRows(false);
      if(c==chosen){ShowTags();Palette();Box("cc").Text=cc;Box("score").Text=pts;Combo("clear").SelectedIndex=mode;}
      if(StoreArc())Tip(text);
   }
   void ResetTags(){foreach(string s in new[]{"bySide","bySize","bySV"})Combo(s).SelectedIndex=0;}
   void ShowTags(){
      bool old=mute;mute=true;
      Txt("sizeTag").Text=chosen.Group;
      Combo("editSide").SelectedItem=chosen.SideText;
      Combo("editSV").ItemsSource=chosen.CanTag?svList:new[]{"不适用"};
      Combo("editSV").SelectedItem=chosen.Speed;Combo("editSV").IsEnabled=chosen.CanTag;
      mute=old;
   }
   void SetSV(Chart c,string value){
      if(!c.CanTag)throw new InvalidDataException("仅支持 FTR、ETR、BYD、INS。");
      log.SVTags.RemoveAll(k=>k.Key==c.Key);
      if(c.BaseSV!=value)log.SVTags.Add(new ChartTag{Key=c.Key,Value=value});
      c.SV=value;
   }
   static readonly XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
   static XDocument XmlPart(ZipArchive z,string file){
      var piece=z.GetEntry(file);
      if(piece==null||piece.Length>16000000)throw new InvalidDataException("找不到谱面表，或表格过大。");
      using(var input=piece.Open())
      using(var reader=XmlReader.Create(input,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16000000}))
         return XDocument.Load(reader);
   }
   static void StorePart(ZipArchive z,string file,XDocument doc){
      z.GetEntry(file).Delete();
      using(var stream=z.CreateEntry(file).Open())doc.Save(stream,SaveOptions.DisableFormatting);
   }
   static string Rich(XElement node){return string.Concat(node.Descendants(ns+"t").Select(k=>k.Value));}
   static string[] Fields(XElement row,string[] shared){
      var fields=new string[11];
      foreach(var cell in row.Elements(ns+"c")){
         var id=(string)cell.Attribute("r");if(string.IsNullOrEmpty(id)||id.Length<2||!char.IsDigit(id[1]))continue;
         int col=id[0]-'A';if(col<0||col>=fields.Length)continue;
         string kind=(string)cell.Attribute("t");
         var val=(string)cell.Element(ns+"v")??"";
         if(kind=="inlineStr")val=Rich(cell);
         if(kind=="s")val=shared[int.Parse(val)];
         fields[col]=val;
      }
      return fields;
   }
   static void PutCell(XElement row,int index,string value,bool number){
      var cell=row.Elements(ns+"c").ElementAt(index);
      cell.SetAttributeValue("t",number?"n":"inlineStr");
      cell.RemoveNodes();
      cell.Add(number?new XElement(ns+"v",value):new XElement(ns+"is",new XElement(ns+"t",value)));
   }
   byte[] NewChartBook(){
      using(var buffer=new MemoryStream()){
         using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("Charts.xlsx"))src.CopyTo(buffer);
         buffer.Position=0;
         using(var zip=new ZipArchive(buffer,ZipArchiveMode.Update,true)){
            const string path="xl/worksheets/sheet1.xml",table="xl/tables/table1.xml";
            var sheet=XmlPart(zip,path);var data=sheet.Descendants(ns+"sheetData").Single();
            var original=data.Elements(ns+"row").Skip(5).ToList();
            var rows=original.Select(r=>new{Line=r,Vals=Fields(r,new string[0])}).ToDictionary(x=>x.Vals[0]+"|"+x.Vals[6]+"|"+x.Vals[1]);
            foreach(var r in original)r.Remove();
            int last=5,pending=0;
            foreach(var c in engine.Charts.Values.OrderByDescending(v=>v.CC).ThenBy(v=>v.Name,StringComparer.OrdinalIgnoreCase)){
               last++;
               var o=rows.ContainsKey(c.Key)?rows[c.Key]:null;
               var row=new XElement(o==null?original.Last():o.Line);
               if(o==null)row.SetAttributeValue("ht","65");
               row.SetAttributeValue("r",last);
               int col=0;
               foreach(var cell in row.Elements(ns+"c"))cell.SetAttributeValue("r",((char)('A'+col++)).ToString()+last);
               string[] vals={c.Name,c.Diff,CC(c.CC),c.Group,c.SideText,!c.CanTag?"不适用":c.SV==""?"待确认":c.SV,c.Artist,c.Pack==""?"—":c.Pack,c.Level,c.Notes.ToString(CultureInfo.InvariantCulture),o==null||c.SV!=c.BaseSV?"":o.Vals[10]};
               for(int i=0;i<vals.Length;i++)PutCell(row,i,vals[i],i==2||i==9);
               row.Elements(ns+"c").ElementAt(3).SetAttributeValue("s",original[c.Group=="大歌"?0:original.Count-1].Elements(ns+"c").ElementAt(3).Attribute("s").Value);
               if(c.CanTag&&c.SV=="")pending++;data.Add(row);
            }
            var total=sheet.Descendants(ns+"c").First(cell=>(string)cell.Attribute("r")=="G1");
            total.Element(ns+"f").Value="COUNTIF(F6:F"+last+",\"待确认\")";
            total.Element(ns+"v").Value=pending.ToString();
            sheet.Descendants(ns+"dataValidation").First().SetAttributeValue("sqref","F6:F"+last);
            var dimension=sheet.Descendants(ns+"dimension").FirstOrDefault();if(dimension!=null)dimension.SetAttributeValue("ref","A1:K"+last);
            var tableXml=XmlPart(zip,table);tableXml.Root.SetAttributeValue("ref","A5:K"+last);
            tableXml.Root.Element(ns+"autoFilter").SetAttributeValue("ref","A5:K"+last);
            StorePart(zip,path,sheet);StorePart(zip,table,tableXml);
         }
         return buffer.ToArray();
      }
   }
   class ImportPlan {
      public ArcLog Draft;
      public int Count,Pending,Added,Constants,Tags;
      public bool Legacy;
      public List<string> Examples=new List<string>();
      public int Changes {get{return Added+Constants+Tags;}}
      public void Note(string msg){if(Examples.Count<5)Examples.Add(msg);}
   }
   ImportPlan ReadCharts(Stream source){
      using(var z=new ZipArchive(source,ZipArchiveMode.Read)){
         var strings=z.GetEntry("xl/sharedStrings.xml")==null?new string[0]:XmlPart(z,"xl/sharedStrings.xml").Descendants(ns+"si").Select(Rich).ToArray();
         return ParseRows(XmlPart(z,"xl/worksheets/sheet1.xml").Descendants(ns+"row"),strings);
      }
   }
   ImportPlan ParseRows(IEnumerable<XElement> rows,string[] shared){
      var plan=new ImportPlan{Draft=log.CopyForImport()};
      var lookup=engine.Charts.Values.ToDictionary(c=>c.Key,StringComparer.OrdinalIgnoreCase);
      var sides=engine.Charts.Values.GroupBy(c=>c.SongKey).ToDictionary(g=>g.Key,g=>g.First().Side);
      var additions=new List<Chart>();
      var newSides=new Dictionary<string,string>();
      var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      bool header=false;
      foreach(var row in rows){
         var f=Fields(row,shared).Select(v=>(v??"").Trim()).ToArray();
         if(!header){
            if(f[0]!="曲名"||f[1]!="难度"||f[2]!="定数"||f[5]!="SV"||f[6]!="曲师")continue;
            plan.Legacy=f[8]=="预填依据（谱面攻略）"&&f[9]=="";
            if(!plan.Legacy&&(f[8]!="等级"||f[9]!="物量"||f[4]!="侧别"||f[7]!="曲包"))
               throw new InvalidDataException("表头不完整，请保留导出时的列名与顺序。");
            header=true;continue;
         }
         if(f.All(string.IsNullOrEmpty))continue;
         string reason="第 "+(string)row.Attribute("r")+" 行：";
         string name=f[0],artist=f[6],diff=f[1].ToUpperInvariant(),pack=f[7];
         if(name==""||artist==""||!((string[])Combo("diff").ItemsSource).Skip(1).Contains(diff))
            throw new InvalidDataException(reason+"请检查曲名、曲师和难度。");
         string key=name+"|"+artist+"|"+diff;
         if(!seen.Add(key))throw new InvalidDataException(reason+"重复谱面 "+name+" "+diff+"。");
         Chart c;bool added=!lookup.TryGetValue(key,out c);
         if(plan.Legacy&&added)throw new InvalidDataException(reason+"旧表只能更新已有谱面的 SV，请用新版表格新增谱面。");
         decimal cc=0;
         bool editCC=!plan.Legacy&&f[2]!="";
         if((added||editCC)&&!ReadCC(f[2],out cc))throw new InvalidDataException(reason+"定数须为 1.0 至 13.0，最多一位小数。");
         if(added){
            int notes;
            if(name.Length>120||artist.Length>100||pack.Length>150||(name+artist+pack).IndexOfAny(new[]{'\r','\t','\n'})!=-1)
               throw new InvalidDataException(reason+"曲名、曲师或曲包过长或含有换行、制表符。");
            if(!((string[])Combo("level").ItemsSource).Skip(1).Contains(f[8])||!int.TryParse(f[9],out notes)||notes<1||notes>9999)
               throw new InvalidDataException(reason+"新增谱面请填入游戏等级和 1 至 9999 的整数物量。");
            int side=Array.IndexOf(Chart.Sides,f[4]);
            if(side<0&&f[4]!="")throw new InvalidDataException(reason+"侧别无法识别，可留空。");
            string song=name+"|"+artist,sideCode;
            if(!sides.TryGetValue(song,out sideCode)){
               sideCode="-1";
               if(side>=0&&side<5){
                  if(newSides.ContainsKey(song)&&newSides[song]!=side.ToString())
                     throw new InvalidDataException(reason+"同一首新曲的各难度请填写相同侧别。");
                  newSides[song]=side.ToString();
               }
            }
            string raw=string.Join("\t",new[]{name,artist,diff,f[8],CC(cc),notes.ToString(),pack==""||pack=="—"?"本地补充":pack,sideCode,""});
            c=new Chart(raw);additions.Add(c);
            plan.Added++;plan.Note("新增  "+c.Title+"   "+CC(cc));
         }else if(editCC&&c.CC!=cc){
            plan.Draft.Fixes.RemoveAll(k=>k.Key==c.Key);
            if(cc!=c.Base)plan.Draft.Fixes.Add(new ArcFix{Key=c.Key,Value=cc});
            plan.Constants++;plan.Note(c.Title+"   "+CC(c.CC)+" → "+CC(cc));
         }
         plan.Count++;
         string sv=f[5].ToUpperInvariant().Replace(" ","").Replace("SV","");
         if(!c.CanTag){
            if(sv!=""&&sv!="不适用"&&sv!="待确认")throw new InvalidDataException(reason+"PST 和 PRS 不参与 SV 分类。");
            continue;
         }
         if(sv==""||sv=="待确认"){plan.Pending++;continue;}
         if(sv!="有"&&sv!="无")throw new InvalidDataException(reason+"SV 请填有、无或待确认。");
         if(sv!=c.SV){
            plan.Draft.SVTags.RemoveAll(k=>k.Key==c.Key);
            if(c.BaseSV!=sv)plan.Draft.SVTags.Add(new ChartTag{Key=c.Key,Value=sv});
            plan.Tags++;plan.Note(c.Title+"   "+c.Speed+" → "+sv+" SV");
         }
      }
      if(!header||plan.Count==0)throw new InvalidDataException("请使用「导出谱面」生成的文件，保留首个工作表和表头。");
      foreach(var item in additions){
         string side;
         if(!newSides.TryGetValue(item.SongKey,out side))side=item.Side;
         plan.Draft.Additions.Add(string.Join("\t",new[]{item.Name,item.Artist,item.Diff,item.Level,CC(item.CC),
            item.Notes.ToString(CultureInfo.InvariantCulture),item.Pack,side,""}));
      }
      return plan;
   }
   void ExportCharts(){
      var dialog=new SaveFileDialog{Title="导出全部谱面",FileName="古德-谱面-"+engine.Day+".xlsx",Filter="Excel 工作簿|*.xlsx"};
      if(dialog.ShowDialog(hub)!=true)return;
      try{
         File.WriteAllBytes(dialog.FileName,NewChartBook());
         Tip("已导出 "+engine.Charts.Count+" 张谱面。可修改 C 列定数、F 列 SV，或在末尾新增谱面。");
      }catch(Exception ex){Tip("导出失败  "+ex.Message);}
   }
   void ApplyCharts(ImportPlan plan){
      if(arcBad)throw new IOException("本地存档异常，未写入。");
      var next=new ArcEngine(plan.Draft);
      string key=chosen.Key,score=Box("score").Text;int mark=Combo("clear").SelectedIndex;
      plan.Draft.Write(arcFile);
      engine=next;chosen=next.Charts[key];Stats();RenderRows(false);
      if(chosen.Key==key){
         Box("cc").Text=CC(chosen.CC);Box("score").Text=score;Combo("clear").SelectedIndex=mark;
         ShowTags();Calc();
      }
      Tip("已新增 "+plan.Added+" 张谱面，修改 "+plan.Constants+" 个定数、"+plan.Tags+" 个 SV 标注。");
   }
   void ImportCharts(){
      var dialog=new OpenFileDialog{Title="导入谱面或旧版 SV 表",Filter="Excel 工作簿|*.xlsx"};
      if(dialog.ShowDialog(hub)!=true)return;
      try{
         ImportPlan plan;
         using(var s=File.Open(dialog.FileName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))plan=ReadCharts(s);
         if(plan.Changes==0){Tip("读取 "+plan.Count+" 张谱面，无需更新。"+(plan.Legacy?"旧版表格只读取 SV。":""));return;}
         string msg=(plan.Legacy?"旧版表格只读取 SV。\n":"")+"新增 "+plan.Added+" 张谱面，修改 "+plan.Constants+" 个定数，更新 "+plan.Tags+" 个 SV 标注。\n\n"+
            string.Join("\n",plan.Examples)+(plan.Changes>plan.Examples.Count?"\n…":"")+
            "\n\n空白与待确认保留原标注。不会删除谱面或成绩，排名将按新定数重算。确认导入吗？";
         if(MessageBox.Show(hub,msg,"导入谱面",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
         ApplyCharts(plan);
      }catch(Exception ex){MessageBox.Show(hub,ex.Message,"导入谱面失败",MessageBoxButton.OK,MessageBoxImage.Warning);}
   }
   void TestLabels(){
      var rain=engine.Charts.Values.First(c=>c.Name=="Lament Rain"&&c.Diff=="BYD");
      var ftr=engine.Charts.Values.First(c=>c.Name==rain.Name&&c.Diff=="FTR");
      Check(rain.CC==11.4m&&rain.Group=="大歌"&&ftr.Group=="小歌","分界线");
      Check(engine.Charts.Values.All(c=>c.Side!="-1"),"补全侧别");
      Check(engine.Charts.Values.Count(c=>c.CanTag)==744,"谱面数");
      Combo("bySV").SelectedItem="有 SV";
      Check(visible.Count==202&&visible.All(e=>e.C.CanTag&&e.C.SV=="有"),"筛选有SV");
      Combo("diff").SelectedItem="INS";
      Check(visible.Count==4&&visible.All(e=>e.C.Diff=="INS")&&Combo("editSV").IsEnabled,"INS 有 SV");
      Rows.SelectedItem=visible.First(e=>e.C.Name=="DREAD AREA");
      SnapshotArc("ins");AB("resetTags").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      Combo("bySV").SelectedItem="无 SV";Check(visible.Count==542,"筛选无SV");
      Combo("bySV").SelectedItem="SV 待确认";Check(visible.Count==0,"所有标注完成");
      Combo("bySize").SelectedIndex=1;Combo("bySide").SelectedItem="殸侧";Combo("bySV").SelectedItem="有 SV";
      Check(visible.Count==2&&visible.Any(e=>e.C==rain)&&visible.Any(e=>e.C.Name=="Designant."),"联合筛选");
      SnapshotArc("tags");AB("resetTags").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      Box("query").Text="Lament Rain";Combo("diff").SelectedItem="BYD";
      Box("score").Text="9750000";Combo("editSV").SelectedIndex=2;
      Check(chosen==rain&&rain.SV=="无"&&ftr.SV=="有"&&Box("score").Text=="9750000","难度独立");
      Check(new ArcEngine(ArcLog.Read(arcFile)).Charts[rain.Key].SV=="无","重启标签");
      Box("cc").Text="11.3";FixConstant();Check(rain.Group=="小歌","定数更新标签");
      Box("cc").Text="11.4";FixConstant();Check(rain.Group=="大歌","定数还原");
      Combo("editSide").SelectedIndex=1;Check(ftr.SideText=="暗侧","侧别共享");
      Combo("editSide").SelectedIndex=3;SetSV(rain,"有");ShowTags();
      byte[] bytes=NewChartBook();File.WriteAllBytes("roundtrip.xlsx",bytes);
      var same=ReadCharts(new MemoryStream(bytes));
      Check(same.Count==1862&&same.Changes==0&&same.Pending==0,"曲库完整导出与回读");
      TestChartImport(bytes,rain);
      AB("resetTags").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   }
   void TestChartImport(byte[] bytes,Chart rain){
      var original=engine;var originalFile=arcFile;
      arcFile=Path.Combine(Path.GetDirectoryName(originalFile),"import-test.xml");
      engine=new ArcEngine(new ArcLog());engine.SetTask(engine.Charts[rain.Key]);Go(engine.Charts[rain.Key]);engine.Record(chosen,9800000,"TC",true);
      using(var buf=new MemoryStream()){
         buf.Write(bytes,0,bytes.Length);buf.Position=0;
         using(var z=new ZipArchive(buf,ZipArchiveMode.Update,true)){
            string file="xl/worksheets/sheet1.xml";var doc=XmlPart(z,file);
            var data=doc.Descendants(ns+"sheetData").Single();
            var rows=data.Elements(ns+"row").ToList();
            var row=rows.Skip(5).First(r=>Rich(r.Elements(ns+"c").First())=="Lament Rain"&&Rich(r.Elements(ns+"c").ElementAt(1))=="BYD");
            PutCell(row,2,"11.3",true);PutCell(row,5,"无",false);
            var header=new XElement(rows[4]);PutCell(header,8,"预填依据（谱面攻略）",false);
            header.Elements(ns+"c").Skip(9).Remove();
            var legacy=ParseRows(new[]{header,row},new string[0]);
            Check(legacy.Legacy&&legacy.Tags==1&&legacy.Constants==0&&legacy.Added==0,"旧表仅更新 SV");
            PutCell(row,5,"待确认",false);
            var extra=new XElement(row);extra.SetAttributeValue("r",1868);
            foreach(var cell in extra.Elements(ns+"c"))cell.SetAttributeValue("r",((string)cell.Attribute("r"))[0]+"1868");
            PutCell(extra,0,"New Song",false);PutCell(extra,1,"INS",false);PutCell(extra,4,"消色侧",false);PutCell(extra,5,"有",false);
            data.Add(extra);
            PutCell(extra,9,"0",true);bool rejected=false;
            try{ParseRows(data.Elements(ns+"row"),new string[0]);}catch(InvalidDataException){rejected=true;}
            Check(rejected&&chosen.CC==11.4m&&log.Fixes.Count==0&&log.Additions.Count==0,"整批校验");
            PutCell(extra,9,"1234",true);StorePart(z,file,doc);
         }
         var patch=ReadCharts(new MemoryStream(buf.ToArray()));
         Check(patch.Constants==1&&patch.Added==1&&patch.Tags==1&&chosen.CC==11.4m,"导入预览无副作用");
         ApplyCharts(patch);
         var reload=new ArcEngine(ArcLog.Read(arcFile));
         var song=reload.Charts.Values.Single(c=>c.Name=="New Song");
         Check(song.Diff=="INS"&&song.Notes==1234&&song.SideText=="消色侧"&&song.SV=="有","新增谱面读档");
         Check(reload.Top.Single().Rating==12.5m&&reload.Charts[rain.Key].Group=="小歌"&&reload.Charts[rain.Key].SV=="有","定数更新及空白保护");
         Check(ReadCharts(new MemoryStream(buf.ToArray())).Changes==0,"重复导入");
      }
      File.Delete(arcFile);arcFile=originalFile;engine=original;Go(rain);Stats();
   }
}
