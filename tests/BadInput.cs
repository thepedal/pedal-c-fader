using System; using System.Collections.Generic; using System.IO; using System.Linq;
using WDE.PedalCFader; using Buzz.MachineInterface; using BuzzGUI.Interfaces;
class Host : IBuzzMachineHost { public IMachine Machine=>null; public MasterInfo MasterInfo{get;}=new MasterInfo(); public int InputChannelCount{get;set;} public int OutputChannelCount{get;set;} }
// Bad-input and safety-net tests for Pedal C-fader (v1.0.1). Run: tests/run.sh
// Modes: bad (default), net, cpu, dump <file> (raw output of normal-audio runs, for comparing versions).
static class H {
  const int SR=44100, N=256;
  // deterministic test signal per pin
  static float Sig(int pin,long i)=> (float)(12000*Math.Sin(2*Math.PI*(110*(pin+1))*i/SR) + 3000*Math.Sin(i*0.37*(pin+2)));
  // run: badPin receives `bad` values over [badStart,badStart+badLen); fade moves at fadeAt
  static (float[] L,float[] R) Run(int secs,int channels,int fade0,int fade1,long fadeAt,int inertia,int curve,int badPin,float bad,long badStart,long badLen,int pinsConnected=6){
    var m=new PedalCFaderMachine(new Host()); m.Inertia=inertia; m.Channels=channels; m.Curve=curve; m.Fade=fade0;
    long total=(long)secs*SR; var L=new float[total]; var R=new float[total]; var outb=new Sample[N];
    var ins=new List<Sample[]>(); for(int p=0;p<6;p++) ins.Add(p<pinsConnected?new Sample[N]:null);
    for(long pos=0;pos<total;pos+=N){
      if(fadeAt>=0 && pos<=fadeAt && fadeAt<pos+N) m.Fade=fade1;
      for(int p=0;p<pinsConnected;p++) for(int s=0;s<N;s++){ long i=pos+s; float v=Sig(p,i);
        if(p==badPin && i>=badStart && i<badStart+badLen) v=bad; ins[p][s].L=v; ins[p][s].R=-v; }
      Array.Clear(outb); m.Work(new List<Sample[]>{outb},ins,N,WorkModes.WM_WRITE);
      for(int s=0;s<N && pos+s<total;s++){L[pos+s]=outb[s].L;R[pos+s]=outb[s].R;}
    }
    return (L,R);
  }
  static int NonFinite(float[] a,float[] b)=>a.Count(x=>!float.IsFinite(x))+b.Count(x=>!float.IsFinite(x));
  static float MaxDiffAfter(float[] a,float[] b,long from){ float d=0; for(long i=from;i<a.Length;i++){ float e=Math.Abs(a[i]-b[i]); if(!(e<=d)) d=float.IsFinite(e)?e:float.PositiveInfinity; } return d; }
  static void Main(string[] args){
    string mode=args.Length>0?args[0]:"bad";
    if(mode=="dump"){ // normal-audio runs for bit-identity across versions
      using var w=new BinaryWriter(File.Create(args[1]));
      foreach(var c in new[]{(2,0,240,0),(3,0,120,16),(3,60,240,40),(4,240,0,0),(6,48,192,100),(5,30,210,16)})
        foreach(int curve in new[]{0,1}){ var r=Run(4,c.Item1,c.Item2,c.Item3,SR,c.Item4,curve,-1,0,0,0); foreach(var x in r.L) w.Write(x); foreach(var x in r.R) w.Write(x); }
      // loud but legal input (+40 dBFS) must not be touched
      var big=Run(2,3,60,60,-1,16,0,0,32768f*100f,SR/2,SR/4); foreach(var x in big.L) w.Write(x);
      return; }
    if(mode=="net"){ // inject NaN into gain state by reflection; output must stay finite and match clean after
      var m=new PedalCFaderMachine(new Host()); m.Inertia=64; m.Channels=3; m.Fade=0;
      var core=(FaderCore)typeof(PedalCFaderMachine).GetField("core",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(m);
      var cur=(float[])typeof(FaderCore).GetField("_cur",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(core);
      var outb=new Sample[N]; var ins=new List<Sample[]>{new Sample[N],new Sample[N],new Sample[N],null,null,null};
      for(int p=0;p<3;p++) for(int s=0;s<N;s++){ins[p][s].L=1000;ins[p][s].R=1000;}
      m.Work(new List<Sample[]>{outb},ins,N,WorkModes.WM_WRITE); m.Fade=120; m.Work(new List<Sample[]>{outb},ins,N,WorkModes.WM_WRITE);
      cur[0]=float.NaN; int nf=0; for(int k=0;k<4;k++){ m.Work(new List<Sample[]>{outb},ins,N,WorkModes.WM_WRITE); nf+=outb.Count(x=>!float.IsFinite(x.L)); }
      Console.WriteLine($"safety net: non-finite output samples after injection = {nf} (expect 0), final out = {outb[N-1].L} (B alone = 1000), rampLeft={core.RampLeft}");
      return; }
    if(mode=="cpu"){ var sw=System.Diagnostics.Stopwatch.StartNew(); for(int k=0;k<5;k++) Run(10,6,0,240,SR,40,1,-1,0,0,0); sw.Stop();
      Console.WriteLine($"cpu: {sw.Elapsed.TotalMilliseconds*1e6/(5.0*10*SR):F1} ns/sample (6 pins connected, incl. harness)"); return; }
    var cases=new (string name,float v,long len)[]{("1 NaN",float.NaN,1),("1 +Inf",float.PositiveInfinity,1),("1 -Inf",float.NegativeInfinity,1),("1e30",1e30f,1),("0.1 s NaN",float.NaN,SR/10),("1 s NaN",float.NaN,SR)};
    // scenarios: bad on the heard pin; bad on a pin that is fading out; bad on an unused pin during a ramp; bad on a silent in-range pin mid-ramp
    var scen=new (string name,int ch,int f0,int f1,long fadeAt,int inertia,int pin)[]{
      ("heard pin A, fade=A",3,0,0,-1,16,0),
      ("pin A fading out A->B",3,0,120,SR-2000,64,0),
      ("pin C (gain 0) while A->B ramps",3,0,120,SR-2000,64,2),
      ("unused pin E (Channels 3)",3,0,120,SR-2000,64,4),
      ("Inertia None, pin B at 50%",2,120,120,-1,0,1)};
    int fails=0;
    foreach(var sc in scen){ var clean=Run(4,sc.ch,sc.f0,sc.f1,sc.fadeAt,sc.inertia,0,-1,0,0,0);
      foreach(var cs in cases){ var r=Run(4,sc.ch,sc.f0,sc.f1,sc.fadeAt,sc.inertia,0,sc.pin,cs.v,SR,cs.len);
        int nf=NonFinite(r.L,r.R); float d=MaxDiffAfter(r.L,clean.L,SR+cs.len); float peak=r.L.Max(x=>float.IsFinite(x)?Math.Abs(x):0);
        bool ok= nf==0 && d==0f && peak<=32768f*1024f*1.0001f; if(!ok) fails++;
        Console.WriteLine($"{(ok?"ok  ":"FAIL")} {sc.name,-34} {cs.name,-10} nonfinite={nf,6} diffAfter={d,-10} peak={peak:G3}"); } }
    Console.WriteLine(fails==0?"ALL PASS":fails+" FAIL");
  }
}
