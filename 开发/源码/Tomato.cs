using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Good {
    const double TomatoFlight=.32,TomatoStay=3.0;
    double tomatoHit=double.NegativeInfinity;
    int redChain;
    sealed class Throw {
       public double Hit;
       public long Click;
       public int Side;
    }
    readonly System.Collections.Generic.Queue<Throw> throws=new System.Collections.Generic.Queue<Throw>();
    bool tomatoIncoming {get{return throws.Count>0;}}
    const int TomatoCooldown=30,TomatoSugar=5;
    bool TryTomato(MouseButton button,Point point){
       if(button!=MouseButton.Middle||drag||IsMouseCaptured||menu.IsOpen||prefs.Pass)return false;
       double x=point.X/Scale,y=point.Y/Scale;
       if(x<18||x>222||y<46||y>=142)return false;
       Active();
       if(sleep||mood!=Mood.Idle)React(Mood.Idle,0);
       throws.Enqueue(new Throw{Hit=t+TomatoFlight,Click=FeedClock.Ticks,Side=x<120?-1:1});
       InvalidateVisual();
       return true;
    }
    void UpdateTomato(){
       while(throws.Count>0 && throws.Peek().Hit<=t){
          var shot=throws.Dequeue();
          string day=Diary.Key(new DateTime(shot.Click,DateTimeKind.Utc).ToLocalTime());
          if(book.TomatoDay!=day){book.TomatoDay=day;book.TomatoCount=0;}
          book.TomatoCount++;
          redChain=shot.Hit-tomatoHit<=2?redChain+1:1;
          tomatoHit=shot.Hit;
          bool reward=shot.Click>=book.NextTomatoUtcTicks;
          bool renewed=reward&&book.NextTomatoUtcTicks>0;
          double before=book.Sugar;
          string egg=null;
          if(reward){
             book.NextTomatoUtcTicks=shot.Click+TomatoCooldown*TimeSpan.TicksPerSecond;
             book.Change(0,0,0,0,TomatoSugar);
             egg=SugarEgg(before);Active();Keep();SugarNotice("番茄命中",before);
          }else{
             // Coalesce rapid hits into the next regular save. Never move the reward deadline.
             saveAt=Math.Min(saveAt,t+3);
          }
          if(t>=tomatoHit+TomatoStay)continue;
          string special=egg!=null&&Sweet==100?"redmax":book.TomatoCount==10?"redday":
             redChain>=10?"red10":redChain>=5?"red5":redChain>=3?"red3":redChain==2?"red2":
             !reward&&voice.Next(3)==0?"redcool":renewed&&voice.Next(3)==0?"redback":null;
          Say(Eggs && special!=null?Line(special):egg??SpeakFor("tomato"));
          if(words!="")until=tomatoHit+TomatoStay;
       }
    }
    void TestTomato(){
       double now=t;var previous=book;book=new Diary();
       var center=new Point(120*Scale,84*Scale);
       Check(!TryTomato(MouseButton.Left,center)&&!TryTomato(MouseButton.Right,center),"其他按键不扔番茄");
       Check(!TryTomato(MouseButton.Middle,new Point(center.X,170*Scale))&&!TryTomato(MouseButton.Middle,new Point(center.X,25*Scale)),"脸部和气泡不触发");
       DateTime start=new DateTime(2026,11,12,12,0,0,DateTimeKind.Local).ToUniversalTime();
       var visual=new DrawingVisual();
       using(var ctx=visual.RenderOpen()){
          d=ctx;d.DrawRectangle(B("FFFDFA"),null,new Rect(0,0,780,320));
          Action<int> draw=j=>{
             suit=j;T(10+260*j,10);d.DrawRoundedRectangle(B(new[]{"EFEAFC","E5F2FF","FFEBE7"}[j]),null,new Rect(0,0,240,300),18,18);
             DrawPet();Pop();
          };
          until=0;
          for(int i=0;i<10;i++){
             t=now+i*.08;testFeedClock=start.AddSeconds(i*.08);
             Check(TryTomato(MouseButton.Middle,new Point((i%2==0?96:150)*Scale,84*Scale)),"飞行中可连投");
             UpdateTomato();
             if(i==2){Check(throws.Count==3&&book.Sugar==0,"三颗同时在空中");draw(0);}
          }
          t=now+1.2;UpdateTomato();draw(1);
          Check(!tomatoIncoming && book.TomatoCount==10 && words==Line("redday") && book.Sugar==5,"十连投只加一次糖");
          book=Diary.Load(savePath);
          Check(book.NextTomatoUtcTicks==start.AddSeconds(30).Ticks,"番茄重启继续计时");
          t=now+29;testFeedClock=start.AddSeconds(30).AddTicks(-1);TryTomato(MouseButton.Middle,center);
          t+=.4;UpdateTomato();
          Check(book.Sugar==5&&book.NextTomatoUtcTicks==start.AddSeconds(30).Ticks,"冷却最后一刻仍可投掷且不续期");
          t=now+30;testFeedClock=start.AddSeconds(30);book.Sugar=98;
          TryTomato(MouseButton.Middle,center);t+=.45;UpdateTomato();draw(2);
          Check(book.Sugar==100&&words==Line("redmax")&&book.NextTomatoUtcTicks==start.AddSeconds(60).Ticks,"到期命中与满糖彩蛋");
          d=null;
       }
       var bmp=new RenderTargetBitmap(1170,480,144,144,PixelFormats.Pbgra32);
       bmp.Render(visual);SavePng(bmp,"tomato.png");
       testFeedClock=null;book=previous;eggAfter.Clear();fromHigh=fromFull=false;
       t=now;tomatoHit=double.NegativeInfinity;redChain=0;gx=gy=0;suit=0;
       React(Mood.Idle,0);Active();
    }
    double ImpactBob(){
       double a=t-tomatoHit;
       return a<0||a>.33?0:8*Sin(a*30)*Math.Exp(-10*a);
    }
    void TomatoLeaf(){
       P("M-3 -2 Q-7 -9 -17 -8 L-11 -3 -16 0 Q-9 3 -4 1 L-7 8 Q0 6 3 1 Q10 6 15 3 L10 -2 16 -6 Q9 -9 3 -5 L5 -12 Q2 -15 0 -12Z","6EB944",1.9,"41432E");
       P("M-9 -5 L-2 -2 M3 -2 L10 -5 M0 -4 L2 -9",null,1.5,"C1E882");
    }
    void FlyingTomato(){
       P("M0 -14 C-16 -22 -27 -6 -20 10 C-16 22 -4 21 0 20 C12 24 23 13 22 -2 Q20 -20 0 -14Z","FF5541",2.5,"67263B");
       P("M-19 6 C-9 22 14 12 19 -5 C25 6 14 23 0 19 Q-15 21 -19 6Z","D92D3D",0);
       P("M-15 1 Q-15 -6 -10 -7",null,3.4,"FFF2CC");E(-14,6,1.5,1.5,"FFDBB0");
       T(0,-12);TomatoLeaf();Pop();
    }
    void TomatoSplat(double age){
       const string edge="8C293C";
       double squish=Sin(Math.Min(1,age/.22)*Math.PI);
       double slide=Math.Min(1,age/2.65);
       d.PushTransform(new ScaleTransform(1+.17*squish,1-.18*squish));
       E(0,6,34,19,"422F0C2F");
       // A pair of slowly lengthening rivulets, anchored behind the pulp.
       for(int i=-1;i<=1;i+=2){
          double len=(i<0?21:17)+(i<0?16:11)*slide;
          T(i<0?-15:17,0);
          d.PushTransform(new ScaleTransform(1,len/30));
          P("M-5 10 Q-2 17 -3 25 C-7 36 5 36 3 26 Q1 18 6 11Z","EF3A35",1.6,edge);
          E(-1,28,1.2,2.2,"FFAB75");Pop();Pop();
       }
       P("M-31 -4 C-44 -18 -38 -22 -22 -14 Q-14 -24 -4 -18 C6 -23 19 -20 24 -12 C42 -23 42 -13 32 -4 C31 1 47 3 43 8 Q40 12 29 8 C22 19 12 20 4 17 Q-5 27 -15 17 Q-25 19 -30 9 C-48 16 -49 5 -35 3Z","F54437",2.1,edge);
       P("M-29 1 C-21 15 -9 10 1 14 Q27 13 29 -4 C33 11 14 19 5 15 Q-6 24 -14 14 Q-27 17 -29 1Z","CD273C",0);
       P("M-22 -6 Q-18 -16 -6 -13 M14 -12 Q20 -10 21 -7",null,3.8,"FF9871");
       P("M-23 -5 L-19 -8",null,2.6,"FFF5D1");
       T(0,-9);R(12,0,0);TomatoLeaf();Pop();Pop();
       for(int i=0;i<5;i++){
          double a=.17+i*.73;
          T(21*Math.Cos(a),1+9*Sin(a));R(60-i*44,0,0);E(0,0,1.6,2.8,"FFCF79");Pop();Pop();
       }
       E(-38,-1,2,2,"FF7042");E(36,15,3.7,2.4,"EC3935");E(-32,19,2.8,2,"DA2A36");
       Pop();
       if(age<.45){
          double u=age/.45;
          for(int i=0;i<11;i++){
             double a=i*2.4;
             double radius=20+u*(45+i%4*10);
             double px=Math.Cos(a)*radius,py=Sin(a)*radius*.7-32*u+47*u*u;
             T(px,py);R(90+57.296*a+70*u,0,0);
             double k=(1-u)*(i%3==0?1.08:.78);d.PushTransform(new ScaleTransform(k,k));
             P("M0 -9 C-2 -6 -6 0 -3 4 Q0 7 3 4 Q6 1 0 -9Z",i%3==0?"FF933D":"FF5040",1.4,edge);
             E(-1,0,1,1.8,"FFE3AC");Pop();Pop();Pop();
          }
       }
    }
    void DrawTomato(double bob,double stretch){
       double age=t-tomatoHit;
       if(age>=TomatoStay&&!tomatoIncoming)return;
       HeadTransform(bob,stretch);T(120,106);
       if(age>=0&&age<TomatoStay){
          d.PushOpacity(Limit((TomatoStay-age)/.22,0,1));TomatoSplat(age);Pop();
       }
       foreach(var shot in throws){
          int tomatoFrom=shot.Side;
          double u=Limit(1+(t-shot.Hit)/TomatoFlight,0,1);
          T(tomatoFrom*89*(1-u),-56*(1-u)-100*u*(1-u));
          R(tomatoFrom*(u-1)*158,0,0);
          d.PushTransform(new ScaleTransform(.68+.42*u,.68+.42*u));FlyingTomato();
          Pop();Pop();Pop();
       }
       Pop();Pop();Pop();
    }
}
