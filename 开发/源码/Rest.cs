using System;
using System.Windows;
using System.Runtime.InteropServices;

partial class Good {
    delegate bool WindowVisitor(IntPtr hwnd,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowVisitor visit,IntPtr data);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]
    static extern int ReadCloak(IntPtr hwnd,int attribute,out int value,int size);

    double walkEpoch,restUntil,probeAt;
    Point restOrigin;
    Pose passedPose;
    IntPtr passedWindow;
    int passedPeriod=-1;
    bool Resting {get{return restUntil>0;}}
    bool ManualPeek {get{return pose==Pose.Peek && !Resting;}}
    bool gliding,dragFromWindow;
    double glideStart,glideDistance,glideDuration;

    void PlacePeek(double edgeY){
        win.Left=BoundOrigin(win.Left,Area.Left,Area.Right,win.Width);
        double top=Math.Min(edgeY-215*Scale,Area.Bottom-229*Scale);
        win.Top=ManualPeek?top:Math.Max(Area.Top,top);
    }
    void BeginGlide(){
        glideDistance=Area.Top-win.Top;
        gliding=glideDistance>0;
        if(!gliding)return;
        glideStart=t;
        glideDuration=.65+.75*Math.Min(1,glideDistance/(215*Scale));
    }
    void UpdateGlide(){
        if(!gliding)return;
        double u=Limit((t-glideStart)/glideDuration,0,1);
        // Ease in and out on the same vertical line, ending exactly at the work area.
        win.Top=Area.Top-glideDistance*(1-u)*(1-u)*(1+2*u);
        if(u>=1){gliding=false;QueuePosition();}
    }

    int WalkPeriod {get{return (int)((t-walkEpoch)/18);}}

    void SelectRest(Pose choice){
        // A manual selection can pin the current stop without picking a different window.
        if(Resting && choice==pose){
            restUntil=0;roam=false;travel=false;
        }else SetPose(choice==pose?Pose.Stand:choice);
        if(pose!=Pose.Stand)WalkLine(pose==Pose.Peek?"peek":"sit",false);
        prefs.Wander=false;
        if(desk!=null)Flag("wander",false);
        QueuePosition();
    }

    static bool Cloaked(IntPtr h){
        int flags;
        return ReadCloak(h,14,out flags,4)==0 && flags!=0;
    }
    bool NearWindow(Rect frame,double x,double feet){
        return Math.Abs(frame.Top-feet)<=22*Scale && frame.Top>=Area.Top+215*Scale
            && frame.Top<=Area.Bottom-14*Scale
            && x-win.Width/2>=frame.Left && x+win.Width/2<=frame.Right;
    }
    IntPtr WindowAtFeet(double x,double feet){
        IntPtr found=IntPtr.Zero;
        // Z order: do not pick the edge of a window covered by another window.
        EnumWindows(delegate(IntPtr h,IntPtr data){
            if(h==own || !IsWindowVisible(h) || IsIconic(h) || (testing?h!=lastApp:OwnWindow(h)))return true;
            Rect frame;
            bool usable=ReadHost(h,out frame);
            if(frame.IsEmpty || x<frame.Left || x>frame.Right ||
               frame.Top>feet+22*Scale || frame.Bottom<feet-22*Scale || Cloaked(h))return true;
            if(usable && (GetWindowLong(h,-20)&0x80)==0 && NearWindow(frame,x,feet))found=h;
            return false;
        },IntPtr.Zero);
        return found;
    }
    void ProbeRest(){
        if(t<probeAt)return;
        probeAt=t+.15;
        double feet=win.Top+295*Scale;
        IntPtr h=WindowAtFeet(win.Left+win.Width/2,feet);
        bool bar=current.Bounds.Bottom>Area.Bottom && Area.Bottom-feet<=30*Scale;
        ConsiderRest(h!=IntPtr.Zero?Pose.Peek:bar?Pose.Sit:Pose.Stand,h);
    }
    void ConsiderRest(Pose choice,IntPtr h){
        // Roll once on approach, even for a long horizontal pass along an edge.
        if(passedPose==choice && passedWindow==h && passedPeriod==WalkPeriod)return;
        passedPose=choice;passedWindow=h;passedPeriod=WalkPeriod;
        if(choice==Pose.Stand || random.Next(2)==0)return;
        restOrigin=new Point(win.Left,win.Top);
        if(choice==Pose.Peek){
            if(!AttachWindow(h,false))return;
        }else SitAtEdge();
        pose=choice;travel=false;
        restUntil=t+random.Next(10,31);
        WalkLine(choice==Pose.Peek?"peek":"sit",true);
    }
    void ResumeWalk(){
        win.Left=restOrigin.X;win.Top=restOrigin.Y;Clamp();
        pose=Pose.Stand;restUntil=0;
        walkEpoch=t;lastWalkPeriod=-1;
        nextStretch=Math.Max(nextStretch,t+5.1);
        // Skip this same edge on departure, but allow a different stop along the route.
        probeAt=t+.35;
        passedPeriod=0;
    }
    void UpdateRest(){
        if(Resting && t>=restUntil){ResumeWalk();return;}
        if(pose!=Pose.Peek)return;
        bool gone=!IsWindowVisible(host)||IsIconic(host);
        Rect frame;
        if(!Resting){
            if(gone){
                SetPose(Pose.Stand);WalkLine("fall",true);QueuePosition();
            }else if(ReadFrame(host,out frame))FollowWindow(frame);
            return;
        }
        // Compare the window to its landing position before moving the pet.
        if(gone || Cloaked(host) || !ReadFrame(host,out frame) ||
           frame.Location!=hostOrigin || !CanPerch(frame)){
            ResumeWalk();WalkLine("fall",true);
        }
    }

    void CheckGlide(double from,double x){
        Check(gliding && pose==Pose.Stand && !roam && from<Area.Top &&
              Math.Abs(win.Top-from)<1,"离窗从屏幕外原位起飘");
        double start=glideStart,seconds=glideDuration,previous=from;
        for(int step=1;step<=8;step++){
            t=start+seconds*step/8;UpdateGlide();
            Check(win.Top>=previous && win.Top<=Area.Top+.01 && Math.Abs(win.Left-x)<1,
                  "飘落方向和边界");
            if(step==4)Check(Math.Abs(win.Top-(from+Area.Top)/2)<1,"平滑飘落中点");
            previous=win.Top;
        }
        t=start+seconds+.05;UpdateGlide();
        Check(!gliding && Math.Abs(win.Top-Area.Top)<.01,"落在工作区上边缘");
    }

    void TestRest(Window target){
        IntPtr testWindow=lastApp;
        var rng=random;random=new Random(719);
        double start=t,prev=win.Top;
        double left=win.Left;
        target.Topmost=true;target.Top+=40;target.Left+=30;
        t+=60;UpdateRest();
        Check(!Resting && !roam && pose==Pose.Peek && Math.Abs(win.Top-prev-40)<2 &&
              Math.Abs(win.Left-left-30)<2,"手动趴窗持续跟随");
        target.Top=12;UpdateRest();
        Rect high;Check(ReadHost(testWindow,out high),"高位测试窗口");
        Check(ManualPeek && win.Top<Area.Top && Math.Abs(win.Top+215*Scale-high.Top)<1,
              "窗口贴顶时越过屏幕上沿保持吸附");
        Check(!CanPerch(high) && CanPerch(high,true),"只放开手动趴窗的高度限制");
        Rect actual;
        Check(ReadFrame(own,out actual) && actual.Top<Area.Top &&
              Math.Abs(actual.Top+215*Scale-high.Top)<2,"实际桌宠窗口能越过屏幕上沿");
        var outside=new DesktopPrefs();CapturePrefs(outside);
        Check(outside.Y==0,"不保存屏外站立位置");
        foreach(double size in new[]{.62,1.22,.9}){
            Resize(size);
            Check(Math.Abs(win.Top+215*Scale-high.Top)<1,"缩放仍然贴住窗口");
        }
        double from=win.Top,x=win.Left;
        SetupTray();
        trayIcon.ContextMenuStrip.Items[1].PerformClick();
        ClearTray();
        CheckGlide(from,x);
        SelectRest(Pose.Peek);
        Check(ManualPeek && !gliding && Math.Abs(win.Top+215*Scale-high.Top)<1,"直接选择高位窗口");
        from=win.Top;x=win.Left;
        target.WindowState=WindowState.Minimized;UpdateRest();
        CheckGlide(from,x);
        target.WindowState=WindowState.Normal;target.Top=12;target.UpdateLayout();
        SelectRest(Pose.Peek);Check(ManualPeek,"窗口还原后重新吸附");
        SelectRest(Pose.Peek);Check(gliding,"再次飘落");
        t+=.2;UpdateGlide();SelectRest(Pose.Peek);
        Check(!gliding && ManualPeek,"飘落中重新吸附时停止旧动画");
        target.Top=340;UpdateRest();
        Check(Math.Abs(win.Top-prev-40)<2,"回到可见区域后重新贴合");
        SelectRest(Pose.Peek);
        Check(!gliding && !roam && !travel && pose==Pose.Stand,"在屏内离开窗口无需飘落");
        SelectRest(Pose.Peek);Check(pose==Pose.Peek,"手动再次趴窗");
        target.WindowState=WindowState.Minimized;UpdateRest();
        Check(!roam && !travel && pose==Pose.Stand,"手动趴窗最小化后站立");
        target.WindowState=WindowState.Normal;target.Top=340;target.UpdateLayout();
        SelectRest(Pose.Sit);prev=win.Top;t+=60;UpdateRest();
        Check(!Resting && !roam && pose==Pose.Sit && win.Top==prev,"手动坐姿保持原位");
        SetPose(Pose.Stand);roam=prefs.Wander=true;
        Rect originalBounds=current.Bounds;
        current.Bounds=new Rect(Area.Left,Area.Top,Area.Width,Area.Height+48);
        Corner();probeAt=0;ProbeRest();
        Check(passedPose==Pose.Sit,"经过任务栏上沿");
        if(Resting)ResumeWalk();
        win.Top-=70;probeAt=0;ProbeRest();
        Check(passedPose==Pose.Stand && !Resting,"远离任务栏");
        current.Bounds=originalBounds;
        int stops=0;double shortest=31,longest=0;
        for(int i=0;i<240;i++){
            ConsiderRest(Pose.Stand,IntPtr.Zero);
            ConsiderRest(Pose.Sit,IntPtr.Zero);
            if(!Resting){
                for(int j=0;j<30;j++)ConsiderRest(Pose.Sit,IntPtr.Zero);
                Check(!Resting,"同一次经过只抽一次");continue;
            }
            stops++;
            shortest=Math.Min(shortest,restUntil-t);longest=Math.Max(longest,restUntil-t);
            Check(roam && !travel && pose==Pose.Sit && restUntil>=t+10 && restUntil<=t+30,"任务栏自动休息");
            ResumeWalk();
        }
        Check(stops>0 && stops<240 && shortest<=10.01 && longest>=29.99,"随机跳过和时长边界");
        Rect frame;Check(ReadHost(lastApp,out frame),"测试窗口");
        win.Left=frame.Left+(frame.Width-win.Width)/2;win.Top=frame.Top-295*Scale;
        Check(WindowAtFeet(win.Left+win.Width/2,frame.Top)==lastApp &&
              WindowAtFeet(win.Left+win.Width/2,frame.Top+60)==IntPtr.Zero,"窗口上沿检测");
        for(int i=0;i<20&&!Resting;i++){passedPeriod=-1;probeAt=0;ProbeRest();}
        Check(pose==Pose.Peek && Resting,"路过时自动趴窗");
        var saved=new DesktopPrefs();CapturePrefs(saved);
        Check(Math.Abs(saved.Y+Area.Top-restOrigin.Y)<1,"保存散步原位置");
        t=restUntil-.2;UpdateRest();
        Check(Resting && pose==Pose.Peek,"窗口静止时保持临时趴窗");
        var origin=restOrigin;bool pass=prefs.WalkPastMouse;prefs.WalkPastMouse=true;
        Tick(restUntil+.01);
        Check(!Resting && roam && travel && pose==Pose.Stand &&
              (new Point(win.Left,win.Top)-origin).Length>0,"计时结束立即继续散步");
        for(int axis=0;axis<3;axis++){
            for(int i=0;i<20&&!Resting;i++){passedPeriod=-1;ConsiderRest(Pose.Peek,testWindow);}
            Check(Resting && roam,"临时趴窗准备");
            origin=restOrigin;
            if(axis==0)target.Left+=32;
            else if(axis==1)target.Top-=20;
            else target.WindowState=WindowState.Minimized;
            Tick(t+.04);
            double distance=(new Point(win.Left,win.Top)-origin).Length;
            Check(!Resting && roam && travel && pose==Pose.Stand && distance>0 && distance<6,
                  "拖动或最小化后当帧恢复行走 "+axis);
        }
        target.WindowState=WindowState.Normal;target.UpdateLayout();
        var other=new Window{Left=target.Left,Top=target.Top,Width=target.Width,Height=target.Height,
            ShowInTaskbar=false,ShowActivated=false,Opacity=0,WindowStartupLocation=WindowStartupLocation.Manual};
        other.Show();
        IntPtr otherHandle=new System.Windows.Interop.WindowInteropHelper(other).Handle;
        for(int i=0;i<20&&!Resting;i++){passedPeriod=-1;ConsiderRest(Pose.Peek,otherHandle);}
        other.Close();Check(Resting,"关闭临时趴窗目标");Tick(t+.04);
        Check(!Resting && roam && travel && pose==Pose.Stand,"临时趴窗关闭后立即行走");
        prefs.WalkPastMouse=pass;
        for(int i=0;i<20&&!Resting;i++){passedPeriod=-1;ConsiderRest(Pose.Sit,IntPtr.Zero);}
        Check(Resting,"临时坐姿");Resize(.62);Resize(.9);Check(Resting,"调大小保留计时");
        SelectRest(Pose.Sit);prev=win.Top;t+=60;UpdateRest();
        Check(!Resting && !roam && !prefs.Wander && pose==Pose.Sit && win.Top==prev,"固定当前临时坐姿");
        SetPose(Pose.Stand);roam=prefs.Wander=true;
        for(int i=0;i<20&&!Resting;i++){passedPeriod=-1;ConsiderRest(Pose.Peek,testWindow);}
        Check(Resting,"再次趴窗");
        SelectRest(Pose.Peek);prev=win.Top;target.Top+=15;t+=60;UpdateRest();
        Check(!Resting && !roam && pose==Pose.Peek && Math.Abs(win.Top-prev-15)<2,"临时转手动后跟随原窗口");
        target.Top=60;UpdateRest();from=win.Top;x=win.Left;
        target.Close();UpdateRest();
        Check(!Resting && !roam && !travel && pose==Pose.Stand,"手动趴窗关闭后站立");
        CheckGlide(from,x);
        t=start;random=rng;walkEpoch=probeAt=followAt=0;passedPeriod=-1;
        prefs.Wander=false;travel=roam=false;
    }
}
