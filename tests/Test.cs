using System; using System.IO; using System.Diagnostics; using SampCheck;
class T {
  static int fails=0;
  static void Ok(bool c,string s){ Console.WriteLine((c?"ok   ":"FAIL ")+s); if(!c) fails++; }
  static unsafe float[] Run(Engine e,int frames,int rate){ var o=new float[frames*2]; int i=0; while(i<frames){int n=Math.Min(480,frames-i); fixed(float* p=&o[i*2]) e.Render(p,n,rate); i+=n;} var m=new float[frames]; for(int k=0;k<frames;k++)m[k]=o[k*2]; return m; }
  static double Amp(float[] x,int a,int n,double f,int R){double s=0,c=0,W=0;for(int i=0;i<n;i++){double w=.5-.5*Math.Cos(2*Math.PI*i/n);W+=w;s+=x[a+i]*w*Math.Sin(2*Math.PI*f*i/R);c+=x[a+i]*w*Math.Cos(2*Math.PI*f*i/R);}return 2*Math.Sqrt(s*s+c*c)/W;}
  static double Db(double v){return 20*Math.Log10(Math.Max(v,1e-9));}
  static int Main(string[] a){
    string d=a[0]; int R=48000; string part=a[1]; if(part=="make"){Sounds.WriteAll(d);return 0;} Engine en; float[] y;
    if(part=="files"){
    foreach(int bits in new[]{8,16,24,32,-32,-64}) foreach(int ch in new[]{1,2}){
      int n=100; string f=Path.Combine(d,"format"+bits+"-"+ch+".wav"); Func<int,double> tone=i=>.8*Math.Sin(i/5.0);
      Sounds.Write(f,48000,ch,Math.Abs(bits),bits<0,Sounds.Fill(n*ch,i=>tone(i/ch)*(ch==1?1:i%2==0?1:.5)),-1,-1);
      var w=Wave.Load(f); double worst=0; for(int i=0;i<w.Data.Length;i++) worst=Math.Max(worst,Math.Abs(w.Data[i]-tone(i)*(ch==1?1:.75)));
      Ok(w.Data.Length==n&&w.Rate==48000&&!w.HasLoop&&worst<(bits==8?.02:.0001),Math.Abs(bits)+"-bit "+(bits<0?"float":"PCM")+", "+ch+" channel(s)");}
    var l=Wave.Load(Path.Combine(d,"attack-loop.wav")); Ok(l.LoopStart==Sounds.LoopStart&&l.LoopEnd==Sounds.LoopEnd&&l.Root==60,"loop points and root note");
    }
    if(part=="tone"){
    Func<string,Join,int,float[]> play=(n,j,note)=>{var e=new Engine();e.Env.A=0;e.Env.D=0;e.Env.S=1;e.Volume=.5f;e.Join=j;e.Wave=Wave.Load(Path.Combine(d,""+n+".wav"));e.NoteOn(note,1);return Run(e,R,R);};
    foreach(Join j in Enum.GetValues(typeof(Join))) foreach(var n in new[]{"sine-4","pulse50-4","pulse50-128"}){
      var x=play(n,j,60); double f=(n.EndsWith("-4")?261.75:261.625),h=Amp(x,8000,32000,f,R);
      Console.WriteLine("  {0,-9}{1,-12} h1 {2:0.000}  h3 {3:0.0} dB  h5 {4:0.0} dB",j,n,h,Db(Amp(x,8000,32000,3*f,R)/h),Db(Amp(x,8000,32000,5*f,R)/h));}
    var s4=play("sine-4",Join.Smooth,60); Ok(Db(Amp(s4,8000,32000,3*261.75,R)/Amp(s4,8000,32000,261.75,R))<-60,"sine-4 smooth is a clean sine");
    var hi=play("pulse50-128",Join.Smooth,84); double f8=261.625*4,worst=-200; for(double q=100;q<20000;q+=37){double nr=Math.Round(q/f8)*f8; if(Math.Abs(q-nr)>60)worst=Math.Max(worst,Db(Amp(hi,8000,16000,q,R)/Amp(hi,8000,16000,f8,R)));} Console.WriteLine("  C6 smooth worst off-key {0:0.0} dB",worst); Ok(worst<-55,"no audible fold-back two octaves up");
    }
    if(part=="env"){
    en=new Engine();en.Volume=.5f;en.Wave=Wave.Load(Path.Combine(d,"pulse50-128.wav"));en.Join=Join.Steps;en.Env.A=.1;en.Env.D=.2;en.Env.S=.5;en.Env.R=.1;
    en.NoteOn(60,1);y=Run(en,R/2,R);en.NoteOff(60);var z=Run(en,R/2,R);
    Func<float[],double,double> pk=(q,t)=>{double mx=0;for(int j2=(int)(t*R);j2<(int)(t*R)+300;j2++)mx=Math.Max(mx,Math.Abs(q[j2]));return mx/.5/(127/128.0);};
    Console.WriteLine("  env .05:{0:0.00} .10:{1:0.00} .2:{2:0.00} .4:{3:0.00} rel .05:{4:0.00} .15:{5:0.00}",pk(y,.05),pk(y,.097),pk(y,.2),pk(y,.4),pk(z,.05),pk(z,.15));
    Ok(Math.Abs(pk(y,.05)-.55)<.06&&pk(y,.097)>.97&&Math.Abs(pk(y,.2)-.75)<.03&&Math.Abs(pk(y,.4)-.5)<.01&&Math.Abs(pk(z,.05)-.25)<.03&&pk(z,.15)==0&&en.VoiceCount==0,"ADSR levels and voice ends");
    // a 10 s curved decay falls 6 dB/s
    en=new Engine();en.Wave=Wave.Load(Path.Combine(d,"sine-128.wav"));en.Env.A=0;en.Env.D=10;en.Env.S=0;en.Env.Curved=true;en.NoteOn(60,1);y=Run(en,R*3,R);double q1=Db(pk(y,1)),q2=Db(pk(y,2));Console.WriteLine("  curved 10 s decay: {0:0.0} dB per second",q1-q2);Ok(Math.Abs(q1-q2-6)<.3,"curved decay rate");
    }
    if(part=="midi"){
    // one-shot ends, midi, pedal
    en=new Engine();en.Env.S=1;en.UseLoop=false;en.Wave=Wave.Load(Path.Combine(d,"attack-loop.wav"));en.NoteOn(60,1);Run(en,R/2,R);Ok(en.VoiceCount==0,"loop off: plays once and stops");en.NoteOff(60);
    en.UseLoop=true;var m=new MidiIn(en);m.Channel=2;m.Handle(0x643C90);Ok(!en.IsDown(60),"midi channel filter");m.Handle(0x643C91);Ok(en.IsDown(60),"midi note on");m.Handle(0x7F40B1);m.Handle(0x003C91);Run(en,R/2,R);Ok(en.VoiceCount==1,"pedal holds");m.Handle(0x0040B1);Run(en,R/2,R);Ok(en.VoiceCount==0,"pedal release");
    }
    if(part=="fuzz"){
    // bad files
    var rnd=new Random(1);byte[] good=File.ReadAllBytes(Path.Combine(d,"attack-loop.wav"));int bad=0,odd=0;string tmp=Path.Combine(d,"fuzz.wav");
    for(int i=0;i<3000;i++){var b=(byte[])good.Clone();for(int k=0;k<6;k++)b[rnd.Next(130)]=(byte)rnd.Next(256);if(i%3==0)Array.Resize(ref b,rnd.Next(b.Length));File.WriteAllBytes(tmp,b);try{var w=Wave.Load(tmp);var e=new Engine{Wave=w};e.Env.S=1;e.NoteOn(60,1);Run(e,64,R);}catch(InvalidDataException){bad++;}catch(Exception ex){odd++;if(odd<4)Console.WriteLine(ex);}}
    Ok(odd==0,"3000 corrupted files: "+bad+" rejected cleanly, "+odd+" crashes");
    }
    if(part=="speed"){
    // speed
    foreach(int note in new[]{60,96}){en=new Engine();en.Env.S=1;en.Wave=Wave.Load(Path.Combine(d,"pulse50-128.wav"));for(int i=0;i<16;i++)en.NoteOn(note-i,1);Run(en,4800,R);var t=Stopwatch.StartNew();Run(en,R,R);Console.WriteLine("  16 voices from {0}: {1:0}% of one core",Wave.NoteName(note),t.ElapsedMilliseconds/10.0);}
    }
    return fails;
  }}
