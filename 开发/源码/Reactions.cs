using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class Good {
   const int Monkey=138053,Chin=OriginalFace+8,Ring=OriginalFace+9;
   static readonly int[] Six={147,476,Chin,352,387,33};
   static readonly int[] Seventeen={Chin,147,476,387,352,33,512,419,382,138027,137822,424,449,Ring,12,148,144};
   static readonly int[] Initiative={20,40,60,80,90,100},Imitate={10,30,50,70,85,95};
   int Affinity {
      get {for(int i=LoveLevels.Length-1;i>0;i--)if(book.Love>=LoveLevels[i])return i;return 0;}
   }
   int Sweet { get{return (int)Math.Round(book.Sugar,MidpointRounding.AwayFromZero);} }
   bool Roll(int percent){return stampRandom.Next(100)<percent;}
   int BurstSize(){
      int s=Sweet;
      if(s<20)return stampRandom.Next(0,2);
      if(s<40)return stampRandom.Next(1,4);
      if(s<60)return stampRandom.Next(3,7);
      if(s<80)return stampRandom.Next(6,11);
      return s<100?stampRandom.Next(10,MaxStampKinds+1):MaxStampKinds;
   }
   int[] SongFaces(Chart alt){
      if(alt==null)return new[]{4,78,319,Chin,147};
      if(CanSuggest(alt))return new[]{76,66,356,99,387};
      if(DislikedSong(alt))return new[]{19,59,112,11,476};
      return alt.CC>=Chart.Cut?new[]{27,26,18,352}:new[]{98,178,29,33};
   }
   int[] ResponseFaces(int code){
      switch(code){
         case 76:case 201:case 138077:return new[]{76,137801,319};
         case 77:case 138078:return Affinity>=3?new[]{106,Chin,33}:new[]{11,38,112};
         case 147:return new[]{66,294,2,Chin};
         case OriginalFace+7:return new[]{106,18,5,476};
         case 66:case 138147:case OriginalFace:case 319:case 484:return new[]{6,319,85};
         case 179:return new[]{179,178,271};
         case 356:return new[]{356,99,178};
         case 112:case 56:return new[]{0,107,138591};
         default:return new int[0];
      }
   }

   // Include the pet's planned changes, but the real per-message limit is checked at display time.
   // A burst can pause for user input. Only its own successful additions count.
   sealed class StampBurst {
      public int Sent;
   }
   class PetStep {
      public StampBurst Burst;
      public bool Primary {get{return Id=="selected" && Origin==null;}}
      public string Id,Origin;
      public int Code,Trigger;
      public bool On,Echo,Extra;
      public PetStep(string id,int code,bool on=true,string origin=null,int trigger=-1){
         Id=id;Code=code;On=on;Origin=origin;Trigger=trigger;
      }
   }
   readonly LinkedList<PetStep> pendingPetStamps=new LinkedList<PetStep>();
   bool Planned(string id,int code){
      for(var n=pendingPetStamps.Last;n!=null;n=n.Previous)
         if(n.Value.Id==id&&n.Value.Code==code)return n.Value.On;
      return StampsFor(id).Pet.Contains(code);
   }
   void Schedule(string id,int code,bool on=true,StampBurst burst=null){
      if(code!=Monkey && Planned(id,code)!=on)pendingPetStamps.AddLast(new PetStep(id,code,on){Burst=burst});
   }
   IEnumerable<T> Shuffle<T>(IEnumerable<T> codes){
      return codes.OrderBy(c=>stampRandom.Next());
   }
   int[] Favorites(int count,int[] context){
      if(count==6)return Six;
      if(count==17)return Seventeen;
      if(count>17)return Seventeen.Concat(Shuffle(context)).Concat(new[]{76,319,294,4,99,179,66,356})
         .Where(c=>c!=Monkey).Distinct().Take(count).ToArray();
      // A short reaction leads with the topic. Longer ones keep the favorite group together.
      var topic=Shuffle(context).ToArray();
      var core=Shuffle(Six);
      var extra=Shuffle(Seventeen.Skip(6));
      var first=count<6?topic.Take(1).Concat(core):Six.Concat(topic.Take(2));
      return first.Concat(extra).Concat(topic).Concat(new[]{76,319,294,4,99,179,66,356})
         .Where(c=>c!=Monkey).Distinct().Take(count).ToArray();
   }
   void Burst(string id,int count,int[] context){
      var burst=new StampBurst();
      foreach(int code in Favorites(count,context))Schedule(id,code,burst:burst);
   }
   static int InitiativeShare(Chart alt){
      if(alt==null || DislikedSong(alt))return 100;
      return CanSuggest(alt)?0:50;
   }
   void PlanAnswer(Chart alt){
      // Filter the entire original plan once, including spontaneous high-sugar bursts.
      // Existing reactions to the player's stickers must still be delivered.
      int share=InitiativeShare(alt);
      if(share==0 || (share<100 && !Roll(share))){
         FlushPetStamps();
         return;
      }
      int[] context=SongFaces(alt);
      int sugar=Sweet;
      bool proactive=Roll(Initiative[Affinity]);
      int egg=stampRandom.Next(100);
      if(sugar==100 && egg<12){
         var set=Favorites(MaxStampKinds,context);
         var burst=new StampBurst();
         foreach(string id in new[]{"selected","reply","reason"})
            foreach(int code in set)Schedule(id,code,burst:burst);
      }else if(sugar>=80 && sugar<100 && egg>=12 && egg<20){
         Burst("selected",17,context);
      }else if(sugar>=90 && egg>=20 && egg<25){
         Burst("selected",6,context);
         foreach(int c in Six.Take(2))Schedule("selected",c,false);
         foreach(int c in context.Where(c=>!Six.Contains(c)).Take(2))Schedule("selected",c);
      }else{
         int count=proactive?BurstSize():0;
         if(count>0)Burst("selected",count,context);
         bool shared=sugar>=70 && egg>=25 && egg<32;
         if(shared){
            int code=Six[stampRandom.Next(Six.Length)];
            Schedule("selected",code);
            Schedule("reply",code);
            Schedule("reason",code);
         }
         if(count>0){
            if(Roll(sugar>=60?(Affinity<2?55:28):15))Burst("reply",BurstSize(),context);
            if(Roll(sugar>=60?(Affinity<2?45:25):15))Burst("reason",BurstSize(),new[]{147,Chin,33,4});
            if(sugar>=60 && egg>=32 && egg<40)Schedule("reply",76);
         }
      }
      FlushPetStamps();
   }
   const long EchoDelay=TimeSpan.TicksPerSecond,ExtraDelay=5*TimeSpan.TicksPerSecond;
   const int ExtraChance=50;
   // Echoes have independent clocks. A group of user stickers gets one extra-face roll.
   long quietUntil;
   readonly List<PetStep> followSeeds=new List<PetStep>();
   void ClearReactionPlans(){
      pendingPetStamps.Clear();followSeeds.Clear();quietUntil=0;
   }
   LinkedListNode<PetStep> NextStamp(long now){
      LinkedListNode<PetStep> first=null,primary=null;
      for(var node=pendingPetStamps.First;node!=null;node=node.Next){
         var step=node.Value;
         long ready;
         // Even an earlier spontaneous plan must not produce a "2" in under a second.
         if(step.On && StampsFor(step.Id).EchoAfter.TryGetValue(step.Code,out ready) && now<ready)continue;
         if(step.Echo)return node;
         if(step.Extra && now<quietUntil)continue;
         if(primary==null && step.Primary)primary=node;
         if(first==null)first=node;
      }
      return primary??first;
   }
   void OnUserStamp(string id,int code,bool on){
      var pair=StampsFor(id);
      long now=StampNow;
      if(on){
         quietUntil=now+ExtraDelay;
         pair.EchoAfter[code]=now+EchoDelay;
      }else pair.EchoAfter.Remove(code);
      // Re-tapping starts a fresh delay. A withdrawn, unsent echo is cancelled, not inverted.
      bool cancelledEcho=false;
      followSeeds.RemoveAll(p=>p.Origin==id && p.Trigger==code);
      for(var node=pendingPetStamps.First;node!=null;){
         var step=node.Value;var next=node.Next;
         if((on && step.Extra) || (step.Origin==id && step.Trigger==code)){
            cancelledEcho|=step.Echo;
            pendingPetStamps.Remove(node);
         }
         node=next;
      }
      if(code==Monkey || (!on && cancelledEcho))return;
      if(!Roll(Imitate[Affinity]))return;
      if(!on){
         if(pair.Pet.Contains(code)){
            if(Roll(35+Affinity*10))pendingPetStamps.AddFirst(new PetStep(id,code,false,id,code));
         }else if(Sweet>=60 && Roll(25))pendingPetStamps.AddLast(new PetStep(id,code,true,id,code){Extra=true});
      }else{
         var burst=followSeeds.Count==0?new StampBurst():followSeeds[0].Burst;
         var echo=new PetStep(id,code,true,id,code){Echo=true,Burst=burst};
         followSeeds.Add(echo);
         if(!pair.Pet.Contains(code))pendingPetStamps.AddLast(echo);
      }
      FlushPetStamps();
   }
   void PlanExtraFaces(){
      var seed=followSeeds[followSeeds.Count-1];
      followSeeds.Clear();
      string id=seed.Origin;int code=seed.Trigger;
      if(!StampsFor(id).Mine.Contains(code))return;
      bool answered=SongPart<StackPanel>("result").Visibility==Visibility.Visible;
      // Cross-message repeats still use their original sugar and affinity odds.
      bool all=answered && Sweet>=80 && Roll(10+Affinity*5);
      bool cross=answered && !all && Sweet>=40 && Roll(25);
      if(all || cross){
         var others=Shuffle(songMessages.Where(v=>v!=id)).Take(all?2:1);
         foreach(string target in others)QueueExtra(target,code,seed);
      }
      if(!Roll(ExtraChance))return;
      var response=ResponseFaces(code);
      int count=Math.Max(1,BurstSize()-seed.Burst.Sent);
      var faces=Shuffle(response).Concat(Favorites(count,response)).Concat(Shuffle(Seventeen)).Distinct();
      foreach(int c in faces){
         if(c==code || StampsFor(id).Mine.Contains(c))continue;
         if(QueueExtra(id,c,seed) && --count==0)break;
      }
   }
   bool QueueExtra(string target,int code,PetStep seed){
      if(code==Monkey || StampsFor(target).Pet.Contains(code) || Planned(target,code))return false;
      pendingPetStamps.AddLast(new PetStep(target,code,true,seed.Origin,seed.Trigger){Extra=true,Burst=seed.Burst});
      return true;
   }

   sealed class FixedStampRoll:Random {
      readonly int roll;
      readonly bool maximum;
      public FixedStampRoll(int n,bool maxSize=false):base(73){roll=n;maximum=maxSize;}
      public override int Next(int max){return Math.Min(roll,max-1);}
      public override int Next(int min,int max){return maximum?max-1:min;}
   }
   void DrainReactions(){
      int limit=160;
      while(pendingPetStamps.Count>0 || followSeeds.Count>0){
         Check(--limit>=0,"表情队列可清空");
         testStampTime+=StampGap;
         FlushPetStamps();
         Check(!FlushPetStamps(),"所有消息共用半秒间隔");
         foreach(string id in songMessages){
            var row=StampsFor(id);
            Check(row.Order.Count<=20 && !row.Pet.Contains(Monkey),"古德不贴猴子或超限");
         }
      }
      FitSongDialog();
   }
   void TestBurstSugar(){
      ResetStamps();
      book.Sugar=20;
      long songDue=book.NextSongSugarUtcTicks;
      Burst("reply",17,SongFaces(null));
      for(int i=1;i<=6;i++){
         testStampTime+=StampGap;
         Check(FlushPetStamps(),"逐个连贴");
         if(i<6)Check(book.Sugar==20,"不足六个不加糖");
      }
      double earned=book.Sugar-20;
      Check(earned>=5 && earned<=10 && earned==Math.Truncate(earned) && Diary.Load(savePath).Sugar==book.Sugar,"第六个连贴加糖并保存");
      DrainReactions();
      Check(book.Sugar==20+earned && book.NextSongSugarUtcTicks==songDue,"十七连贴只加糖一次，打歌冷却独立");
      ResetStamps();
      foreach(int c in allFaces.Where(k=>!Six.Contains(k)).Take(15))SetStamp("reply",c,false,true);
      Burst("reply",6,SongFaces(null));DrainReactions();
      Check(StampsFor("reply").Pet.Count==5 && book.Sugar==20+earned,"上限拦截第六个不奖励");
      ResetStamps();
      Burst("reply",6,SongFaces(null));
      ResetStamps();DrainReactions();
      Check(book.Sugar==20+earned,"中途换歌不提前奖励");
      book.Love=500;book.Sugar=60;stampRandom=new FixedStampRoll(45);
      ChooseStamp("selected",76,false);DrainReactions();
      Check(StampsFor("selected").Pet.Count==6 && book.Sugar>=65 && book.Sugar<=70,"跟贴也能获得连贴奖励");
      ResetStamps();
      book.Sugar=98;Burst("reason",6,SongFaces(null));DrainReactions();
      Check(book.Sugar==100,"连贴加糖封顶");
   }
   void TestInitiative(){
      var oldRandom=stampRandom;double oldLove=book.Love,oldSugar=book.Sugar;
      int tier=prefs.TalkTier;
      prefs.TalkTier=0;book.Love=500;
      Check(Affinity==5 && Relation==0 && InitiativeShare(null)==100,"对话档位与实际贴表情好感分离");
      var good=engine.Charts.Values.First(CanSuggest);
      var light=engine.Charts.Values.First(DislikedSong);
      var other=engine.Charts.Values.First(c=>!CanSuggest(c)&&!DislikedSong(c));
      foreach(int s in new[]{0,20,40,60,70,80,90,100}){
         book.Sugar=s;
         foreach(int roll in new[]{0,14,22,28,35,75}){
            ResetStamps();stampRandom=new FixedStampRoll(roll,true);
            PlanAnswer(good);
            Check(!pendingPetStamps.Any()&&songMessages.All(k=>StampsFor(k).Pet.Count==0),"无 SV 暗侧或灾厄侧不主动贴，包括彩蛋");
         }
      }
      ResetStamps();book.Sugar=20;stampRandom=new FixedStampRoll(50);
      PlanAnswer(other);
      Check(pendingPetStamps.Count==0&&StampsFor("selected").Pet.Count==0,"减半判定上界");
      stampRandom=new FixedStampRoll(49);
      PlanAnswer(other);DrainReactions();
      Check(StampsFor("selected").Pet.Count==1,"减半判定下界");
      foreach(var chart in new[]{light,null}){
         ResetStamps();stampRandom=new FixedStampRoll(99);
         PlanAnswer(chart);DrainReactions();
         Check(StampsFor("selected").Pet.Count==1,"赞同及光类侧有 SV 概率不变");
      }
      ResetStamps();stampRandom=new FixedStampRoll(50);
      PlanAnswer(good);ChooseStamp("selected",147,false);DrainReactions();
      Check(StampsFor("selected").Pet.Contains(147),"暗侧无 SV 仍按真实好感跟贴");
      ResetStamps();book.Sugar=100;stampRandom=new FixedStampRoll(1);
      ChooseStamp("selected",76,false);PlanAnswer(good);DrainReactions();
      Check(songMessages.All(id=>StampsFor(id).Pet.Contains(76)),"选曲不拦截跨消息复读");
      ResetStamps();prefs.TalkTier=tier;book.Love=oldLove;book.Sugar=oldSugar;stampRandom=oldRandom;
   }
   void TestReplyPriority(){
      book.Love=500;book.Sugar=80;
      stampRandom=new FixedStampRoll(50,true);
      NewSongRound();
      Check(StampsFor("reason").Order.Count==0,"等待用户回答");
      AnswerSong(0);DrainReactions();
      var response=StampsFor("selected");
      Check(response.Mine.Count==0 && response.Pet.Count==20 && response.Order.Take(17).SequenceEqual(Seventeen)
         && StampsFor("reason").Order.Count==0 && StampsFor("reply").Order.Count==0,"未满糖时古德独自贴满用户回复");
      SnapshotSong("twenty");
      book.Sugar=60;stampRandom=new FixedStampRoll(12);
      NewSongRound();
      ChooseStamp("reason",76,false);
      testStampTime+=StampGap;
      Check(!FlushPetStamps() && StampsFor("reason").Pet.Count==0 && pendingPetStamps.Count>0,"半秒不复读");
      AnswerSong(0);
      Check(StampsFor("selected").Pet.Count==1,"主动连贴仍先贴用户回复");
      testStampTime+=StampGap;
      Check(FlushPetStamps() && StampsFor("reason").Pet.Contains(76),"复读到时优先于主动连贴");
      for(int i=2;i<=6;i++){
         testStampTime+=StampGap;
         Check(FlushPetStamps() && StampsFor("selected").Pet.Count==i &&
            StampsFor("reply").Pet.Count==0,"复读后继续贴用户回复");
      }
      DrainReactions();
      Check(StampsFor("reason").Pet.Count>0 && StampsFor("reply").Pet.Count>0,"连贴结束后恢复其他回应");
      book.Sugar=100;stampRandom=new FixedStampRoll(1);
      NewSongRound();AnswerSong(0);
      for(int i=1;i<=20;i++){
         testStampTime+=StampGap;
         Check(FlushPetStamps() && StampsFor("selected").Pet.Count==i && StampsFor("reason").Pet.Count==0 &&
            StampsFor("reply").Pet.Count==0,"三条贴满彩蛋也先贴用户");
      }
      NewSongRound();Check(pendingPetStamps.Count==0,"换歌清除剩余自贴");
   }
   void TestEchoTiming(){
      book.Love=500;book.Sugar=60;stampRandom=new FixedStampRoll(45);
      NewSongRound();testStampTime+=StampGap;
      var row=StampsFor("reason");
      long start=testStampTime;
      ChooseStamp("reason",147,false);
      testStampTime+=StampGap;ChooseStamp("reason",476,false);
      testStampTime=start+EchoDelay-1;
      Check(!FlushPetStamps() && row.Pet.Count==0,"首个表情未满一秒");
      testStampTime++;
      Check(FlushPetStamps() && row.Pet.SetEquals(new[]{147}),"答题前一秒只复读第一个");
      testStampTime+=StampGap-1;
      Check(!FlushPetStamps(),"第二个表情独立计时");
      testStampTime++;
      Check(FlushPetStamps() && row.Pet.SetEquals(row.Mine) && row.Order.Count==2 &&
         SongPart<StackPanel>("choices").Visibility==Visibility.Visible,"未答题同款各有两人");
      FitSongDialog();SnapshotSong("echoes");
      testStampTime=start+StampGap+ExtraDelay-1;
      Check(!FlushPetStamps() && row.Pet.Count==2,"从最后一次贴起等待五秒");
      testStampTime++;
      Check(FlushPetStamps() && row.Pet.Count==3,"五秒后才跟贴其他表情");
      ChooseStamp("reason",76,false);
      testStampTime+=StampGap;
      Check(!FlushPetStamps(),"新贴时中止旧的额外跟贴");
      testStampTime+=StampGap;
      Check(FlushPetStamps() && row.Pet.Contains(76),"重新优先复读");
      NewSongRound();stampRandom=new FixedStampRoll(50);
      ChooseStamp("reason",147,false);DrainReactions();testStampTime+=ExtraDelay;
      Check(!FlushPetStamps() && StampsFor("reason").Pet.Count==1,"额外跟贴只抽一次");
      NewSongRound();stampRandom=new FixedStampRoll(1);
      ChooseStamp("reason",147,false);
      testStampTime+=StampGap;ChooseStamp("reason",147,false);
      Check(!pendingPetStamps.Any() && !followSeeds.Any(),"撤回清除复读和额外跟贴");
      ChooseStamp("reason",147,false);testStampTime+=StampGap;
      Check(!FlushPetStamps(),"重贴后重新等待一秒");
      testStampTime+=StampGap;
      Check(FlushPetStamps() && StampsFor("reason").Pet.Contains(147),"重新复读");
      testStampTime+=3*EchoDelay;
      stampRandom=new FixedStampRoll(99);
      ChooseStamp("reason",476,false);
      stampRandom=new FixedStampRoll(45);
      testStampTime+=ExtraDelay-1;
      Check(!FlushPetStamps() && StampsFor("reason").Pet.Count==1,"未触发复读的新表情也重置五秒等待");
      testStampTime++;
      Check(FlushPetStamps() && !StampsFor("reason").Pet.Contains(476),"等待结束不补复读未命中的表情");
      NewSongRound();ChooseStamp("reason",147,false);
      NewSongRound();testStampTime+=ExtraDelay;
      Check(!FlushPetStamps() && followSeeds.Count==0,"换歌丢弃待复读与待跟贴");
      NewSongRound();stampRandom=new FixedStampRoll(45);
      foreach(int c in Seventeen.Take(12))ChooseStamp("reason",c,false);
      testStampTime+=EchoDelay;
      for(int i=1;i<=12;i++){
         Check(FlushPetStamps() && StampsFor("reason").Pet.Count==i && followSeeds.Count>0,
            "超过五秒仍先完成复读");
         testStampTime+=StampGap;
      }
      Check(FlushPetStamps() && followSeeds.Count==0 && StampsFor("reason").Pet.Count==13,
         "复读完再跟贴");
      ResetStamps();
   }
   void TestReactions(){
      TestInitiative();
      TestBurstSugar();
      TestEchoTiming();
      double[] levels={0,35,65,90,200,500};
      for(int i=0;i<levels.Length;i++){
         book.Love=levels[i];Check(Affinity==i,"好感度分档");
         book.Love=levels[i]+(i+1<levels.Length?levels[i+1]-levels[i]-1:1000000);
         Check(Affinity==i,"好感度分档上界");
      }
      book.Love=99999;book.Sugar=60;
      stampRandom=new FixedStampRoll(45);
      NewSongRound();AnswerSong(0);DrainReactions();
      Check(StampsFor("selected").Order.SequenceEqual(Six),"常用六个的顺序");
      SnapshotSong("six");
      book.Sugar=80;
      NewSongRound();stampRandom=new FixedStampRoll(14);
      AnswerSong(0);DrainReactions();
      Check(StampsFor("selected").Order.SequenceEqual(Seventeen),"十七个的顺序");
      SnapshotSong("seventeen");
      ChooseStamp("reply",Monkey,false);
      Check(StampsFor("reply").Mine.Contains(Monkey) && pendingPetStamps.Count==0 && !SetStamp("reply",Monkey,true,true),"玩家可贴猴，古德不能贴");
      ChooseStamp("reply",Monkey,false);
      Check(pendingPetStamps.Count==0,"撤猴不触发");
      ChooseStamp("selected",147,false);
      DrainReactions();
      Check(songMessages.All(id=>StampsFor(id).Pet.Contains(147)),"高糖跨消息跟贴");
      SetStamp("reply",148,false,true);
      SnapshotSong("together");
      ChooseStamp("selected",147,false);
      DrainReactions();
      Check(!StampsFor("selected").Pet.Contains(147),"撤回跟贴");
      ResetStamps();
      book.Sugar=40;stampRandom=new FixedStampRoll(50);
      ChooseStamp("reply",179,false);
      Check(pendingPetStamps.Count>0,"跟贴待发送");
      ChooseStamp("reply",179,false);
      Check(pendingPetStamps.Count==0 && StampsFor("reply").Order.Count==0,"取消未发出的跟贴");
      book.Sugar=100;stampRandom=new FixedStampRoll(1);
      PlanAnswer(null);
      ChooseStamp("selected",Monkey,false);
      DrainReactions();
      Check(StampsFor("selected").Pet.Count==19 && StampsFor("reply").Pet.Count==20 && StampsFor("reason").Pet.Count==20,"中途插入第20种由玩家占用");
      ChooseStamp("selected",Monkey,false);testStampTime+=StampGap;
      Check(!FlushPetStamps()&&StampsFor("selected").Order.Count==19,"被拒后不会自动补贴");
      ResetStamps();
      book.Sugar=90;stampRandom=new FixedStampRoll(22);
      PlanAnswer(null);DrainReactions();
      Check(StampsFor("selected").Pet.Count==6&&!StampsFor("selected").Pet.Contains(147),"撤回换贴彩蛋");
      TestReplyPriority();
      stampRandom=new Random(79);
      int[] low={0,1,3,6,10,20},high={1,3,6,10,20,20};
      for(int s=0;s<=100;s++){
         book.Sugar=s;
         for(int j=0;j<25;j++){
            int n=BurstSize();
            var codes=Favorites(n,SongFaces(null));
            Check(n>=low[s/20]&&n<=high[s/20]&&codes.Distinct().Count()==n&&codes.All(c=>faceNames.ContainsKey(c)&&c!=Monkey),"糖度与连贴数量");
         }
      }
      foreach(int c in allFaces)Check(ResponseFaces(c).All(k=>faceNames.ContainsKey(k)&&k!=Monkey),"跟贴表情库");
      foreach(var c in engine.Charts.Values)Check(SongFaces(c).All(k=>faceNames.ContainsKey(k)&&k!=Monkey),"歌曲反馈表情库");
      book.Love=0;book.Sugar=0;stampRandom=new FixedStampRoll(96);
      NewSongRound();AnswerSong(2);
      Check(pendingPetStamps.Count==0&&songMessages.All(id=>StampsFor(id).Pet.Count==0),"安静状态");
      Schedule("reply",76);
   }
}
