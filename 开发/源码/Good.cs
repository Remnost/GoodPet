using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.IO;

using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Text;

partial class Good : FrameworkElement {
 static Dictionary<string,Brush> colors=new Dictionary<string,Brush>();
 static Dictionary<string,Geometry> paths=new Dictionary<string,Geometry>();
 static Brush B(string c){if(c==null)return null;if(!colors.ContainsKey(c)){var b=(Brush)new BrushConverter().ConvertFromString("#"+c);b.Freeze();colors[c]=b;}return colors[c];}
 const string ink="241C2C",skin="FFF7E9",hair="A794A6",blue="464372";
 DrawingContext d;
 void P(string s,string fill=null,double w=2.6,string line=ink){
 if(!paths.ContainsKey(s)){var g=Geometry.Parse(s);g.Freeze();paths[s]=g;}
 Pen p=null;if(w>0){p=new Pen(B(line),w){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};}
 d.DrawGeometry(B(fill),p,paths[s]);}
 void E(double x,double y,double a,double b,string c){d.DrawEllipse(B(c),null,new Point(x,y),a,b);}
 void T(double x,double y){d.PushTransform(new TranslateTransform(x,y));}
 void R(double a,double x,double y){d.PushTransform(new RotateTransform(a,x,y));}
 void Pop(){d.Pop();}
 void label(string s,double x,double y,double size,string color){
 var f=new FormattedText(s,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),size,B(color),1.0);
 d.DrawText(f,new Point(x-f.Width/2,y-f.Height/2));}

 enum Mood { Idle, Happy, Shy, Mad, Stretch, Dance }
 enum Pose { Stand, Sit, Peek }
 Mood mood;
 Pose pose;
 int suit,side=1,pokes,n;
 double t,begin,end,until,nextStretch=23,lastPoke=-5;
 const double TapInterval=1.6;
 double lastHeadClick=double.NegativeInfinity;
 double gx,gy,followAt,anchor=.5;
 bool drag,sleep,roam,travel;
 string words="";
 Window win;
 ContextMenu menu;
 IntPtr host,own,lastApp;
 Random random=new Random();
 double Sin(double v){return Math.Sin(v);}
 double Limit(double v,double a,double b){return Math.Max(a,Math.Min(b,v));}
 string Coat { get {return new[]{"464372","E9F5FF","433459"}[suit];} }
 string Trim { get {return new[]{"9996CD","6692C2","BB91EE"}[suit];} }
 void Star(double x,double y,double size,string c){
    T(x,y);d.PushTransform(new ScaleTransform(size,size));
    P("M0 -10 Q2 -2 8 0 Q2 2 0 10 Q-2 2 -8 0 Q-2 -2 0 -10Z",c,1.4,"765478");Pop();Pop();
 }
 void Heart(double x,double y,double size){
    T(x,y);d.PushTransform(new ScaleTransform(size,size));R(13,0,0);
    P("M0 -4 C-10 -18 -23 -2 0 12 C23 -2 10 -18 0 -4Z","FF899F",1.8,"A44767");
    E(-6,-5,2,1.6,"FFF5F8");Pop();Pop();Pop();
 }
 void Arm(int i,double angle,double reach=0){
    T(120+i*(26+3*reach),222-5*reach);R(-i*angle,0,0);
    d.PushTransform(new ScaleTransform(1,1+.32*reach));
    P("M-8 34 C-14 54 14 54 8 34Z",skin);
    P("M-10 4 Q0 -10 10 4 L12 34 Q0 41 -12 34Z",Coat);
    P("M-10 30 Q0 35 10 30",null,3,Trim);Pop();Pop();Pop();
 }
 void Leg(int i,double swing,bool sit){
    T(120+i*(sit?18:16),sit?255:257-Math.Max(0,swing*i)*9);
    R(sit?(-i*14+24*Sin(5*t)):drag?-i*13+25*Sin(14*t):swing*i*14,0,2);
    P("M-10 0 L10 0 9 25 -9 25Z","40394C");
    P("M-12 21 Q0 17 12 21 Q17 31 10 31 L-10 31 Q-16 31 -12 21Z",Coat);
    P("M-11 27 Q0 29 11 27",null,2,suit==1?Trim:"FAEEDD");Pop();Pop();
 }
 void Torso(){
    P("M92 217 Q120 204 148 217 L154 267 Q120 275 86 267Z",suit==0?"FFF0D9":Coat);
    // The back of the hood and the neck sit above the rear hair, below the chin.
    P("M92 215 L102 203 Q120 198 138 203 L148 215 120 225Z",suit==0?"C5AB99":Trim);
    P("M109 193 L109 218 Q120 224 131 218 L131 193Z",skin);
    if(suit==0){
       P("M92 217 Q120 226 148 217 L151 238 89 244Z",Coat);
       P("M90 216 L98 207 120 225 142 207 150 216 Q141 225 120 226 Q99 225 90 216Z","FFEFDA");
       P("M100 209 L119 224 M140 209 L121 224",null,1.6,"BC9C86");
       P("M101 264L106 253H134L139 264 M133 235L147 234V248L140 252L134 249Z",null,1.7);
       P("M106 220V248 M134 220V248",null,3.5);
       P("M106 220V248 M134 220V248",null,1.8,"9F6157");
    }else if(suit==1){
       P("M89 261 Q120 269 151 261",null,3,Trim);
       P("M97 210 Q82 219 77 245 Q100 247 120 231 Q140 247 163 245 Q157 219 143 210Z","739DCD");
       P("M84 239 Q100 238 118 225 M122 225 Q140 238 156 239",null,2,"CEEFFF");
       Star(120,231,1,"FFE390");
       E(120,249,2,2,Trim);E(120,257,2,2,Trim);
    }else{
       P("M98 252 Q120 242 142 252 L146 264 Q120 270 94 264Z","74558B",1.8);
       P("M106 219 V241 M134 219 V241",null,2.4,"F7C1E5");
       E(106,242,2.2,3,"FFC4DA");E(134,242,2.2,3,"FFC4DA");
       P("M90 210 Q100 235 120 224 Q142 235 150 210Z","AD8BC9");
       E(120,257,5,3.5,"F8CCE5");
       for(int i=-1;i<=1;i++)E(120+6*i,250+2*Math.Abs(i),1.9,2.3,"F8CCE5");
    }
 }
 void Hat(){
    if(suit==1){
       R(-11,120,95);
       P("M111 57 Q107 42 121 45 L122 57Z","648BBA");
       P("M49 100 C22 65 95 43 146 53 Q210 65 185 103 Q123 76 49 100Z","F4FBFF");
       P("M48 95 Q118 69 186 98 L183 106 Q120 82 51 104Z","7EAADD");
       P("M64 79 Q78 64 101 63",null,3,"C3DDF8");
       Star(160,86,1.3,"FFE08A");Star(177,79,.55,"FFEEAB");Pop();
    }
    if(suit==2){
       P("M47 106 Q39 76 52 46 Q78 50 97 73 M143 73 Q164 49 188 46 Q200 79 193 106Z","473656");
       P("M55 89 L58 58 Q71 62 81 74 M159 74 Q170 62 182 58 L185 89Z","E49BC9",2);
       P("M33 164 C20 28 220 28 207 164 Q194 117 164 103 Q120 84 76 103 Q45 117 33 164Z",Coat);
       P("M39 139 Q56 91 120 91 Q181 91 201 139",null,3,Trim);
       E(106,75,2,3,"FFE7F3");E(134,75,2,3,"FFE7F3");
       P("M113 80 Q118 84 120 79 Q123 84 127 80",null,1.8,"FFE7F3");
       Star(188,120,1,"FFDC98");
    }
 }
 // Every pose uses the same closed eyes, peach cheeks and small smile.
 void DrawFace(){
    E(85,185,12,10,"FBE3CD");E(159,185,12,10,"FBE3CD");
    P("M81 185 l-1 4 M86 185 l-1 4 M158 185 l1 4 M163 185 l1 4",null,1.45,"F0C2B1");
    P("M72 167 C84 172 94 172 106 166.5 M139 166.5 C150 172 160 172 171 167",null,4.9,"100C12");
    P("M111 183 C114 188 118 185 122.5 185 C127 185 131 188 134 183",null,1.65,"BF8279");
 }
 void HeadTransform(double bob,double stretch){
    double age=t-begin;
    bool happy=mood==Mood.Happy,mad=mood==Mood.Mad,shy=mood==Mood.Shy;
    T(mad?3*Sin(26*age):shy?-side*4:0,-bob+(sleep?6:0)+(happy?4+3*Sin(age*9):0)+(mood==Mood.Idle&&!sleep&&!drag?1.6*gy:0));
    R(drag?11*Sin(t*10):sleep?9:shy?-side*9:happy?6*Sin(age*5):mad?-5:stretch*6+2*Sin(t*1.6)+2*gx,120,206);
 }
 void RearHair(double bob,double stretch){
    HeadTransform(bob,stretch);
    P("M120 65 C37 56 8 151 38 200 L36 174 Q40 203 62 211 L57 198 82 222 82 211 87 222 104 207 139 207 151 219 151 212 158 221 179 198 177 212 Q206 192 204 170 L203 199 C235 135 194 57 120 65Z","807185");
    Pop();Pop();
 }
 void Head(double bob,double stretch){
    bool mad=mood==Mood.Mad;
    HeadTransform(bob,stretch);
 P("M51 151 C32 150 40 188 61 184 Q75 204 120 206 Q171 207 185 184 C206 183 208 149 189 151 L171 100 65 99Z",skin);

    DrawFace();
 P("M120 65 C42 55 10 147 38 200 Q32 178 37 158 Q38 197 61 210 L56 191 Q64 209 81 220 Q68 199 70 161 Q84 151 86 135 L84 155 Q101 143 103 121 Q107 152 137 162 L135 151 138 129 Q143 141 140 153 L150 134 151 154 159 127 Q174 151 190 155 L187 174 197 155 Q202 191 178 211 Q200 204 205 171 L203 198 C232 131 190 56 120 65Z",hair);
 P("M70 163 Q63 86 116 71 M128 71 Q185 69 190 155 M103 121 Q101 107 109 96",null,1.8,"68576D");
 R(-36,163,103);E(163,103,13,20,"D4C2D1");E(143,98,8,11,"D4C2D1");Pop();

    Hat();
    if(mad){
       T(205,85);R(8*Sin(t*13),0,0);
       P("M-12 -3 Q-3 -2 -3 -12 M3 -12 Q2 -3 12 -3 M12 3 Q3 2 3 12 M-3 12 Q-2 3 -12 3",null,4,"CC405F");Pop();Pop();
    }
    Pop();Pop();
 }
 void DrawPet(){
    double age=t-begin;
    bool dance=mood==Mood.Dance,sit=pose==Pose.Sit,peek=pose==Pose.Peek;
    double swing=dance?Sin(12*t):travel?Sin(9*t):0;
    double stretch=mood==Mood.Stretch?Math.Pow(Math.Max(0,Sin(Math.PI*age/3)),.6):0;
    double bob=sleep?2*Sin(t*2):2.3*Sin(3*t)+Math.Abs(swing)*6+7*stretch;
    if(!peek&&!drag&&!sit)E(120,287,47-5*Math.Abs(swing),5,"42332448");
    T(0,drag?-9:0);
    double headBob=peek?bob*.5-4:bob+(sit?6:0);
    headBob-=ImpactBob();
    RearHair(headBob,stretch);
    if(!peek){
       if(!sit) for(int i=-1;i<=1;i+=2)Leg(i,swing,false);
       T(0,sit?-6:-bob*.5);
       if(!drag && stretch==0 && !dance){
          for(int i=-1;i<=1;i+=2)Arm(i,sit?31:travel?26+25*swing*i:13+3*Sin(3*t));
       }
       Torso();Pop();
       if(sit){
          E(120,263,49,3,"553E304E");
          for(int i=-1;i<=1;i+=2)Leg(i,0,true);
       }
    }
    Head(headBob,stretch);
    DrawTomato(headBob,stretch);
    if(peek){
       d.DrawRoundedRectangle(B("DEDDEB"),new Pen(B("625971"),2),new Rect(24,215,192,6),3,3);
       for(int i=-1;i<=1;i+=2){
          T(120+i*40,212+Sin(3*t+i)*1.8);
          P("M-14 3 Q-15 -13 0 -13 Q16 -13 14 3Z",Coat);
          P("M-11 2 C-10 -10 11 -10 11 2 Q12 15 0 13 Q-12 15 -11 2Z",skin);
          P("M-4 11 L-4 7 M4 11 L4 7",null,1.4,"CD987F");Pop();
       }
    }else if(drag||stretch>0||dance){
       for(int i=-1;i<=1;i+=2)Arm(i,drag?80+44*i*Sin(t*15):dance?85+46*swing*i:15+122*stretch,stretch);
    }
    if(drag){
       P("M21 193 l-9 7 M23 201 l-6 11 M219 193 l9 7 M217 201 l6 11",null,3.5,"935888");
    }
    if(mood==Mood.Happy){
       Heart(196+4*Sin(4*age),105-24*age,1+.13*Sin(age*6));
       Heart(42-5*Sin(3*age),122-24*age,.66);
    }
    if(mood==Mood.Shy){
       T(side>0?214:26,146+3*Sin(5*t));
       P("M0 -6 Q-12 7 0 8 Q12 7 0 -6Z","9AD8FF",1.5,"536E9A");Pop();
    }
    if(stretch>0){ Star(24,147,stretch,"FFDC75");Star(208,81,stretch*1.3,"FFDC75"); }
    if(sleep){label("z",207,79,18,ink);label("Z",218,55+5*Sin(t*2),25,"8975C9");}
    if(dance){label("♪",20,100+9*swing,28,"F5608A");label("♫",218,80-9*swing,24,"7165E0");}
    Pop();
    Rewards();DrawMusic(dance);
    if(t<until&&!drag&&words!=""){
       d.DrawRoundedRectangle(B("FFFEFA"),new Pen(B(ink),2),new Rect(12,4,216,36),17,17);
       P("M111 39 L120 46 129 39","FFFEFA",2);
       DrawDialogue(words);
    }
 }
 protected override void OnRender(DrawingContext dc){
    d=dc;d.PushTransform(new ScaleTransform(ActualWidth/240,ActualHeight/300));
    DrawPet();Pop();d=null;
 }
 bool walkDuringSpeech;
 void Say(string s,bool keepWalking=false){followWords.Clear();words=s;until=s==""?t:t+2.4;walkDuringSpeech=keepWalking;}
 void React(Mood value,double duration){
    lastHeadClick=double.NegativeInfinity;
    sleep=false;mood=value;begin=t;end=t+duration;until=0;travel=false;walkDuringSpeech=false;
    nextStretch=t+duration+26+random.Next(21);
 }
 void Tap(double x,double y,bool directClick=false){
    bool combo=directClick && y<142 && t<lastHeadClick+TapInterval;
    lastHeadClick=double.NegativeInfinity;
    Active();
    if(sleep){React(Mood.Idle,0);Say(WakeLine());return;}
    if(y<142){
       Bond();pokes=0;React(Mood.Happy,2.2);
       if(directClick)lastHeadClick=t;
       Say(SpeakFor("pet",headCombo:combo));
    }else if(y<210){
       side=x<120?-1:1;
       pokes=(t-lastPoke<TapInterval)?pokes+1:1;lastPoke=t;
       React(pokes>=3?Mood.Mad:Mood.Shy,pokes>=3?2.6:1.8);
       int boost=Taste>=80&&pokes>=2?voice.Next(3):0;
       int hits=pokes+boost;
       Say(SpeakFor(hits>=10?"poke10":hits>=5?"poke5":hits>=3?"poke3":hits==2?"poke2":"poke"));
    }else {Bond();Say(VoiceChat());}
 }
 [StructLayout(LayoutKind.Sequential)] struct Bounds {public int left,top,right,bottom;}
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Bounds b);
 [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder buf,int size);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int a,out Bounds b,int size);
 double Scale {get{return win.Width/240;}}
 bool ReadHost(IntPtr h,out Rect r){
    r=Rect.Empty;
    if((desk!=null&&h==new WindowInteropHelper(desk).Handle)||(songDialog!=null&&h==new WindowInteropHelper(songDialog).Handle)||(hub!=null&&h==new WindowInteropHelper(hub).Handle)||(panel!=null&&h==new WindowInteropHelper(panel).Handle)||h==IntPtr.Zero||h==own||h==GetShellWindow()||!IsWindowVisible(h)||IsIconic(h))return false;
    var name=new StringBuilder(128);GetClassName(h,name,128);
    if(name.ToString()=="WorkerW"||name.ToString()=="Shell_TrayWnd"||name.ToString()=="Progman")return false;
    return ReadFrame(h,out r) && r.Width>=win.Width && r.Height>=90 && r.IntersectsWith(Area);
 }
 bool ReadFrame(IntPtr h,out Rect r){
    r=Rect.Empty;
    Bounds b;
    if(DwmGetWindowAttribute(h,9,out b,16)!=0&&!GetWindowRect(h,out b))return false;
    if(b.right<=b.left||b.bottom<=b.top)return false;
    var m=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
    r=new Rect(m.Transform(new Point(b.left,b.top)),m.Transform(new Point(b.right,b.bottom)));
    return true;
 }
 void Clamp(){
    var r=Area;
    win.Left=BoundOrigin(win.Left,r.Left,r.Right,win.Width);
    if(!gliding)win.Top=BoundOrigin(win.Top,r.Top,r.Bottom,win.Height);
 }
 Point hostOrigin;
 bool CanPerch(Rect r,bool manual=false){
    return (manual || r.Top>=Area.Top+215*Scale) && r.Top<=Area.Bottom-14*Scale &&
           Math.Min(Area.Right,r.Right)-Math.Max(Area.Left,r.Left)>=win.Width;
 }
 bool AttachWindow(IntPtr h,bool manual){
    Rect r;
    if(!ReadHost(h,out r)||Cloaked(h)||!CanPerch(r,manual))return false;
    host=h;hostOrigin=r.Location;
    anchor=(win.Left+win.Width/2-r.Left)/r.Width;
    if(manual)anchor=Limit(anchor,.15,.85);
    FollowWindow(r);
    return true;
 }
 void FollowWindow(Rect r){
    double center=r.Left+anchor*r.Width;
    if(prefs.Multiple)current=Nearest(displays,new Point(center,r.Top));
    double left=Math.Max(Area.Left,r.Left),right=Math.Min(Area.Right,r.Right);
    // Keep the attachment when the frame briefly has too little space at a screen edge.
    double x=right-left>=win.Width?Limit(center-win.Width/2,left,right-win.Width):
                                 BoundOrigin(center-win.Width/2,Area.Left,Area.Right,win.Width);
    double y=Math.Min(r.Top-215*Scale,Area.Bottom-229*Scale);
    if(win.Left!=x)win.Left=x;
    if(win.Top!=y)win.Top=y;
 }
 void SetPose(Pose next){
    bool fromWindow=ManualPeek || gliding;
    gliding=false;restUntil=0;pose=next;roam=false;React(Mood.Idle,0);
    if(next==Pose.Peek){
       if(AttachWindow(lastApp,true))return;
       pose=Pose.Stand;Say(Line("G006"));
    }
    if(fromWindow && pose==Pose.Stand)BeginGlide();
    Clamp();
    if(pose==Pose.Sit)SitAtEdge();
 }
 void Resize(double scale){
    double edgeY=win.Top+215*Scale;
    if(Resting)restOrigin+=new Vector((win.Width-240*scale)/2,win.Height-300*scale);
    win.Left+=(win.Width-240*scale)/2;
    if(!gliding && pose!=Pose.Peek){
       // Keep the feet anchored at normal sizes, the center when zooming past the work area.
       win.Top+=(win.Height-300*scale)*(win.Height>Area.Height||300*scale>Area.Height?.5:1);
    }
    win.Width=240*scale;win.Height=300*scale;
    if(pose==Pose.Peek)PlacePeek(edgeY);
    else {Clamp();if(pose==Pose.Sit)SitAtEdge();}
 }
 static readonly string[] walkOptions={"仅横向","仅纵向","任意方向"};
 Vector walkVector=new Vector(1,0);
 int lastWalkMode=-1,lastWalkPeriod=-1;
 static bool WalkAllowed(bool over,bool pass){return !over||pass;}
 static Vector Heading(int mode,Random rng){
    if(mode==0)return new Vector(1,0);
    if(mode==1)return new Vector(0,1);
    double angle=rng.NextDouble()*Math.PI*2;
    return new Vector(Math.Cos(angle),Math.Sin(angle));
 }
 static Point WalkStep(Point pos,Rect limits,ref Vector v,double dist){
    double x=pos.X+dist*v.X,y=pos.Y+dist*v.Y;
    if(x<limits.Left||x>limits.Right){
       v.X=-v.X;x=x<limits.Left?2*limits.Left-x:2*limits.Right-x;
    }
    if(y<limits.Top||y>limits.Bottom){
       v.Y=-v.Y;y=y<limits.Top?2*limits.Top-y:2*limits.Bottom-y;
    }
    return new Point(Math.Max(limits.Left,Math.Min(x,limits.Right)),Math.Max(limits.Top,Math.Min(y,limits.Bottom)));
 }
 void Walk(double dt){
    int period=WalkPeriod;
    if(lastWalkMode!=prefs.WalkMode||(prefs.WalkMode==2&&lastWalkPeriod!=period)){
       walkVector=Heading(prefs.WalkMode,random);lastWalkMode=prefs.WalkMode;
    }
    lastWalkPeriod=period;
    var area=Area;
    var bounds=new Rect(new Point(area.Left,area.Top),new Point(area.Right-win.Width,area.Bottom-win.Height));
    var oldHeading=walkVector;
    var pos=WalkStep(new Point(win.Left,win.Top),bounds,ref walkVector,dt*48);
    if(oldHeading!=walkVector)WalkLine("wall",true);
    if(walkVector.X!=0)win.Left=pos.X;
    if(walkVector.Y!=0)win.Top=pos.Y;
 }
 // The signed distance must come from the physical cursor, not from the pet moving underneath it.
 static double StrokeDistance(double last,double now,double previousTime,double time,double accumulated){
    return time-previousTime<.22?accumulated+Math.Abs(now-last):0;
 }
 static readonly string[] menuArt={
    "M4 14V5L15 2V12 M4 14A2.6 2.1 0 1 1 3.99 13.99 M15 12A2.6 2.1 0 1 1 14.99 11.99",
    "M2 6Q2 2 6 2H14Q18 2 18 6V11Q18 15 14 15H9L4 18V15Q2 14 2 11Z M6 9V8 M10 11V6 M14 10V7",
    "M10 17C7 14 1 11 2 6C3 1 8 2 10 5C12 2 17 1 18 6C19 11 13 14 10 17Z",
    "M2 5H9 M14 5H18 M2 15H6 M11 15H18 M9 5A2.5 2.5 0 1 1 9 5.01 M6 15A2.5 2.5 0 1 1 6 15.01",
    "M8 4A2 2 0 1 1 8 4.01 M2 4L6 9H14L18 4 M10 9V13L6 18 M10 13L14 18",
    "M2 16H18 M5 12V8Q5 6 8 6H12Q15 6 15 8V12 M3 12H17 M7 3H13",
    "M2 17V4Q2 2 4 2H16Q18 2 18 4V17Z M2 7H18 M6 4.5H7 M10 4.5H11",
    "M10 3A1.6 1.6 0 1 1 10 3.01 M4 10L7 7H11L14 10H17 M10 7L8 12L4 17 M8 12L13 14L15 18",
    "M2 10H18 M10 2V18 M2 10L5 7 M2 10L5 13 M18 10L15 7 M18 10L15 13 M10 2L7 5 M10 2L13 5 M10 18L7 15 M10 18L13 15",
    "M15 14A7.4 7.4 0 0 1 6 3A9 9 0 1 0 15 14Z M12 3H17L12 8H17",
    "M2 10A8 8 0 1 1 2 10.01 M8 6L14 10L8 14Z",
    "M6 3Q10 8 14 3L19 6L16 10L14 9V17H6V9L4 10L1 6Z",
    "M3 8V3H8 M12 3H17V8 M3 12V17H8 M12 17H17V12",
    "M7 3H15L14 5L15 10L17 12H4L6 10L8 5Z M10 12V18",
    "M2 12H6L8 15H12L14 12H18V17H2Z M10 2V10 M6 6L10 10L14 6",
    "M6 4A7.5 7.5 0 1 0 14 4 M10 2V10",
    "M2 10H18 M6 6L2 10L6 14 M14 6L18 10L14 14",
    "M10 2V18 M6 6L10 2L14 6 M6 14L10 18L14 14",
    "M2 2L8 18L10 10L18 8Z M12 12L17 17"
 };
 void MenuIcon(MenuItem item,int index){
    var canvas=new System.Windows.Controls.Canvas{Width=20,Height=20};
    var path=new System.Windows.Shapes.Path{Data=Geometry.Parse(menuArt[index]),Stroke=B(index==15?"B55472":index<4?"6449BB":"786998"),
       StrokeThickness=index<4?1.8:1.55,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
    canvas.Children.Add(path);item.Icon=canvas;
 }
 MenuItem Add(ItemsControl parent,string title,Action act){
    var item=new MenuItem{Header=title,Style=(Style)menu.Resources[typeof(MenuItem)]};
    if(act!=null)item.Click+=delegate{act();};
    parent.Items.Add(item);return item;
 }
 void SetupMenu(){
    menu=ContextMenu=(ContextMenu)System.Windows.Markup.XamlReader.Parse(ArcEngine.Resource("PetMenu.xaml"));
    Add(menu,"Arcaea 音游手账",OpenHub).FontWeight=FontWeights.Bold;
    Add(menu,SongQuestion,OpenSongDialog).FontWeight=FontWeights.Bold;
    Add(menu,"养成手账",OpenBook).FontWeight=FontWeights.Bold;
    Add(menu,DeskTitle,OpenSettings).FontWeight=FontWeights.Bold;
    menu.Items.Add(new Separator());
    Add(menu,"伸个懒腰",delegate{SetPose(Pose.Stand);React(Mood.Stretch,3);});
    var seat=Add(menu,"坐在任务栏上",delegate{SelectRest(Pose.Sit);});
    var edge=Add(menu,"趴在刚才的窗口上",delegate{SelectRest(Pose.Peek);});
    var move=Add(menu,"自由散步",delegate{bool enabled=!roam;SetPose(Pose.Stand);roam=prefs.Wander=enabled;if(enabled)WalkLine("walk",false);if(desk!=null)Flag("wander",enabled);QueuePosition();});
    var walking=Add(menu,"散步方向",null);
    for(int i=0;i<3;i++){
       int j=i;
       var opt=Add(walking,walkOptions[j],delegate{
          prefs.WalkMode=j;
          if(desk!=null)SelectSetting("direction").SelectedIndex=j;
          QueuePosition();
       });
       MenuIcon(opt,i==2?8:16+i);
    }
    walking.Items.Add(new Separator());
    var passMouse=Add(walking,"经过鼠标不停步",delegate{
       prefs.WalkPastMouse=!prefs.WalkPastMouse;
       if(desk!=null)Flag("through",prefs.WalkPastMouse);
       QueuePosition();
    });
    MenuIcon(passMouse,18);
    var nap=Add(menu,"打个盹",Nap);
    Add(menu,"打一首 Arcaea",PlaySong);
    menu.Items.Add(new Separator());
    var wardrobe=Add(menu,"换装",null);
    var names=outfitOptions;
    for(int k=0;k<3;k++){int j=k;Add(wardrobe,names[j],delegate{suit=j;QueuePosition();React(Mood.Happy,1.4);});}
    SetupDisplayMenu();
    var pin=Add(menu,"窗口置顶",delegate{Pin(!win.Topmost);QueuePosition();});
    var hide=Add(menu,"隐藏到托盘",ToggleHidden);
    menu.Items.Add(new Separator());Add(menu,"退出古德",delegate{win.Close();});
    int icon=0;
    foreach(object row in menu.Items)if(row is MenuItem)MenuIcon((MenuItem)row,icon++);
    ((MenuItem)menu.Items[menu.Items.Count-1]).Foreground=B("AB4564");
    menu.Opened+=delegate{Active();
       menu.MaxHeight=Math.Max(130,Area.Height-20);
       walking.InputGestureText=walkOptions[prefs.WalkMode];
       for(int j=0;j<3;j++)((MenuItem)walking.Items[j]).IsChecked=j==prefs.WalkMode;
       passMouse.IsChecked=prefs.WalkPastMouse;
       hide.Visibility=prefs.Tray?Visibility.Visible:Visibility.Collapsed;
       RefreshDisplayMenu();
       move.IsChecked=roam;pin.IsChecked=win.Topmost;nap.Header=sleep?"叫醒古德":"打个盹";
       seat.Header=pose==Pose.Sit?(Resting?"固定坐在任务栏上":"从任务栏上站起来"):"坐在任务栏上";
       edge.Header=pose==Pose.Peek?(Resting?"固定跟随此窗口":"离开窗口"):"趴在刚才的窗口上";
       for(int j=0;j<3;j++)((MenuItem)wardrobe.Items[j]).IsChecked=j==suit;
    };
 }
 void Input(){
    Point start=new Point(),local=new Point();double left=0,top=0;
    double stroke=0,prevX=0,prevTime=-2,cooldown=0;
    MouseDown+=(o,e)=>{
       if(e.ChangedButton!=MouseButton.Left)lastHeadClick=double.NegativeInfinity;
       if(TryTomato(e.ChangedButton,e.GetPosition(this)))e.Handled=true;
    };
    MouseLeftButtonDown+=(o,e)=>{
       Active();local=e.GetPosition(this);start=PointToScreen(local);left=win.Left;top=win.Top;CaptureMouse();
    };
    MouseMove+=(o,e)=>{
       if(!IsMouseCaptured){
          Point p=e.GetPosition(this);
          double x=p.X/Scale,y=p.Y/Scale;
          if(t>=tomatoHit+TomatoStay&&!sleep&&!menu.IsOpen&&mood==Mood.Idle&&t>=cooldown&&y>60&&y<134&&x>36&&x<204){
             double screenX=PointToScreen(p).X*PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.M11/Scale;
             stroke=StrokeDistance(prevX,screenX,prevTime,t,stroke);
             prevTime=t;prevX=screenX;
             if(stroke>76){Tap(x,y);cooldown=t+3;stroke=0;}
          }else stroke=0;
          return;
       }
       var delta=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.Transform(PointToScreen(e.GetPosition(this))-start);
       if(!drag&&delta.Length>4){dragFromWindow=ManualPeek||gliding;gliding=false;drag=true;restUntil=0;pose=Pose.Stand;React(Mood.Idle,0);}
       if(drag){win.Left=left+delta.X;win.Top=top+delta.Y;}
    };
    MouseLeftButtonUp+=delegate{
       if(!IsMouseCaptured)return;
       bool moved=drag;ReleaseMouseCapture();
       if(moved)Say(Line("G005"));else Tap(local.X/Scale,local.Y/Scale,true);
    };
    LostMouseCapture+=delegate{if(drag)EndDrag();drag=false;};
 }
 void Tick(double now){
    double dt=Limit(now-t,0,.1);t=now;
    if(t>=end)mood=Mood.Idle;
    UpdateTomato();
    Point cursor=Mouse.GetPosition(this);
    gx+=(Limit((cursor.X/Scale-122)/140,-1,1)-gx)*Math.Min(1,dt*10);
    gy+=(Limit((cursor.Y/Scale-169)/140,-1,1)-gy)*Math.Min(1,dt*10);
    if(!IsMouseCaptured&&!menu.IsOpen&&t>=followAt){
       followAt=t+.08;
       IntPtr fg=GetForegroundWindow();Rect r;
       if(fg!=lastApp && ReadHost(fg,out r))lastApp=fg;
    }
    if(!IsMouseCaptured&&!menu.IsOpen)UpdateRest();
    UpdateGlide();
    ContinueChat();Everyday();SyncSugarRange();
    bool free=!gliding&&!tomatoIncoming&&!sleep&&!IsMouseCaptured&&!menu.IsOpen&&WalkAllowed(IsMouseOver,roam&&prefs.WalkPastMouse)&&(t>=until||walkDuringSpeech)&&mood==Mood.Idle&&pose==Pose.Stand;
    if(free&&t>nextStretch){React(Mood.Stretch,3);free=false;}
    travel=roam&&free&&(t-walkEpoch)%18<5;
    if(travel){Walk(dt);ProbeRest();}
    InvalidateVisual();
 }
 void Start(bool test){
    InitBook(test);StartMusic();InitVoices();
    prefsPath=Path.Combine(Path.GetDirectoryName(savePath),"desktop.xml");
    if(!test)prefs=DesktopPrefs.Load(prefsPath);
    win=new Window{Title=PetTitle,AllowsTransparency=true,WindowStyle=WindowStyle.None,
       ResizeMode=ResizeMode.NoResize,Background=null,Topmost=prefs.Pinned,ShowInTaskbar=false,ShowActivated=false,
       Content=this,Opacity=test?0:1,Width=216,Height=270,Left=Area.Right-240,Top=Area.Bottom-280};
    Cursor=Cursors.Hand;SetupMenu();Input();
    var clock=Stopwatch.StartNew();
    timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(33)};
    win.SourceInitialized+=delegate{InitDesktop();};
    win.ContentRendered+=delegate{DesktopReady();};
    timer.Tick+=delegate{
       if(DesktopTick(clock.Elapsed.TotalSeconds))return;
       Tick(clock.Elapsed.TotalSeconds);
       if(FlushPetStamps())FitSongDialog();
       if(response=="DOWN"&&t>=musicEnd){response="";sleep=false;}
       if(test&&t>.25){
          timer.Stop();
          try{Test();} catch(Exception ex){File.WriteAllText("error.txt",ex.ToString());Environment.ExitCode=1;}
          // The isolated --test process has finished writing its results and has no live tray or profile.
          Environment.Exit(Environment.ExitCode);
       }
    };
    win.Closed+=delegate{finishing=true;timer.Stop();ClearTray();if(!testing){SavePrefs();Keep();}};
    Active();InitGreeting();timer.Start();new Application().Run(win);
 }
 [STAThread] static void Main(string[] args){
    bool test=args.Length>0&&args[0]=="--test";
    try{
       RunOne(test);
    }
    catch(Exception ex){Environment.ExitCode=1;if(test)File.WriteAllText("error.txt",ex.ToString());else MessageBox.Show(ex.Message,"古德");}
 }
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
 void Test(){
    Check(InputHitTest(new Point(2,2))==null && InputHitTest(new Point(108,140))!=null,"透明区域测试");
    Tap(120,95);Check(mood==Mood.Happy,"摸头");
    Tap(82,178);Check(mood==Mood.Shy&&side==-1,"戳脸");
    Tap(82,178);Tap(82,178);Check(mood==Mood.Mad,"生气");
    sleep=true;Tap(80,100);Check(!sleep,"唤醒");
    SetPose(Pose.Sit);Check(pose==Pose.Sit&&win.Top+263*Scale<=Area.Bottom+1,"坐姿");
    Resize(.62);Resize(1.22);Resize(.9);
    var target=new Window{Title="古德窗口定位测试",Left=90,Top=300,Width=560,Height=260,
       ShowInTaskbar=false,ShowActivated=false,Opacity=0,WindowStartupLocation=WindowStartupLocation.Manual};
    target.Show();
    lastApp=new WindowInteropHelper(target).Handle;
    SetPose(Pose.Peek);Check(pose==Pose.Peek,"趴窗");
    try{TestRest(target);}finally{if(target.IsVisible)target.Close();}
    SetPose(Pose.Stand);
    React(Mood.Stretch,3);Tick(t+3.2);Check(mood==Mood.Idle,"动作恢复");
    TestVoices();TestTomato();TestWalkMenu();TestDesktop();TestSongDialog();
    TestCare();
    File.WriteAllText("passed.txt","OK");
 }
 void CaptureMenu(FrameworkElement view,string file){
    view.UpdateLayout();
    var bmp=new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth*1.5),(int)Math.Ceiling(view.ActualHeight*1.5),144,144,PixelFormats.Pbgra32);
    bmp.Render(view);SavePng(bmp,file);
 }
 void TestWalkMenu(){
    var rng=new Random(401);
    Rect limits=new Rect(-300,-100,800,540);
    for(int mode=0;mode<3;mode++){
       var pos=new Point(499,439);var v=Heading(mode,rng);
       for(int i=0;i<500;i++){
          var next=WalkStep(pos,limits,ref v,3.97);
          Check(limits.Contains(next)&&Math.Abs(v.Length-1)<.001,"越界或速度异常");
          Check(mode!=0||next.Y==pos.Y,"水平散步");Check(mode!=1||next.X==pos.X,"垂直散步");
          Check(mode!=2||next.X!=pos.X&&next.Y!=pos.Y,"任意方向散步");pos=next;
       }
    }
    Check(WalkAllowed(true,true)&&!WalkAllowed(true,false)&&WalkAllowed(false,false),"鼠标悬停");
    Check(StrokeDistance(40,40,1,1.1,0)==0&&StrokeDistance(40,121,1,1.1,0)>76,"摸头与鼠标静止");
    menu.PlacementTarget=this;menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Center;
    menu.IsOpen=true;menu.UpdateLayout();
    var row=(MenuItem)menu.Items[9];
    Check((string)row.Header=="散步方向"&&menu.Items.Count==19,"菜单结构");
    row.IsSubmenuOpen=true;menu.UpdateLayout();
    CaptureMenu((FrameworkElement)menu.Template.FindName("card",menu),"menu.png");
    CaptureMenu((FrameworkElement)row.Template.FindName("flyout",row),"directions.png");
    row.IsSubmenuOpen=false;TestDisplayMenu();menu.IsOpen=false;
    for(int i=2;i>=0;i--){
       ((MenuItem)row.Items[i]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
       Check(prefs.WalkMode==i,"方向菜单");
    }
    var pass=(MenuItem)row.Items[4];
    pass.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));Check(!prefs.WalkPastMouse,"鼠标菜单");
    pass.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));Check(prefs.WalkPastMouse,"鼠标开关恢复");
 }
 static void SavePng(BitmapSource bmp,string path){
    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
    using(var f=File.Create(path))encoder.Save(f);
 }
}


