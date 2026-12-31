using System; using System.IO; using System.Diagnostics; using SampCheck;
class T {
  static int fails=0;
  static void Ok(bool c,string s){ Console.WriteLine((c?"ok   ":"FAIL ")+s); if(!c) fails++; }
  static float[] Run(Engine e,int frames,int rate){float[] r;return Run(e,frames,rate,out r);}
  static unsafe float[] Run(Engine e,int frames,int rate,out float[] right){ var o=new float[frames*2]; int i=0; while(i<frames){int n=Math.Min(480,frames-i); fixed(float* p=&o[i*2]) e.Render(p,n,rate); i+=n;} var m=new float[frames]; right=new float[frames]; for(int k=0;k<frames;k++){m[k]=o[k*2];right[k]=o[k*2+1];} return m; }
  static double Amp(float[] x,int a,int n,double f,int R){double s=0,c=0,W=0;for(int i=0;i<n;i++){double w=.5-.5*Math.Cos(2*Math.PI*i/n);W+=w;s+=x[a+i]*w*Math.Sin(2*Math.PI*f*i/R);c+=x[a+i]*w*Math.Cos(2*Math.PI*f*i/R);}return 2*Math.Sqrt(s*s+c*c)/W;}
  static double Db(double v){return 20*Math.Log10(Math.Max(v,1e-9));}
  static int Main(string[] a){
    string d=a[0]; int R=48000; string part=a[1]; if(part=="make"){Sounds.WriteAll(d);return 0;} Engine en; float[] y;
    if(part=="files"){
    foreach(int bits in new[]{8,16,24,32,-32,-64}) foreach(int ch in new[]{1,2}){
      int n=100; string f=Path.Combine(d,"format"+bits+"-"+ch+".wav"); Func<int,double> tone=i=>.8*Math.Sin(i/5.0);
      Sounds.Write(f,48000,ch,Math.Abs(bits),bits<0,Sounds.Fill(n*ch,i=>tone(i/ch)*(ch==1?1:i%2==0?1:.5)),-1,-1);
      var w=Wave.Load(f); double worst=0; for(int i=0;i<w.Data.Length;i++) {worst=Math.Max(worst,Math.Abs(w.Data[i]-tone(i)));if(ch==2)worst=Math.Max(worst,Math.Abs(w.Right[i]-.5*tone(i)));}
      Ok(w.Data.Length==n&&w.Rate==48000&&!w.HasLoop&&(w.Right!=null)==(ch==2)&&worst<(bits==8?.02:.0001),Math.Abs(bits)+"-bit "+(bits<0?"float":"PCM")+", "+ch+" channel(s)");}
    string sf=Path.Combine(d,"sides.wav");Sounds.Write(sf,48000,2,16,false,Sounds.Fill(200,i=>.5*Math.Sin(i/2)),-1,-1);var sw=Wave.Load(sf);Ok(sw.Right==null&&Math.Abs(sw.Data[3]-.5*Math.Sin(3))<1e-4,"two identical sides count as mono");
    Sounds.Write(sf,48000,3,16,false,Sounds.Fill(300,i=>.3*(i%3)),-1,-1);sw=Wave.Load(sf);Ok(sw.Right==null&&Math.Abs(sw.Data[50]-.3)<1e-4,"three channels are mixed to mono");
    var l=Wave.Load(Path.Combine(d,"attack-loop.wav")); Ok(l.LoopStart==Sounds.LoopStart&&l.LoopEnd==Sounds.LoopEnd&&l.Root==60,"loop points and root note");
    }
    if(part=="tone"){
    Func<string,Join,int,float[]> play=(n,j,note)=>{var e=new Engine();e.Env.A=0;e.Env.D=0;e.Env.S=1;e.Volume=.5f;e.Join=j;e.Wave=Wave.Load(Path.Combine(d,""+n+".wav"));e.NoteOn(note,1);return Run(e,R,R);};
    foreach(Join j in Enum.GetValues(typeof(Join))) foreach(var n in new[]{"sine-4","pulse50-4","pulse50-128"}){
      var x=play(n,j,60); double f=(n.EndsWith("-4")?261.75:261.625),h=Amp(x,8000,32000,f,R);
      Console.WriteLine("  {0,-9}{1,-12} h1 {2:0.000}  h3 {3:0.0} dB  h5 {4:0.0} dB",j,n,h,Db(Amp(x,8000,32000,3*f,R)/h),Db(Amp(x,8000,32000,5*f,R)/h));}
    var s4=play("sine-4",Join.Smooth,60); Ok(Db(Amp(s4,8000,32000,3*261.75,R)/Amp(s4,8000,32000,261.75,R))<-60,"sine-4 smooth is a clean sine");
    var hi=play("pulse50-128",Join.Smooth,84); double f8=261.625*4,worst=-200; for(double q=100;q<20000;q+=37){double nr=Math.Round(q/f8)*f8; if(Math.Abs(q-nr)>60)worst=Math.Max(worst,Db(Amp(hi,8000,16000,q,R)/Amp(hi,8000,16000,f8,R)));} Console.WriteLine("  C6 smooth worst off-key {0:0.0} dB",worst); Ok(worst<-55,"no audible fold-back two octaves up");
    Func<Join,double> grit=j=>{var gx=play("pulse50-128",j,84);double gw=-200;for(double q=100;q<20000;q+=37){double nr=Math.Round(q/f8)*f8;if(Math.Abs(q-nr)>60)gw=Math.Max(gw,Db(Amp(gx,8000,16000,q,R)/Amp(gx,8000,16000,f8,R)));}return gw;};
    double raw=grit(Join.Steps),clean=grit(Join.CleanSteps);Ok(clean<-55&&raw>clean+10,"clean steps have no off-key grit: "+clean.ToString("0")+" dB, hard steps "+raw.ToString("0"));
    var flat1=new float[]{1,1,1,1,1,1};var bend=new float[]{0,1,4,9,16,25,36,49};bool even=true,through=true,curve=true;foreach(Join j in Enum.GetValues(typeof(Join)))foreach(double sp in new[]{.02,.7,1,3.3,20})for(double q=300;q<306;q+=.13)even&=Math.Abs(Reader.At(flat1,6,6,q,sp,j)-1)<.002;
    for(int i=1;i<6;i++){foreach(Join j in new[]{Join.Cosine,Join.Cubic})through&=Math.Abs(Reader.At(bend,8,0,i,1,j)-i*i)<1e-6;for(double q=i;q<i+1;q+=.1)curve&=Math.Abs(Reader.At(bend,8,0,q,1,Join.Cubic)-q*q)<1e-5;}
    Ok(even,"every kind keeps a level line level");Ok(through&&curve&&Math.Abs(Reader.At(bend,8,0,2.5,1,Join.Cosine)-6.5)<1e-6,"cosine and cubic go through the samples, and cubic follows a curve");
    Ok(Math.Abs(Reader.At(bend,8,0,3.4,.01,Join.CleanSteps)-9)<1e-3,"clean steps are steps when slow");
    Func<Join,double> top5=j=>{var tx=play("pulse50-4",j,60);return Db(Amp(tx,8000,32000,33*261.75,R)/Amp(tx,8000,32000,261.75,R));};double dull=top5(Join.Amiga)-top5(Join.CleanSteps);Ok(dull<-5&&dull>-8,"the Amiga's filter dulls the top: "+dull.ToString("0.0")+" dB at 8.6 kHz");
    }
    if(part=="env"){
    en=new Engine();en.Volume=.5f;en.Wave=Wave.Load(Path.Combine(d,"pulse50-128.wav"));en.Join=Join.Steps;en.Env.A=.1;en.Env.D=.2;en.Env.S=.5;en.Env.R=.1;
    en.NoteOn(60,1);y=Run(en,R/2,R);en.NoteOff(60);var z=Run(en,R/2,R);
    Func<float[],double,double> pk=(q,t)=>{double mx=0;for(int j2=(int)(t*R);j2<(int)(t*R)+300;j2++)mx=Math.Max(mx,Math.Abs(q[j2]));return mx/.5/(127/128.0);};
    Console.WriteLine("  env .05:{0:0.00} .10:{1:0.00} .2:{2:0.00} .4:{3:0.00} rel .05:{4:0.00} .15:{5:0.00}",pk(y,.05),pk(y,.097),pk(y,.2),pk(y,.4),pk(z,.05),pk(z,.15));
    Ok(Math.Abs(pk(y,.05)-.55)<.06&&pk(y,.097)>.97&&Math.Abs(pk(y,.2)-.75)<.03&&Math.Abs(pk(y,.4)-.5)<.01&&Math.Abs(pk(z,.05)-.25)<.03&&pk(z,.15)==0&&en.VoiceCount==0,"ADSR levels and voice ends");
    // a 10 s curved decay falls 6 dB/s
    en=new Engine();en.Wave=Wave.Load(Path.Combine(d,"sine-128.wav"));en.Env.A=0;en.Env.D=10;en.Env.S=0;en.Env.Decay.Tension=6.907755;en.NoteOn(60,1);y=Run(en,R*3,R);double q1=Db(pk(y,1)),q2=Db(pk(y,2));Console.WriteLine("  curved 10 s decay: {0:0.0} dB per second",q1-q2);Ok(Math.Abs(q1-q2-6)<.3,"curved decay rate");
    var be=new Curve();Ok(be.Rise(.3)==.3&&be.Fall(.3)==.7&&be.Middle==.5,"a line is straight unless told otherwise");
    bool ends=true,climbs=true,mid=true;foreach(double q in new[]{-10,-3,-.01,0,.01,3,10}){be.Tension=q;ends&=be.Rise(0)==0&&be.Rise(1)==1;mid&=Math.Abs(be.Rise(.5)-be.Middle)<1e-9;for(int i=0;i<500;i++)climbs&=be.Rise((i+1)/500.0)>be.Rise(i/500.0);}Ok(ends&&climbs&&mid,"any tension goes all the way without turning back, through the dot");
    bool back=true;foreach(double m in new[]{.1,.5,.8}){be.Middle=m;back&=Math.Abs(be.Rise(.5)-m)<1e-9;}Ok(back&&be.Tension>0,"the dot bends the line through it");be.Middle=.5;Ok(be.Tension==0,"and back to straight");be.Middle=7;Ok(be.Tension==10,"but only so far");be.Middle=-7;Ok(be.Tension==-10,"either way");
    be.Tension=6.907755;double off=0;for(int i=0;i<=100;i++)off=Math.Max(off,Math.Abs(be.Fall(i/100.0)-(Math.Exp(-6.907755*i/100)-.001)/.999));Ok(off<1e-6,"old curved fades keep their shape");
    en=new Engine();en.Env.A=1;en.Env.S=.5;en.Env.D=1;en.Env.R=1;en.Env.Attack.Middle=.1;en.Env.Release.Middle=.8;en.Wave=new Wave{Rate=R,Data=new float[]{1},LoopStart=0,LoopEnd=0};
    en.NoteOn(60,1);Run(en,R/2,R);double rise=en.Heads()[0].Level;Run(en,R,R);double half=en.Heads()[0].Level;Run(en,R,R);en.NoteOff(60);Run(en,R/2,R);double let=en.Heads()[0].Level;
    Ok(Math.Abs(rise-.1)<.01&&Math.Abs(half-.75)<.01&&Math.Abs(let-.1)<.01,"attack, decay and release each go their own way: "+rise.ToString("0.000")+", "+half.ToString("0.000")+", "+let.ToString("0.000"));
    }
    if(part=="midi"){
      Func<string,string,string> nm=(q,ids)=>MidiNames.Better(q,@"\\?\usb#vid_"+ids.Substring(0,4)+"&pid_"+ids.Substring(5)+@"&mi_00#9&1&0&0000#{6994ad04-93ef-11d0-a3cc-00a0c9223196}\global");
      foreach(var c in new[]{"USB O2|0763:0115|M-Audio KeyRig 25 (USB O2)","USB Keystation 88es|0763:0192|M-Audio Keystation 88es","LPK25|09E8:0076|Akai LPK25","MPK mini|09e8:007c|Akai MPK mini","Launchkey 61|1235:0032|Novation Launchkey 61","Scarlett 2i4 USB|1235:800a|Focusrite Scarlett 2i4 USB","Focusrite USB MIDI|1235:9999|Focusrite USB MIDI","nanoKEY|0944:010d|Korg nanoKEY","CASIO USB-MIDI|07cf:6803|Casio CTK-3500 (CASIO USB-MIDI)","CASIO USB-MIDI|07cf:6802|CASIO USB-MIDI","USB MIDI Interface|1a86:752d|USB MIDI Interface","Arturia MiniLab mkII|1c75:0289|Arturia MiniLab mkII","New Thing|1c75:0001|Arturia New Thing","Some new keyboard|ffff:0001|Some new keyboard","Launchpad|1235:0069|Novation Launchpad MK2","2- USB O2|0763:0115|M-Audio KeyRig 25 (2- USB O2)"}){var q=c.Split('|');string got=nm(q[0],q[1]);Ok(got==q[2],q[0]+" is "+got+(got==q[2]?"":", not "+q[2]));}
      Ok(MidiNames.Better("loopMIDI Port","")=="loopMIDI Port"&&MidiNames.Better("x",null)=="x","one that isn't a USB device keeps its name");
    // one-shot ends, midi, pedal
    en=new Engine();en.Env.S=1;en.Loop=LoopMode.Off;en.Wave=Wave.Load(Path.Combine(d,"attack-loop.wav"));en.NoteOn(60,1);Run(en,R/2,R);Ok(en.VoiceCount==0,"loop off: plays once and stops");en.NoteOff(60);
    en.Loop=LoopMode.Section;var m=new MidiIn(en);m.Channel=2;m.Handle(0x643C90);Ok(!en.IsDown(60),"midi channel filter");m.Handle(0x643C91);Ok(en.IsDown(60),"midi note on");m.Handle(0x7F40B1);m.Handle(0x003C91);Run(en,R/2,R);Ok(en.VoiceCount==1,"pedal holds");m.Handle(0x0040B1);Run(en,R/2,R);Ok(en.VoiceCount==0,"pedal release");
    m.Handle(0x643C91);en.NoteOn(64,1);m.Release();Ok(!en.IsDown(60)&&en.IsDown(64),"giving up the midi device lets go of its own notes only");en.AllOff();
    // three windows and one device. Has is what each believes, and only one may have it.
    var has=new bool[3];var turns=new MidiTurn[3];for(int i=0;i<3;i++){int k=i;turns[k]=new MidiTurn(()=>has[k]=true,()=>has[k]=false);}string dev="test "+Guid.NewGuid();
    Func<string> who=()=>{for(int i=0;i<20;i++){System.Windows.Forms.Application.DoEvents();System.Threading.Thread.Sleep(3);}return (has[0]?"a":"")+(has[1]?"b":"")+(has[2]?"c":"");};
    Action<int,string> want=(i,n)=>{has[i]=n!=null;turns[i].Want(n);};
    Action<int> use=i=>{System.Threading.Thread.Sleep(40);turns[i].Use();};
    for(int i=0;i<3;i++){use(i);want(i,dev);who();}Ok(who()=="c"&&turns[0].Waiting&&!turns[2].Waiting,"the newest window has the midi device");
    use(0);Ok(who()=="a","then the one that was gone to");use(1);who();want(1,null);Ok(who()=="a"&&turns[2].Waiting,"turned off there, it goes back to the one used before");
    want(1,dev+"2");Ok(who()=="ab","another device is nobody else's business");turns[0].Dispose();has[0]=false;Ok(who()=="bc","closed, it goes to the one that is left");
    use(1);want(1,dev);use(2);use(1);use(2);Ok(who()=="c","quick changes settle on the last");turns[1].Dispose();turns[2].Dispose();
    }
    if(part.StartsWith("fuzz")){
    // bad files, damaged in their headers, and for Ogg half the time in the sound instead
    var rnd=new Random(1);string source=part=="fuzzogg"?"tone.ogg":part=="fuzzaiff"?"loop.aiff":"attack-loop.wav";byte[] good=File.ReadAllBytes(Path.Combine(d,source));string marks="";int differ=0,bad=0,odd=0,area=part=="fuzzogg"?5000:130,runs=part=="fuzzogg"?1500:3000;string tmp=Path.Combine(d,part+Path.GetExtension(source));
    for(int i=0;i<runs;i++){var b=(byte[])good.Clone();for(int k=0;k<6;k++)b[part=="fuzzogg"&&i%2==1?area+rnd.Next(b.Length-area):rnd.Next(area)]=(byte)rnd.Next(256);if(i%3==0)Array.Resize(ref b,rnd.Next(b.Length));if(part!="fuzz"){for(int k=0;k<Math.Min(b.Length,4);k++)b[k]=good[k];if(part=="fuzzogg")for(int k=26;k<Math.Min(b.Length,40);k++)b[k]=good[k];}File.WriteAllBytes(tmp,b);if(part!="fuzz"&&b.Length<(part=="fuzzogg"?40:12))continue;try{if(part!="fuzzogg"){var m=Marks.Read(tmp);marks=m.Loop+" "+(m.Root>=0);}var w=Wave.Load(tmp);if(part!="fuzzogg"&&marks!=w.HasLoop+" "+w.Info.Exists(q=>q.Key=="Root note"&&q.Value.Contains("MIDI")))differ++;var e=new Engine{Wave=w};e.Env.S=1;e.NoteOn(60,1);Run(e,64,R);}catch(InvalidDataException){bad++;}catch(Exception ex){odd++;if(odd<4)Console.WriteLine(ex);}}
    Ok(differ==0,"marks agree with loading, "+differ+" differ");
    Ok(odd==0,runs+" corrupted "+source+": "+bad+" rejected cleanly, "+odd+" crashes");
    }
    if(part=="formats"){
    // tone.flac is what SoX made of tone.ogg
    var og=Wave.Load(Path.Combine(d,"tone.ogg"));var fl=Wave.Load(Path.Combine(d,"tone.flac"));double off=0;for(int i=0;i<Math.Min(og.Data.Length,fl.Data.Length);i++)off=Math.Max(off,Math.Max(Math.Abs(og.Data[i]-fl.Data[i]),og.Right==null||fl.Right==null?(og.Right==fl.Right?0:1):Math.Abs(og.Right[i]-fl.Right[i])));
    Ok(og.Data.Length==17640&&fl.Data.Length==17640&&og.Rate==44100&&off<4e-5,"Ogg and FLAC agree with SoX, worst difference "+off.ToString("0.000000"));
    Ok(og.LoopStart==1000&&og.LoopEnd==8999,"Ogg loop tags");
    var ai=Wave.Load(Path.Combine(d,"loop.aiff"));off=0;for(int i=0;i<ai.Data.Length;i++)off=Math.Max(off,Math.Abs(ai.Data[i]-.8*Math.Sin(i/9.0)));
    Ok(ai.Data.Length==2000&&ai.Rate==44100&&off<1e-4&&ai.LoopStart==300&&ai.LoopEnd==1500&&ai.Root==57.25,"AIFF sound, loop and root note");
    Func<string,string> mk=n=>{var m=Marks.Read(Path.Combine(d,n));return m.Root+(m.Loop?" loop":"");};Sounds.Write(Path.Combine(d,"plain.wav"),44100,1,16,false,new double[9],-1,-1);
    Ok(mk("attack-loop.wav")=="60 loop"&&mk("loop.aiff")=="57 loop"&&mk("tone.ogg")=="-1 loop"&&mk("tone.flac")=="-1"&&mk("plain.wav")=="-1","root note and loop marks");
    foreach(var n in new[]{"tone.flac","tone.ogg","attack-loop.wav"}){string p=Path.Combine(d,"busy-"+n);File.Copy(Path.Combine(d,n),p,true);bool free=true;int looks=0;
      using(new FileStream(p,FileMode.Open,FileAccess.ReadWrite,FileShare.ReadWrite|FileShare.Delete))Ok(Wave.Load(p).Data.Length>0,n+" loads while another program has it open for writing");
      Wave.Load(p,()=>{looks++;try{using(new FileStream(p,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}}catch(IOException){free=false;}return false;});Ok(free&&(looks>0||n.EndsWith("wav")),n+" is not in use while it is decoded");File.Delete(p);}
    bool quit=false;try{Wave.Load(Path.Combine(d,"tone.ogg"),()=>true);}catch(OperationCanceledException){quit=true;}Ok(quit,"loading can be abandoned");
    }
    if(part=="explorer"){
    // in a key of its own, so the real menu is left alone
    string key=@"Software\SampCheckTest"+Process.GetCurrentProcess().Id;var cu=Microsoft.Win32.Registry.CurrentUser;
    try{using(var k=cu.CreateSubKey(key)){Ok(!ExplorerMenu.IsOn(k,@"C:\a b\x.exe"),"menu starts off");ExplorerMenu.Set(k,@"C:\a b\x.exe",true);Ok(ExplorerMenu.IsOn(k,@"C:\a b\x.exe")&&!ExplorerMenu.IsOn(k,@"C:\other.exe"),"menu on, for this copy only");
      using(var c=k.OpenSubKey(@"Drive\shell\SampCheck\command"))Ok((string)c.GetValue(null)=="\"C:\\a b\\x.exe\" \"%V\\.\"","menu command");
      ExplorerMenu.Set(k,@"C:\a b\x.exe",false);Ok(!ExplorerMenu.IsOn(k,@"C:\a b\x.exe")&&k.OpenSubKey(@"Drive\shell\SampCheck")==null,"menu off again");}}
    finally{cu.DeleteSubKeyTree(key,false);}
    Ok(Path.GetFullPath(@"C:\\.")==@"C:\"&&Path.GetFullPath(@"C:\Windows\.")==@"C:\Windows","folder paths survive the trip");
    }
    if(part=="pitch"){
    Func<Func<int,double>,int,int,bool,double> det=(fn,len,rate,mark)=>{var x=new float[len+20];for(int i=0;i<x.Length;i++)x[i]=(float)fn(i-10);return Pitch.Detect(x,10,len,rate,mark);};
    foreach(var q in new[]{"401 4 44100","600 1 44100","64 1 16744","4 1 1047","8000 200 44100","337 1 44100","16000 250 48000","2048 1 44100"}){var s=q.Split(' ');int len=int.Parse(s[0]),k=int.Parse(s[1]),rate=int.Parse(s[2]);double hz=(double)k*rate/len;
      Func<int,double> sine=i=>.5*Math.Sin(2*Math.PI*k*i/len),rich=i=>{double v=0;for(int h=1;h<=5;h++)v+=Math.Sin(2*Math.PI*k*h*i/(double)len+h)/h;return .3*v;};
      foreach(bool mark in new[]{true,false}) Ok(Math.Abs(det(sine,len,rate,mark)-hz)<1e-6*hz&&(len<20||Math.Abs(det(rich,len,rate,mark)-hz)<1e-6*hz),k+" cycles in "+len+(mark?", marked":", unmarked")+": "+hz.ToString("0.0")+" Hz");}
    var r=new Random(5);var noise=new double[20000];for(int i=0;i<noise.Length;i++)noise[i]=r.NextDouble()-.5;
    Ok(Math.Abs(det(i=>.5*Math.Sin(2*Math.PI*5*i/840)+.05*noise[i+10],840,44100,true)-262.5)<.01,"a little noise does no harm");
    Ok(det(i=>noise[i+10],3000,44100,true)==0&&det(i=>noise[i+10],1500,44100,false)==0,"noise has no pitch");
    Ok(det(i=>Math.Exp(-i/250.0)*Math.Sin(i/12.0),2000,44100,false)==0,"a short hit has no pitch");
    Ok(det(i=>0,500,44100,true)==0&&det(i=>.3,500,44100,true)==0,"silence has no pitch");
    Ok(det(i=>Math.Sin(i/20.0),16400,44100,true)==0,"long parts are left alone");
    string pf=Path.Combine(d,"four.wav");Func<Wave,string,string> inf=(x,key)=>{foreach(var kv in x.Info)if(kv.Key==key)return kv.Value;return "";};
    Sounds.Write(pf,44100,1,16,false,Sounds.Fill(401,i=>.5*Math.Sin(2*Math.PI*4*i/401)),-1,-1);var pw=Wave.Load(pf);Ok(Math.Abs(pw.Root-69)<.01&&inf(pw,"Root note")=="A4 -0.4 cents (detected)","used as the root note if none is saved: "+inf(pw,"Root note"));
    Sounds.Write(pf,44100,1,16,false,Sounds.Fill(401,i=>.5*Math.Sin(2*Math.PI*4*i/401)),0,400);pw=Wave.Load(pf);Ok(pw.Root==60&&inf(pw,"Root note")=="C4 (MIDI 60)"&&inf(pw,"Detected note")=="A4 -0.4 cents","but a saved root note wins");
    pw.ChooseRoot(true);Ok(Math.Abs(pw.Root-69)<.01&&inf(pw,"Root note")=="A4 -0.4 cents (detected)"&&inf(pw,"Saved root")=="C4 (MIDI 60), not used"&&inf(pw,"Detected note")=="","unless asked to replace a wrong C4");
    pw.ChooseRoot(false);Ok(pw.Root==60&&inf(pw,"Root note")=="C4 (MIDI 60)"&&inf(pw,"Detected note")=="A4 -0.4 cents"&&inf(pw,"Saved root")=="","and back again");
    pw=Wave.Load(Path.Combine(d,"sine-128.wav"));pw.ChooseRoot(true);Ok(pw.Root==60&&inf(pw,"Root note")=="C4 (MIDI 60)","a right C4 is left alone");
    }
    if(part=="updates"){
    foreach(var v in new[]{"1.0.1 1.0.0 y","1.10.0 1.9.0 y","1.0.0 1.0.0-dev.7 y","1.0.0 1.0.0 n","1.0.0 1.1.0-dev.2 n","0.9.0 1.0.0 n","junk 1.0.0 n"," 1.0.0 n","1.1.0-beta 1.0.0 n"}){var q=v.Split(' ');Ok(Updates.IsNewer(q[0],q[1])==(q[2]=="y"),"'"+q[0]+"' over "+q[1]+": "+q[2]);}
    byte[] file=new byte[300000];new Random(4).NextBytes(file);string sum;using(var sha=System.Security.Cryptography.SHA256.Create())sum=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLower();
    Func<string,string,string> js=(url,h)=>"{\"tag_name\":\"v2.3.4\",\"assets\":[{\"browser_download_url\":\"https://github.com/mattlohkamp/sampcheck/releases/download/v2.3.4/a.zip\",\"digest\":null},{\"browser_download_url\":\""+url+"\",\"digest\":\""+h+"\"}]}";
    string good="https://github.com/mattlohkamp/sampcheck/releases/download/v2.3.4/SampCheck-2.3.4-setup.exe";var u=Updates.Read(js(good,"sha256:"+sum));Ok(u.Version=="2.3.4"&&u.Setup==good&&u.Hash==sum,"reads a release");
    Ok(Updates.Read(js("https://example.com/SampCheck-2.3.4-setup.exe","sha256:"+sum)).Setup==null&&Updates.Read(js(good,"")).Setup==null,"ignores installers from elsewhere or without a fingerprint");
    Func<byte[],bool> same=x=>Updates.Matches(new MemoryStream(x),sum);Ok(same(file),"fingerprint matches");file[5]^=1;Ok(!same(file),"a changed file is caught");
    bool refused=false;try{Updates.Save(file,sum);}catch(InvalidDataException){refused=true;}Ok(refused,"and never saved for use");file[5]^=1;
    // a small program stands in for the installer
    byte[] prog=File.ReadAllBytes(Path.Combine(Environment.SystemDirectory,"whoami.exe"));string psum;using(var sha=System.Security.Cryptography.SHA256.Create())psum=BitConverter.ToString(sha.ComputeHash(prog)).Replace("-","");
    string saved=Updates.Save(prog,psum),dir=Path.GetDirectoryName(saved);Func<Action,bool> stops=act=>{try{act();return false;}catch(IOException){return true;}catch(UnauthorizedAccessException){return true;}};
    Ok(stops(()=>File.WriteAllBytes(saved,file))&&stops(()=>File.Delete(saved))&&stops(()=>File.Move(saved,saved+"2"))&&stops(()=>Directory.Move(dir,dir+"2")),"a saved installer can't be changed, deleted or moved");
    using(var pr=Process.Start(new ProcessStartInfo(saved){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})){pr.StandardOutput.ReadToEnd();pr.WaitForExit();Ok(pr.ExitCode==0,"but it runs");}
    Updates.CleanUp();Ok(!Directory.Exists(dir),"and is tidied away");
    var srv=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);srv.Start();int port=((System.Net.IPEndPoint)srv.LocalEndpoint).Port;
    new System.Threading.Thread(()=>{for(int i=0;i<2;i++)using(var c=srv.AcceptTcpClient()){var s=c.GetStream();s.Read(new byte[4096],0,4096);var h=System.Text.Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 300000\r\nConnection: close\r\n\r\n");s.Write(h,0,h.Length);s.Write(file,0,i==0?300000:1000);}}){IsBackground=true}.Start();
    int last=0;var got=Updates.Get("http://127.0.0.1:"+port+"/",1<<20,pc=>last=pc);Ok(same(got)&&last==100,"downloads with progress");
    bool cutShort=false;try{Updates.Get("http://127.0.0.1:"+port+"/",1<<20,null);}catch(Exception){cutShort=true;}Ok(cutShort,"a broken download is refused");
    }
    if(part=="preview"){
    en=new Engine();en.Env.A=.5;en.Env.D=0;en.Env.S=1;en.Env.R=.1;en.Wave=Wave.Load(Path.Combine(d,"sine-128.wav"));
    en.Preview(2);en.NoteOff(60);Run(en,(int)(R*2.45),R);Ok(en.VoiceCount==1,"a loop is held after its attack, whatever keys do");Run(en,R/4,R);Ok(en.VoiceCount==0,"then lets go");
    en.Preview(2);Run(en,R/10,R);en.NoteOn(64,1);Run(en,R*3,R);Ok(en.VoiceCount==1&&en.IsDown(64),"a played note takes over");en.AllOff();Run(en,R/10,R);Ok(en.VoiceCount==0,"stop everything");
    en.Env.A=0;en.Wave=Wave.Load(Path.Combine(d,"tone.flac"));en.Preview(.1);Run(en,(int)(R*.3),R);Ok(en.VoiceCount==1,"without a loop it plays on");Run(en,R/5,R);Ok(en.VoiceCount==0,"to its end");
    en.Wave=Wave.Load(Path.Combine(d,"attack-loop.wav"));en.Preview(double.MaxValue);Run(en,R*20,R);Ok(en.VoiceCount==1,"the play button goes on");en.Pedal(true);en.NoteOn(70,1);en.NoteOff(70);en.NoteOn(50,1);en.AllOff();Run(en,R/50,R);Ok(en.VoiceCount==0,"until everything is stopped, keys and pedal too");en.Wave=Wave.Load(Path.Combine(d,"tone.flac"));
    en.Loop=LoopMode.Whole;en.NoteOn(60,1);Run(en,R*2,R);Ok(en.VoiceCount==1,"a whole file can loop");en.AllOff();Run(en,R/10,R);
    var ramp=new Wave{Rate=R,Data=new float[]{0,1,2,3}};int st,ln;ramp.LoopRange(LoopMode.Whole,out st,out ln);Ok(st==0&&ln==4&&Reader.At(ramp.Data,4,4,9,1,Join.Steps)==1&&Reader.At(ramp.Data,4,4,7.5,1,Join.Straight)==1.5,"and joins its end to its start");
    en.Wave=Wave.Load(Path.Combine(d,"tone.flac"));en.Preview(.1);Run(en,(int)(R*.35),R);Ok(en.VoiceCount==1,"previewed whole");Run(en,R/2,R);Ok(en.VoiceCount==0,"at least once, then lets go");
    }
    if(part=="midi"){var outs=new[]{new Output{Id="a"},new Output{Id="b"}};
      Ok(AudioOut.Target("","a",outs)=="a"&&AudioOut.Target("b","a",outs)=="b","plays through the picked device, or the Windows default");
      Ok(AudioOut.Target("c","a",outs)=="a"&&AudioOut.Target("c","",new Output[0])=="","the default stands in for one that is unplugged");}
    if(part=="place"){
    Func<int,int,int,int,System.Drawing.Rectangle> box=(x,y1,w1,h1)=>new System.Drawing.Rectangle(x,y1,w1,h1);var two=new[]{box(0,0,1920,1040),box(-1280,0,1280,984)};System.Drawing.Rectangle at;
    Ok(Place.Read(Place.Write(box(-900,50,1000,640)),two,out at)&&at==box(-900,50,1000,640),"a window goes back to where it was, on a second screen too");
    Ok(!Place.Read("-900,50,1000,640",new[]{two[0]},out at)||at.X>=-850,"but not to a screen that is gone");Ok(!Place.Read("-2000,50,700,640",new[]{two[0]},out at)&&!Place.Read("100,-200,1000,640",two,out at)&&!Place.Read("1900,50,1000,640",two,out at),"or where its title bar can't be reached");
    Ok(Place.Read("0,0,5000,3000",two,out at)&&at==box(0,0,1920,1040),"it is never bigger than its screen");bool any=false;foreach(string bad in new[]{null,"","1,2,3","a,b,c,d","1,2,-5,6","1,2,3,4,5","99999999999,0,9,9"})any|=Place.Read(bad,two,out at);Ok(!any,"and nonsense is ignored");
    }
    if(part=="mono"){
    Func<float,Engine> solo=gl=>{var e=new Engine{Mono=true,Glide=gl,Volume=.5f};e.Env.A=0;e.Env.D=0;e.Env.S=1;e.Env.R=.01;e.Wave=Wave.Load(Path.Combine(d,"sine-128.wav"));return e;};
    Func<float[],int,double,bool> at=(q,from,note)=>{double f=261.625*Math.Pow(2,(note-60)/12);return Amp(q,from,4800,f,R)>.45;};
    en=solo(0);en.NoteOn(60,1);Run(en,R/10,R);en.NoteOn(67,1);y=Run(en,R/2,R);Ok(en.VoiceCount==1&&at(y,9600,67)&&Amp(y,9600,9600,261.625,R)<.01,"mono plays only the latest note");
    Ok(en.IsDown(60)&&en.IsDown(67),"both keys still show as down");en.NoteOff(67);y=Run(en,R/2,R);Ok(en.VoiceCount==1&&at(y,9600,60),"letting go goes back to the key still held");en.NoteOff(60);Run(en,R/2,R);Ok(en.VoiceCount==0,"and then ends");
    en.NoteOn(60,1);Run(en,R/10,R);en.NoteOn(67,1);en.NoteOff(60);y=Run(en,R/2,R);Ok(at(y,9600,67),"letting go of the older key changes nothing");en.AllOff();Run(en,R/10,R);Ok(en.VoiceCount==0,"stop still stops it");
    en=solo(1);en.NoteOn(60,1);Run(en,R/10,R);en.NoteOn(72,1);y=Run(en,2*R,R);Ok(en.VoiceCount==1&&at(y,R+4800,72),"a glide gets there");
    // zero crossings: a slide of an octave takes sqrt 2 times the first pitch halfway
    Func<float[],int,int,double> hz=(q,from,n)=>{int c=0;for(int i=from;i<from+n;i++)if(q[i]<=0&&q[i+1]>0)c++;return c*(double)R/n;};Console.WriteLine("  glide at .1, .5 and .9 s: {0} {1} {2} Hz",hz(y,2400,4800),hz(y,R/2-2400,4800),hz(y,R*9/10-2400,4800));
    Ok(Math.Abs(hz(y,R/2-2400,4800)-370)<12&&Math.Abs(hz(y,2400,4800)-280)<12&&Math.Abs(hz(y,R*9/10-2400,4800)-488)<12,"evenly in pitch");
    double jump=0;for(int i=1;i<y.Length;i++)jump=Math.Max(jump,Math.Abs(y[i]-y[i-1]));Ok(jump<.04,"without a click");
    en.NoteOff(72);y=Run(en,2*R,R);Ok(at(y,R+4800,60),"and slides back");en.NoteOff(60);Run(en,R/2,R);en.NoteOn(72,1);y=Run(en,R/2,R);Ok(at(y,2400,72),"a note with none before it starts at its own pitch");en.AllOff();Run(en,R/10,R);
    en=solo(.05f);en.Pedal(true);en.NoteOn(60,1);en.NoteOff(60);Run(en,R/10,R);en.NoteOn(64,1);en.NoteOn(67,1);en.NoteOff(67);y=Run(en,R/2,R);Ok(en.VoiceCount==1&&at(y,9600,67),"the pedal holds the latest note");en.Pedal(false);y=Run(en,R/2,R);Ok(en.VoiceCount==1&&at(y,9600,64),"then the key still held takes over");en.NoteOff(64);Run(en,R/2,R);Ok(en.VoiceCount==0,"and nothing hangs");
    en=solo(0);en.Mono=false;en.NoteOn(60,1);en.NoteOn(64,1);Run(en,R/10,R);en.Mono=true;en.NoteOff(60);en.NoteOff(64);Run(en,R/2,R);Ok(en.VoiceCount==0,"turning it on while notes are held leaves none hanging");
    en=solo(.05f);en.Light=true;en.NoteOn(108,1);Run(en,R/10,R);en.NoteOn(36,1);y=Run(en,R,R);Ok(at(y,R/2,36),"glides work with the dynamic sample rate");
    en=solo(0);en.Wave=Wave.Load(Path.Combine(d,"attack-loop.wav"));en.NoteOn(60,1);Run(en,R/4,R);double far=en.Heads()[0].Pos;en.NoteOn(62,1);Run(en,480,R);var hd=en.Heads();Ok(hd[hd.Count-1].Pos<far/2,"with no glide each note starts the sound again");
    en=solo(.05f);en.Wave=Wave.Load(Path.Combine(d,"attack-loop.wav"));en.NoteOn(60,1);Run(en,R/50,R);far=en.Heads()[0].Pos;en.NoteOn(62,1);Run(en,480,R);hd=en.Heads();Ok(hd.Count==1&&hd[0].Pos>far,"with one it goes on");
    }
    if(part=="snes"){
    // Blocks worked out by hand from the way the chip does it: size 12 and no guess, then the first guess from what came before.
    var b1=Brr.Decode(new byte[]{0xC0,0x7F,0x80,0,0,0,0,0,0x10, 0x07,0,0,0,0,0,0,0,0});var b2=new[]{28672,-4096,-32768,0,0,0,0,0,0,0,0,0,0,0,4096,0};bool hand=true;for(int i=0;i<16;i++)hand&=b1[i]==b2[i]/32768f;Ok(hand&&b1.Length==32,"reads a block with no guess");
    b1=Brr.Decode(new byte[]{0xC0,0,0,0,0,0,0,0,0x01, 0x04,0,0,0,0,0,0,0,0});Ok(b1[15]==4096/32768f&&b1[16]==3840/32768f&&b1[17]==3600/32768f,"and one that leans on the sample before");
    Func<float[],int,int,Wave> mk=(q,ls,le)=>new Wave{Path="x",Rate=32000,Data=q,LoopStart=ls,LoopEnd=le};Func<Wave,string,string> says=(w1,k)=>{foreach(var kv in w1.Notes)if(kv.Key==k)return kv.Value;return "";};Func<Wave,string,bool> tells=(w1,k)=>w1.Notes.Exists(q=>q.Key==""&&q.Value.Contains(k));
    Func<float[],float[],int,double> snr=(p,q,n)=>{double s=0,er=0;for(int i=0;i<n;i++){s+=p[i]*p[i];er+=(p[i]-q[i])*(p[i]-q[i]);}return 10*Math.Log10(s/er);};
    Func<int,Func<int,double>,float[]> fill=(n,g)=>{var q=new float[n];for(int i=0;i<n;i++)q[i]=(float)g(i);return q;};
    var song=fill(32000,i=>.5*Math.Sin(i*.05)+.2*Math.Sin(i*.31));var sn=Brr.Convert(mk(song,-1,-1));Console.WriteLine("  signal to noise {0:0} dB",snr(song,sn.Data,32000));Ok(snr(song,sn.Data,32000)>35&&sn.Data.Length==32000&&!sn.HasLoop,"a sound comes out much as it went in");
    var noise=new Random(3);var loud=fill(16000,i=>noise.NextDouble()*2-1);var ln=Brr.Convert(mk(loud,-1,-1));double worst3=0;for(int i=0;i<16000;i++)worst3=Math.Max(worst3,Math.Abs(loud[i]-ln.Data[i]));Console.WriteLine("  loudest noise: {0:0} dB, worst sample off by {1:0.00}",snr(loud,ln.Data,16000),worst3);Ok(worst3<.8,"the loudest noise never wraps round");
    var lp=Brr.Convert(mk(song,1600,3199));Ok(lp.LoopStart==1600&&lp.LoopEnd==3199&&lp.Data.Length==3200&&says(lp,"SNES loop")=="fits"&&says(lp,"SNES cuts").StartsWith("28"),"a loop on multiples of 16 fits, and what is after it is cut: "+says(lp,"SNES cuts"));
    var code=Brr.Encode(i=>song[i],3200,1600);var twice=new byte[code.Length+code.Length/2];Array.Copy(code,twice,code.Length);Array.Copy(code,code.Length/2,twice,code.Length,code.Length/2);var round=Brr.Decode(twice);bool same3=true;for(int i=0;i<1600;i++)same3&=round[3200+i]==round[1600+i];Ok(same3&&code.Length==1800&&(code[1791]&3)==3&&(code[0]&3)==0,"the second time round is the same as the first");
    var odd=Brr.Convert(mk(song,100,199));Ok(odd.LoopStart==96&&odd.LoopEnd==207&&says(odd,"SNES loop").Contains("start 100 and length 100")&&says(odd,"SNES tuning")=="-196 cents in the loop","one that doesn't fit goes out of tune: "+says(odd,"SNES loop")+", "+says(odd,"SNES tuning"));
    var pp=mk(song,1600,3199);pp.Way=LoopWay.PingPong;var pq=Brr.Convert(pp);bool mirror=true;for(int i=0;i<1600;i++)mirror&=Math.Abs(pq.Data[3200+i]-song[3199-i])<.05;Ok(pq.Data.Length==4800&&pq.LoopStart==1600&&pq.Way==LoopWay.Forward&&mirror,"a ping-pong loop is written out");
    pp.Way=LoopWay.Forward;pp.LoopCount=3;Ok(Brr.Convert(pp).LoopStop(LoopMode.Section,LoopWay.Saved)==long.MaxValue,"a play count is ignored");
    var stw=mk(song,-1,-1);stw.Right=loud.Length>0?fill(32000,i=>song[31999-i]):null;var sts=Brr.Convert(stw);Ok(sts.Right!=null&&snr(stw.Right,sts.Right,32000)>35&&says(sts,"SNES size")=="36,000 bytes","both sides of a stereo sound: "+says(sts,"SNES size"));
    Ok(Brr.Convert(mk(new float[]{.5f},-1,-1)).Data.Length==16&&Brr.Convert(mk(song,0,31999),()=>true)==null,"one sample is padded, and it can be cancelled");
    var big=fill(1000000,i=>.5*Math.Sin(i*.05));var sw4=Stopwatch.StartNew();var bg=Brr.Convert(mk(big,-1,-1));Console.WriteLine("  core time, a million samples: {0} ms",sw4.ElapsedMilliseconds);Ok(says(bg,"SNES size").EndsWith("too big for its 64 KB"),"says when it is too big");
    }
    if(part=="nes"){
    Func<int,Func<int,double>,float[]> fill=(n,g)=>{var q=new float[n];for(int i=0;i<n;i++)q[i]=(float)g(i);return q;};
    Func<float[],int,int,int,Wave> mk=(q,rt,ls,le)=>new Wave{Path="x",Rate=rt,Data=q,LoopStart=ls,LoopEnd=le};Func<Wave,string,string> says=(w1,k)=>{foreach(var kv in w1.Notes)if(kv.Key==k)return kv.Value;return "";};Func<Wave,string,bool> tells=(w1,k)=>w1.Notes.Exists(q=>q.Key==""&&q.Value.Contains(k));
    int lp;var bits=Nes.Encode(i=>i<8?1:i<24?-1:0,3,17);Ok(bits[0]==0xFF&&bits[1]==0&&bits[2]==0&&bits[3]==0x55&&bits[16]==0x55,"one bit up or down for each sample, and the rest filled up");
    var walk=Nes.Decode(new byte[]{0xFF,0xFF,0xFF,0xFF,0xFF},-1,out lp);Ok(lp==-1&&walk.Length==40+330&&walk[30]==walk[39]&&walk[29]<walk[30]&&walk[walk.Length-1]==0,"it stops at the top, and fades out where it would stay");
    byte[] sl=Nes.Encode(i=>.8*Math.Sin(i*.013)+.1,209,209);var de=Nes.Decode(sl,0,out lp);bool turns=de.Length-lp==209*8;int cnt=32;var ups=new System.Collections.Generic.Dictionary<int,float>();
    for(int i=0;i<de.Length+3*209*8;i++){int bp=i%(209*8);cnt=(sl[bp/8]>>(bp%8)&1)==1?Math.Min(63,cnt+1):Math.Max(0,cnt-1);float v=i<de.Length?de[i]:de[lp+(i-lp)%(209*8)],had;if(ups.TryGetValue(cnt,out had))turns&=had==v;else ups[cnt]=v;}Ok(turns,"a loop settles, and then repeats exactly");
    // through the engine: every key in tune
    Func<Wave,int,double,double> cents=(wv,nn,want)=>{en=new Engine{Join=Join.CleanSteps,Volume=1};en.Env.S=1;en.Env.D=0;en.Env.A=0;en.Wave=wv;en.NoteOn(nn,1);var q=Run(en,R/2,R);double top=0,at=0;for(double c=-150;c<=150;c+=5){double am=Amp(q,4800,14400,want*Math.Pow(2,c/1200),R);if(am>top){top=am;at=c;}}return top<.05?999:at;};
    var tone=fill(66000,i=>.5*Math.Sin(2*Math.PI*261.63*i/33144));var nt=Nes.Convert(mk(tone,33144,-1,-1));var one=mk(fill(128,i=>i<64?.9:-.9),33488,0,127);var o1=Nes.Convert(one);string offs="",offs1="";double wst=0;
    for(int nn=36;nn<=84;nn+=3){double want=261.63*Math.Pow(2,(nn-60)/12.0),c1=nn>78?0:cents(nt,nn,want),c2=cents(o1,nn,want);offs+=" "+c1;offs1+=" "+c2;wst=Math.Max(wst,Math.Max(Math.Abs(c1),Math.Abs(c2)));}Console.WriteLine("  cents off, C2 to C6, a sound:"+offs+"; a loop:"+offs1);Ok(wst<=5,"every key is in tune");bool full=true;for(int nn=0;nn<128;nn++)full&=nt.Bank.Get(nn).Rate==o1.Bank.Get(nn).Rate&&Math.Abs(nt.Bank.Get(nn).Rate-33144)<1;Ok(full,"and at full speed");
    Func<Wave,int,double> loudness=(wv,nn)=>{en=new Engine{Join=Join.CleanSteps,Volume=1};en.Env.S=1;en.Env.D=0;en.Wave=wv;en.NoteOn(nn,1);var q=Run(en,R/2,R);double sm=0;for(int i=4800;i<24000;i++)sm+=q[i]*q[i];return 10*Math.Log10(sm/19200);};double seam=0;for(int nn=48;nn<72;nn++)seam=Math.Max(seam,Math.Abs(loudness(o1,nn+1)-loudness(o1,nn)));Console.WriteLine("  most that one key is louder than the next: {0:0.0} dB",seam);Ok(seam<3,"without a jump between keys");
    var longer=Nes.Convert(mk(fill(30000,i=>.5*Math.Sin(2*Math.PI*i/125.0)),33144,0,29999));Ok(!longer.LoopFails&&longer.Bank.Get(60).Rate>33000&&longer.Bank.Get(48).Wave.HasLoop&&longer.Bank.Get(48).Rate<20000&&Math.Abs(cents(longer,48,33144/250.0))<=10,"a long loop goes on further down, at a slower speed");
    Ok(says(nt,"NES size")=="4,081 bytes"&&tells(nt,"first 0.99 s")&&nt.Data.Length==4081*8+330&&!nt.HasLoop,"a second is all that fits: "+says(nt,"NES size"));
    Ok(o1.HasLoop&&!o1.LoopFails&&says(o1,"NES size")=="1,249 bytes"&&says(o1,"NES loop")=="baked to fit: 79x","a whole loop goes on: "+says(o1,"NES size"));
    Ok(o1.LoopStart==0&&o1.Data.Length==126&&o1.LoopLength==126,"it is shown once, without what makes it fit: "+o1.Data.Length+" samples");en=new Engine{Join=Join.CleanSteps};en.Env.S=1;en.Wave=o1;en.NoteOn(60,1);bool sweeps=true;double was6=-1;int turns6=0;for(int i=0;i<200;i++){Run(en,24,R);double p6=en.Heads()[0].Pos;sweeps&=p6>=0&&p6<126;if(p6<was6)turns6++;was6=p6;}Ok(sweeps&&Math.Abs(turns6-26)<=1,"and the playhead goes round it with every cycle: "+turns6);
    // a strike, then a loop, like a bell: 8300 samples that fade, and a steady cycle
    Func<int,double> bell=i=>(i<8300?.7-.4*i/8300:.3)*Math.Sin(2*Math.PI*i/100);var bw=mk(fill(9000,bell),33144,8300,8999);var bn=Nes.Convert(bw);
    Ok(bn.HasLoop&&!bn.LoopFails&&Math.Abs(bn.LoopStart-8300)<2&&Math.Abs(bn.LoopLength-700)<3&&bn.Bank.Made.StartsWith("split into 2"),"what is before the loop plays, and then the loop: "+says(bn,"NES size"));
    double near=0;for(int i=100;i<bn.Data.Length;i++)near=Math.Max(near,Math.Abs(bn.Data[i]-bn.Data[i-1]));Ok(near<.06,"without a jump where they meet");
    en=new Engine{Join=Join.CleanSteps,Volume=1};en.Env.S=1;en.Env.D=0;en.Wave=bn;en.NoteOn(60,1);y=Run(en,3*R,R);double hit=Amp(y,480,4800,331.44,R),late5=Amp(y,2*R,9600,331.44,R);Ok(en.VoiceCount==1&&late5>.1&&hit>late5*1.4,"the strike is louder, and the loop goes on: "+hit.ToString("0.00")+", "+late5.ToString("0.00"));
    bool seam2=true;for(int i=R/5;i<R;i++)seam2&=Math.Abs(y[i]-y[i-1])<.1;Ok(seam2,"and sounds without one");var hds=en.Heads();Ok(hds.Count==1&&hds[0].Pos>=bn.LoopStart&&hds[0].Pos<bn.Data.Length,"with the playhead in the loop");
    foreach(int kk in new[]{36,48,72,96}){var bp=bn.Bank.Get(kk);Ok(bp.Wave.HasLoop,"also at key "+kk);}
    var pg=mk(fill(9000,bell),33144,8300,8999);pg.Way=LoopWay.PingPong;var pgn=Nes.Convert(pg);Ok(Math.Abs(pgn.LoopLength-1400)<3&&Math.Abs(pgn.LoopStart-8300)<2,"a ping-pong loop is written out");
    var lng=Nes.Convert(mk(tone,33144,0,65999));Ok(!lng.LoopFails&&lng.Bank.Get(60).Rate<17000&&tells(lng,"duller"),"a loop that is too long plays slower: "+says(lng,"NES speed"));
    var hug=Nes.Convert(mk(fill(200000,i=>.3*Math.Sin(i*.05)),33144,5000,199999));Ok(hug.LoopFails&&tells(hug,"plays once")&&hug.Bank.LoopNote.Contains("too long"),"or once, if that isn't enough");
    en=new Engine{Join=Join.CleanSteps};en.Env.S=1;en.Wave=hug;en.Loop=LoopMode.Whole;en.NoteOn(60,1);Run(en,R/2,R);bool on5=en.VoiceCount==1;Run(en,R,R);Ok(on5&&en.VoiceCount==0,"whatever the loop is set to");
    // the envelope, baked in
    en=new Engine{Join=Join.CleanSteps,Volume=1};en.Env.S=1;en.Env.D=0;en.Wave=o1;en.NoteOn(60,1);y=Run(en,R/2,R);var pt=o1.Bank.Get(60);int wr,ln,tn;pt.Wave.Unfold(LoopMode.Section,LoopWay.Saved,out wr,out ln,out tn);double differs=0;for(int i=0;i<R/2;i++)differs=Math.Max(differs,Math.Abs(y[i]-Math.Max(-1,Math.Min(1,Reader.At(pt.Wave.Data,wr,ln,i*pt.Rate/R,pt.Rate/R,Join.CleanSteps,tn)))));Ok(differs<.001,"at full level a note is the sample itself: off by "+differs.ToString("0.00000"));
    var tn1=Nes.Convert(mk(fill(33000,i=>.6*Math.Sin(2*Math.PI*i/100)),33144,-1,-1));double[] below=new double[2];int nth=0;Func<double,double> rough=lv=>{en=new Engine{Join=Join.CleanSteps,Volume=1};en.Env.S=lv;en.Env.D=0;en.Wave=tn1;en.NoteOn(60,1);var q=Run(en,R/2,R);double tone1=Amp(q,4800,14400,331.44,R),all1=0;for(int i=4800;i<19200;i++)all1+=q[i]*q[i];all1/=14400;below[nth++]=10*Math.Log10(tone1*tone1/2/(all1-tone1*tone1/2));Console.WriteLine("  at {0:0%}: tone {1:0.000}, noise {2:0} dB below",lv,tone1,below[nth-1]);return tone1;};
    double t100=rough(1),t25=rough(.25);Ok(Math.Abs(t25/t100-.25)<.05,"a quarter as loud when the envelope says so");Ok(below[1]<below[0]-4,"and rougher, as it has fewer levels");
    en=new Engine{Join=Join.CleanSteps,Volume=1};en.Env.S=1;en.Env.D=0;en.Env.R=.3;en.Wave=tn1;en.NoteOn(60,1);Run(en,R/4,R);en.NoteOff(60);y=Run(en,R/2,R);double jump6=0;for(int i=1;i<R/2;i++)jump6=Math.Max(jump6,Math.Abs(y[i]-y[i-1]));Ok(en.VoiceCount==0&&jump6<.08,"a release ends without a click: "+jump6.ToString("0.000"));
    // one sample, with the loop written out
    var on1=Nes.Convert(bw,NesLoop.Once);Ok(!on1.HasLoop&&!on1.LoopFails&&says(on1,"NES size")=="4,081 bytes"&&on1.Bank.Made.Contains("with attack, loop, and envelope")&&Nes.Convert(mk(fill(126,i=>.5*Math.Sin(2*Math.PI*i/126)),33144,0,125),NesLoop.Once).Bank.Made.Contains("with loop and envelope"),"a loop can be written out into one sample");
    foreach(int kk in new[]{48,60,72}){en=new Engine{Join=Join.CleanSteps,Volume=1};en.Env.S=1;en.Env.D=0;en.Env.R=.2;en.Wave=on1;en.NoteOn(kk,1);y=Run(en,R*2,R);double f6=331.44*Math.Pow(2,(kk-60)/12.0),mid=Amp(y,(int)(R*.6),4800,f6,R),tail=Amp(y,(int)(R*.9),2400,f6,R);int lastOn=0;for(int i=0;i<y.Length;i++)if(Math.Abs(y[i])>.02)lastOn=i;Ok(en.VoiceCount==0&&mid>.1&&tail<mid*.7&&lastOn>R*.93&&lastOn<R*.99,"a held note at key "+kk+" plays its loop, fades and ends at "+(lastOn/(double)R).ToString("0.00")+" s");}
    en=new Engine{Join=Join.CleanSteps};en.Env.S=1;en.Env.R=5;en.Wave=on1;en.NoteOn(60,1);Run(en,R*2,R);Ok(en.VoiceCount==0,"a long release is squeezed in");Ok(Nes.Convert(mk(tone,33144,-1,-1),NesLoop.Once).Bank.Once==false,"and a sound without a loop has nothing to write out");
    var slow=Nes.Convert(mk(fill(60000,i=>.3*Math.Sin(2*Math.PI*i/100)),33144,50000,50999));Ok(slow.HasLoop&&slow.LoopStart==4081*8&&tells(slow,"attack cut short")&&tells(slow,"after the loop"),"a long start is cut, and so is an end");
    var lp1=Nes.Convert(bw,NesLoop.Only);Ok(lp1.LoopStart==0&&Math.Abs(lp1.LoopLength-700)<3&&lp1.Data.Length==lp1.LoopLength&&lp1.Bank.Made=="looped, attack section discarded","or only the loop is kept: "+says(lp1,"NES size"));
    en=new Engine{Join=Join.CleanSteps,Volume=1};en.Env.S=1;en.Env.D=0;en.Wave=lp1;en.NoteOn(60,1);y=Run(en,3*R,R);double l1=Amp(y,4800,9600,331.44,R),l2=Amp(y,2*R,9600,331.44,R);Ok(en.VoiceCount==1&&l2>.1&&Math.Abs(l1/l2-1)<.15,"which is as loud from the start: "+l1.ToString("0.00")+", "+l2.ToString("0.00"));
    var lp2=Nes.Convert(mk(fill(126,i=>.5*Math.Sin(2*Math.PI*i/126)),33144,0,125),NesLoop.Only);Ok(lp2.Bank.Made==""&&!lp2.Bank.Attack&&lp2.LoopLength==126,"without an attack that changes nothing");
    en=new Engine{Join=Join.CleanSteps,Volume=.5f};en.Env.S=1;en.Env.D=0;en.Wave=lp1;foreach(int kk in new[]{60,64,67})en.NoteOn(kk,1);y=Run(en,R,R);Ok(en.VoiceCount==3&&Amp(y,4800,19200,331.44,R)>.04&&Amp(y,4800,19200,331.44*Math.Pow(2,4/12.0),R)>.04&&Amp(y,4800,19200,331.44*Math.Pow(2,7/12.0),R)>.04,"chords work where mono is off");
    var never=Nes.Convert(mk(fill(60000,i=>.3*Math.Sin(2*Math.PI*i/100)),33144,50000,50999),NesLoop.Once);Ok(never.Bank.Made.Contains("with attack and envelope")&&tells(never,"attack cut short"),"one sample that never gets to its loop says so");
    en.Wave=o1;en.Mono=true;en.Glide=1;en.NoteOn(60,1);Run(en,4800,R);en.NoteOn(55,1);y=Run(en,R/2,R);Ok(en.VoiceCount==1&&Amp(y,1200,4800,261.63*Math.Pow(2,-5/12.0),R)>.05,"there is no glide, as each note starts its own sample");bool inside=true;foreach(int nn in new[]{36,55,60,71,90}){en.NoteOn(nn,1);Run(en,R/3,R);foreach(var h5 in en.Heads())inside&=h5.Pos>=0&&h5.Pos<o1.Data.Length;}Ok(inside&&en.Heads().Count>0,"the playhead stays in the picture");
    var high=Nes.Convert(mk(fill(33144,i=>.9*Math.Sin(2*Math.PI*3000*i/33144)),33144,-1,-1));en=new Engine{Join=Join.CleanSteps,Volume=1};en.Env.S=1;en.Env.D=0;en.Wave=high;en.NoteOn(60,1);y=Run(en,R/2,R);Ok(Amp(y,4800,14400,3000,R)<.2,"a loud high sound can't keep up");
    var str=mk(tone,33144,-1,-1);str.Right=fill(66000,i=>-tone[i]);var stn=Nes.Convert(str);double flat5=0;for(int i=0;i<30000;i++)flat5=Math.Max(flat5,Math.Abs(stn.Data[i]));Ok(stn.Right==null&&flat5<.06,"both sides are mixed into one");
    Ok(Nes.Convert(mk(new float[]{.5f},48000,0,0)).Bank.Get(60).Wave.HasLoop,"one sample is enough");
    var bgr=Nes.Convert(one);bool stopped=false;bgr.Bank.Fill(60,()=>stopped);var early=new System.Threading.Thread[4];var same6=new Wave[4];for(int i=0;i<4;i++){int me=i;early[i]=new System.Threading.Thread(()=>same6[me]=bgr.Bank.Get(100).Wave);early[i].Start();}foreach(var th in early)th.Join();Ok(same6[0]!=null&&same6[0]==same6[1]&&same6[1]==same6[2]&&same6[2]==same6[3],"a key is made once, whoever asks");stopped=true;
    var big=mk(fill(3000000,i=>.5*Math.Sin(i*.05)),44100,-1,-1);var sw5=Stopwatch.StartNew();var bgb=Nes.Convert(big);long t1=sw5.ElapsedMilliseconds;sw5.Restart();long most=0;for(int nn=0;nn<128;nn++){long t0=sw5.ElapsedMilliseconds;bgb.Bank.Get(nn);most=Math.Max(most,sw5.ElapsedMilliseconds-t0);}Console.WriteLine("  core time to load: {0} ms, for all keys {1} ms, at most {2} ms for one",t1,sw5.ElapsedMilliseconds,most);
    }
    if(part=="recent"){
    var rc=new Recent();for(int i=0;i<25;i++)rc.Add(@"C:\s\"+i+".wav");Ok(rc.Paths.Length==Recent.Most&&rc.Paths[0]==@"C:\s\24.wav","the newest come first, and the oldest drop off");
    rc.Add(@"c:\S\20.WAV");Ok(rc.Paths.Length==Recent.Most&&rc.Paths[0]==@"c:\S\20.WAV"&&Array.FindAll(rc.Paths,q=>q.EndsWith("20.wav",StringComparison.OrdinalIgnoreCase)).Length==1,"one opened again moves up, and is there once");
    rc.Clear();rc.Add(@"C:\sub 2\b.wav");rc.Add(@"C:\sub\a.wav");rc.Rename(@"C:\sub",@"C:\new");rc.Rename(@"C:\sub 2\b.wav",@"C:\sub 2\c.wav");Ok(string.Join("|",rc.Paths)==@"C:\new\a.wav|C:\sub 2\c.wav","renamed files and folders are followed");
    }
    if(part=="keys"){
    Func<int,int,int> key=(vk,scan)=>NoteKeys.Note(NoteKeys.Scan((IntPtr)vk,(IntPtr)(1|(long)scan<<16)));
    Ok(key(0x5A,0x2C)==48&&key(0x51,0x10)==60&&key(0xBF,0x35)==64&&key(0x50,0x19)==76,"Z is C3, Q is C4, and the rows end on / and P");
    Ok(key(0x59,0x2C)==48&&key(0x5A,0x15)==69&&key(0x57,0x2C)==48&&key(0x41,0x10)==60&&key(0xBD,0x35)==64,"German and French keys play by where they are");
    Ok(key(0x6F,0x135)==-1&&key(0x41,0x1E)==-1&&key(0x31,0x02)==-1&&key(0xBD,NoteKeys.OctaveDown)==-1&&key(0xBB,NoteKeys.OctaveUp)==-1,"other keys play nothing, the number pad's / included");
    Ok(NoteKeys.Scan((IntPtr)0x5A,(IntPtr)unchecked((int)0xC02C0001))==0x2C,"letting go is the same key as pressing");
    Ok(key(0x20,0)==-1&&NoteKeys.Scan((IntPtr)0x20,(IntPtr)1)==0x39,"a key sent without its place is looked up");
    }
    if(part=="thin"){
    // noise is the hardest case, with loops of odd and tiny lengths, each way round. Levels are compared with the slow way, over the start, the seams and the end.
    var rt=new Random(7);double worst=-999;
    foreach(int n in new[]{5003,40})foreach(int lp in new[]{0,1,3,37,4001})foreach(var way in new[]{LoopWay.Forward,LoopWay.PingPong,LoopWay.Backward}){if(lp>n||(lp==0&&way!=LoopWay.Forward))continue;
      var tw=new Wave{Rate=192000,Data=new float[n],Right=new float[n]};for(int i=0;i<n;i++){tw.Data[i]=(float)(rt.NextDouble()*2-1);tw.Right[i]=(float)(rt.NextDouble()*2-1);}if(lp>0){tw.LoopStart=n-lp;tw.LoopEnd=n-1;if(n>5000&&lp<4000){tw.LoopStart-=500;tw.LoopEnd-=500;}}
      int w1,l1,t1;tw.Unfold(LoopMode.Section,way,out w1,out l1,out t1);var th=new Thin(tw,w1,l1,t1);th.Make(3);
      foreach(double step in new[]{4,5.3,7.99,8,11.7,16,23}){double err=0,all=0;for(double q=0;q<(l1==0?w1:w1+3*l1+2000);q+=step/3){double r1,r2,a1=Reader.At(tw.Data,tw.Right,w1,l1,q,step,Join.Smooth,out r1,t1),a2=th.At(Thin.LevelFor(step),q,step,out r2);err+=(a1-a2)*(a1-a2)+(r1-r2)*(r1-r2);all+=1;}
        double db=10*Math.Log10(err/all/2/.333+1e-30);if(db>-65)Console.WriteLine("  "+n+" loop "+lp+" "+way+" step "+step+": "+db.ToString("0"));worst=Math.Max(worst,db);}}
    Ok(worst<-65,"high notes from the copies match the slow way, with any loop: "+worst.ToString("0")+" dB");
    // through the engine, turned on in the middle of a note
    string tp=Path.Combine(d,"high.wav");Sounds.Write(tp,192000,2,16,false,Sounds.Fill(76800,i=>.5*Math.Sin(2*Math.PI*(i%2==0?200:500)*(i/2)/192000.0)),0,38399);var hw=Wave.Load(tp);
    en=new Engine();en.Env.D=0;en.Env.S=1;en.Volume=1;en.Wave=hw;hw.Root=60;en.NoteOn(84,1);var off=Run(en,R,R);
    en=new Engine();en.Env.D=0;en.Env.S=1;en.Volume=1;en.Wave=hw;en.NoteOn(84,1);var on1=Run(en,4800,R);en.Light=true;var on2=Run(en,480,R);System.Threading.Thread.Sleep(1500);var on3=Run(en,R-5280,R);
    double most=0;for(int i=0;i<R;i++)most=Math.Max(most,Math.Abs(off[i]-(i<4800?on1[i]:i<5280?on2[i-4800]:on3[i-5280])));Ok(most<.001,"switching over in the middle of a note can't be heard: "+most.ToString("0.000000"));
    var lone=new Thin(hw,38400,38400,int.MaxValue);Ok(lone.Want(2)<=2&&System.Threading.SpinWait.SpinUntil(()=>lone.Ready==2,5000),"copies are made in the background, no more than needed");
    var gone=new Thin(hw,38400,38400,int.MaxValue);gone.Drop();gone.Make(3);Ok(gone.Ready==0&&gone.Want(3)==0,"and not at all once another file is picked");
    en=new Engine();en.Env.S=1;en.Light=true;en.Wave=hw;hw.LoopCount=2;en.NoteOn(108,1);y=Run(en,R,R);Ok(en.VoiceCount==0,"a loop with a play count still ends");
    }
    if(part=="ways"){
    var four=new Wave{Rate=R,Data=new float[]{0,1,2,3,9},LoopStart=1,LoopEnd=3};int wr,le,tu;
    Func<LoopMode,LoopWay,string> seq=(lm,lw)=>{four.Unfold(lm,lw,out wr,out le,out tu);string q="";for(int i=0;i<14;i++)q+=Reader.At(four.Data,wr,le,i,1,Join.Steps,tu);return q;};
    Ok(seq(LoopMode.Section,LoopWay.Forward)=="01231231231231","forward goes round");Ok(seq(LoopMode.Section,LoopWay.PingPong)=="01233211233211","ping-pong goes back and forth");Ok(seq(LoopMode.Section,LoopWay.Backward)=="01233213213213","backward reaches the end, then repeats in reverse");
    Ok(seq(LoopMode.Section,LoopWay.Saved)==seq(LoopMode.Section,LoopWay.Forward)&&seq(LoopMode.Whole,LoopWay.PingPong)=="01239932100123"&&seq(LoopMode.Off,LoopWay.PingPong)=="01239000000000","also for a whole file, and not at all with looping off");
    // the same as if the way back were written out in the file
    var nr=new Random(5);int L0=700,L1=1099;var side=new float[2][];var full=new float[2][];for(int c=0;c<2;c++){side[c]=new float[1300];for(int i=0;i<1300;i++)side[c][i]=(float)(nr.NextDouble()*2-1);full[c]=new float[L1+1+400];Array.Copy(side[c],full[c],L1+1);for(int i=0;i<400;i++)full[c][L1+1+i]=side[c][L1-i];}
    var ns=new Wave{Rate=R,Data=side[0],Right=side[1],LoopStart=L0,LoopEnd=L1};
    foreach(LoopWay lw in new[]{LoopWay.PingPong,LoopWay.Backward}){ns.Unfold(LoopMode.Section,lw,out wr,out le,out tu);bool eq=true;foreach(Join join in Enum.GetValues(typeof(Join)))foreach(double st2 in new[]{.7,3.3})for(double q=0;q<5000;q+=7.37){double r1,r2,l1=Reader.At(ns.Data,ns.Right,wr,le,q,st2,join,out r1,tu),l2=Reader.At(full[0],full[1],1500,lw==LoopWay.PingPong?800:400,q,st2,join,out r2);eq&=l1==l2&&r1==r2;}Ok(eq,lw+": every way of joining samples is exact, in stereo");}
    // read from a file, and played
    foreach(int ty in new[]{0,1,2,7}){string wp=Path.Combine(d,"way.wav");Sounds.Write(wp,48000,1,16,false,Sounds.Fill(6000,i=>Math.Sin(i/20.0)),2000,4999,ty);var ww=Wave.Load(wp);Ok(ww.Way==(ty==1?LoopWay.PingPong:ty==2?LoopWay.Backward:LoopWay.Forward),"loop type "+ty+" is read: "+ww.Info.Find(i=>i.Key=="Loop type").Value);
      en=new Engine();en.Env.A=0;en.Env.D=0;en.Env.S=1;en.Wave=ww;en.NoteOn(60,1);Run(en,5100,R);int up=0,back=0;bool within=true;double was=en.Heads()[0].Pos;for(int i=0;i<900;i++){Run(en,50,R);double q=en.Heads()[0].Pos;within&=q>=2000&&q<=5000;if(Math.Abs(q-was)<=50.5){if(q>was)up++;else back++;}was=q;}
      Ok(within&&(ty==1?up>400&&back>400:ty==2?up==0&&back>850:back==0&&up>850),"its playhead goes the same way");}
    en=new Engine();en.Env.S=1;en.Wave=new Wave{Rate=R,Data=new float[]{.5f},LoopStart=0,LoopEnd=0};foreach(LoopWay lw in Enum.GetValues(typeof(LoopWay))){en.Way=lw;en.NoteOn(100,1);Run(en,R/10,R);}Ok(en.VoiceCount>0,"a loop of one sample is fine");
    // play counts: 0 1 2 3 9 with a loop from 1 to 3
    Func<LoopWay,uint,LoopWay,string> times=(saved,n,pick)=>{four.Way=saved;four.LoopCount=n;four.Unfold(LoopMode.Section,pick,out wr,out le,out tu);string q="";long over=four.LoopStop(LoopMode.Section,pick);for(int i=0;i<14;i++)q+=Reader.At(four.Data,wr,le,i,1,Join.Steps,tu,over);return q;};
    Ok(times(LoopWay.Forward,3,LoopWay.Saved)=="01231231239000","three times forward, then the rest");Ok(times(LoopWay.PingPong,2,LoopWay.Saved)=="01233211239000","twice ping-pong, then the rest");Ok(times(LoopWay.Backward,3,LoopWay.Saved)=="01233213219000","three times with the repeats backward, then the rest");
    bool once=true;foreach(LoopWay lw in new[]{LoopWay.Forward,LoopWay.PingPong,LoopWay.Backward})once&=times(lw,1,LoopWay.Saved)=="01239000000000";Ok(once,"once repeats nothing, whichever way");
    Ok(times(LoopWay.Forward,3,LoopWay.Forward)=="01231231231231"&&four.LoopStop(LoopMode.Whole,LoopWay.Saved)==long.MaxValue&&times(LoopWay.PingPong,uint.MaxValue,LoopWay.Saved)=="01233211233211","choosing the type loops forever");
    foreach(LoopWay lw in new[]{LoopWay.Forward,LoopWay.PingPong,LoopWay.Backward}){ns.Way=lw;ns.LoopCount=3;ns.Unfold(LoopMode.Section,LoopWay.Saved,out wr,out le,out tu);long over=ns.LoopStop(LoopMode.Section,LoopWay.Saved);
      var flat=new float[2][];for(int c=0;c<2;c++){var l=new System.Collections.Generic.List<float>();Action<bool> add=rev=>{for(int i=0;i<400;i++)l.Add(side[c][rev?L1-i:L0+i]);};for(int i=0;i<L0;i++)l.Add(side[c][i]);add(false);for(int i=0;i<2;i++){if(lw!=LoopWay.Forward)add(true);if(lw!=LoopWay.Backward)add(false);}for(int i=L1+1;i<1300;i++)l.Add(side[c][i]);flat[c]=l.ToArray();}
      bool eq=true;foreach(Join join in Enum.GetValues(typeof(Join)))foreach(double st2 in new[]{.7,3.3})for(double q=0;q<flat[0].Length+40;q+=3.37){double r1,r2,l1=Reader.At(ns.Data,ns.Right,wr,le,q,st2,join,out r1,tu,over),l2=Reader.At(flat[0],flat[1],flat[0].Length,0,q,st2,join,out r2);eq&=l1==l2&&r1==r2;}Ok(eq,lw+" with a count: exact into the rest of the file");}
    string cp=Path.Combine(d,"count.wav");Sounds.Write(cp,48000,1,16,false,Sounds.Fill(6000,i=>Math.Sin(i/20.0)),2000,4999,0,4);var cw=Wave.Load(cp);Ok(cw.LoopCount==4&&cw.Info.Find(i=>i.Key=="Loop").Value.EndsWith(", 4 times"),"a count is read from a file: "+cw.Info.Find(i=>i.Key=="Loop").Value);
    foreach(bool pre in new[]{false,true}){en=new Engine();en.Env.A=0;en.Env.D=0;en.Env.S=1;en.Wave=cw;if(pre)en.Preview(.05);else en.NoteOn(60,1);Run(en,14500,R);var ch=en.Heads();bool tail=ch.Count==1&&Math.Abs(ch[0].Pos-5500)<2;Run(en,1000,R);Ok(tail&&en.VoiceCount==0,(pre?"previewed":"played")+", it goes on into the rest and ends");}
    cw.LoopCount=1000000;en=new Engine();en.Env.A=0;en.Env.R=.01;en.Wave=cw;en.Preview(.05);Run(en,R/5,R);Ok(en.VoiceCount==0,"a count that would take hours is previewed like an endless loop");
    // half a cycle of a cosine, which only makes a tone when it goes back and forth: 84 samples there and 84 back
    string hp=Path.Combine(d,"half.wav");Sounds.Write(hp,44100,1,16,false,Sounds.Fill(84,i=>Math.Cos(Math.PI*(i+.5)/84)),0,83,1);var bh=File.ReadAllBytes(hp);bh[12+24+8+12]=255;File.WriteAllBytes(hp,bh);var half=Wave.Load(hp);Ok(Math.Abs(half.Root-60.06)<.1,"the detected note counts both ways: "+half.Root.ToString("0.00"));
    }
    if(part=="heads"){
    en=new Engine();en.Env.A=0;en.Env.D=0;en.Env.S=.5;en.Env.R=.05;var hw=Wave.Load(Path.Combine(d,"attack-loop.wav"));en.Wave=hw;Ok(en.Heads().Count==0,"no playhead in silence");
    en.NoteOn(60,1);Run(en,R/20,R);var hs=en.Heads();Ok(hs.Count==1&&Math.Abs(hs[0].Pos-2205)<2&&hs[0].Level==.5,"the playhead moves at the file's own speed at its root note");
    bool inside=true;double lo=1e9,hi2=0;Run(en,R/5,R);for(int i=0;i<500;i++){Run(en,37,R);double q=en.Heads()[0].Pos;inside&=q>=Sounds.LoopStart&&q<Sounds.LoopEnd+1;lo=Math.Min(lo,q);hi2=Math.Max(hi2,q);}
    Ok(inside&&lo<Sounds.LoopStart+3&&hi2>Sounds.LoopEnd-2,"and then goes round the whole loop without leaving it");
    en.NoteOn(72,1);Run(en,R/20,R);hs=en.Heads();Ok(hs.Count==2&&Math.Abs(hs[1].Pos-4410)<3,"each note has its own, twice as fast an octave up");
    en.AllOff();Run(en,R/10,R);Ok(en.Heads().Count==0,"and they go when the notes end");
    en.Loop=LoopMode.Off;en.NoteOn(60,1);Run(en,R/10,R);en.Wave=Wave.Load(Path.Combine(d,"loop.aiff"));Ok(en.Heads().Count==0,"another file does not show the old one's");
    }
    if(part=="stereo"){
    // a different note on each side
    string f=Path.Combine(d,"stereo.wav");Sounds.Write(f,48000,2,16,false,Sounds.Fill(9600,i=>.5*Math.Sin(2*Math.PI*(i%2==0?400:1000)*(i/2)/48000.0)),0,4799);
    foreach(Join join in Enum.GetValues(typeof(Join))){en=new Engine();en.Env.S=1;en.Volume=1;en.Join=join;en.Wave=Wave.Load(f);en.NoteOn(60,1);float[] rt;y=Run(en,R,R,out rt);
      double off=join==Join.Amiga?.015:.01;Ok(Math.Abs(Amp(y,8000,24000,400,R)-.5)<off&&Math.Abs(Amp(rt,8000,24000,1000,R)-.5)<off&&Db(Amp(y,8000,24000,1000,R))<-60&&Db(Amp(rt,8000,24000,400,R))<-60,join+": left and right stay apart, through the loop");}
    var st=Wave.Load(f);bool agree=true;foreach(Join join in Enum.GetValues(typeof(Join)))for(double q=0;q<9000;q+=333.3){double rr,ll=Reader.At(st.Data,st.Right,4800,4800,q,1.7,join,out rr);agree&=ll==Reader.At(st.Data,4800,4800,q,1.7,join)&&rr==Reader.At(st.Right,4800,4800,q,1.7,join);}Ok(agree,"both at once is the same as one by one");
    en=new Engine();en.Wave=Wave.Load(Path.Combine(d,"sine-128.wav"));en.NoteOn(60,1);float[] same;y=Run(en,R/4,R,out same);agree=true;for(int i=0;i<y.Length;i++)agree&=y[i]==same[i];Ok(agree,"mono plays the same on both sides");
    }
    if(part=="speed"){
    foreach(Join j in new[]{Join.Gaussian,Join.Cubic,Join.CleanSteps,Join.Amiga}){en=new Engine{Join=j};en.Env.S=1;en.Wave=Wave.Load(Path.Combine(d,"pulse50-128.wav"));for(int i=0;i<16;i++)en.NoteOn(96-i,1);Run(en,4800,R);var t=Stopwatch.StartNew();Run(en,R,R);Console.WriteLine("  core time, 16 voices from C7, {0}: {1:0}%",j,t.ElapsedMilliseconds/10.0);}
    string hp=Path.Combine(d,"fast192.wav");Sounds.Write(hp,192000,2,16,false,Sounds.Fill(768000,i=>.5*Math.Sin(i/50.0)),0,383999);Console.WriteLine("  core time, 192 kHz in stereo, dynamic sample rate off and on:");
    foreach(bool lt in new[]{false,true}){en=new Engine{Light=lt};en.Env.S=1;en.Wave=Wave.Load(hp);en.Wave.Root=60;for(int i=0;i<8;i++)en.NoteOn(84-i,1);Run(en,4800,R);System.Threading.Thread.Sleep(1500);var t=Stopwatch.StartNew();Run(en,R,R);Console.WriteLine("  8 voices from C6: {0:0}% of one core",t.ElapsedMilliseconds/10.0);}
    foreach(string sp in new[]{"pulse50-128.wav","fast.wav"}){if(sp=="fast.wav"){Sounds.Write(Path.Combine(d,sp),33488,2,8,false,Sounds.Fill(256,i=>(i/2<64?1:-1)*(i%2==0?1:.5)),0,127);Console.WriteLine("  core time in stereo:");}
    foreach(int note in new[]{60,96}){en=new Engine();en.Env.S=1;en.Wave=Wave.Load(Path.Combine(d,sp));for(int i=0;i<16;i++)en.NoteOn(note-i,1);Run(en,4800,R);var t=Stopwatch.StartNew();Run(en,R,R);Console.WriteLine("  16 voices from {0}: {1:0}% of one core",Wave.NoteName(note),t.ElapsedMilliseconds/10.0);}}
    }
    return fails;
  }}
