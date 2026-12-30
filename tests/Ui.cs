using System; using System.IO; using System.Drawing; using System.Reflection; using System.Windows.Forms; using SampCheck;
class U { static int f=0; static void Ok(bool c,string s){Console.WriteLine((c?"ok   ":"FAIL ")+s); if(!c)f++;}
 static void M(Control c,string n,float x,float y){typeof(Control).GetMethod(n,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(c,new object[]{new MouseEventArgs(MouseButtons.Left,1,(int)Math.Round(x),(int)Math.Round(y),0)});}
 static PointF[] Pts(Control c){return (PointF[])c.GetType().GetMethod("Points",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(c,null);}
 static void Drag(Control c,PointF a,float x,float y){M(c,"OnMouseDown",a.X,a.Y);M(c,"OnMouseMove",x,y);M(c,"OnMouseUp",x,y);}
 [STAThread] static int Main(){
  var e=new Envelope{A=0,D=1,S=.5,R=.2}; var v=new EnvelopeView(e){Dock=DockStyle.None,Size=new Size(828,180)}; int ed=0; v.Edited+=delegate{ed++;};
  var p=Pts(v); Drag(v,p[2],p[2].X+50,p[2].Y-30); var q=Pts(v);
  Ok(Math.Abs(q[2].X-p[2].X-50)<1.5&&Math.Abs(q[2].Y-p[2].Y+30)<1.5&&e.A==0&&e.R==.2,"decay point follows the mouse: D="+e.D+" S="+e.S);
  p=q; Drag(v,p[1],p[1].X+40,p[1].Y+60); q=Pts(v); double d=e.D,s=e.S; Ok(Math.Abs(q[1].X-p[1].X-40)<1.5&&q[1].Y==p[1].Y,"attack point: A="+e.A);
  p=q; Drag(v,p[3],p[3].X+90,p[3].Y+20); q=Pts(v); Ok(Math.Abs(q[3].Y-p[3].Y-20)<1.5&&q[3].X==p[3].X&&e.D==d,"hold point moves only up and down: S="+e.S);
  p=q; Drag(v,p[4],p[4].X+60,p[4].Y); q=Pts(v); Ok(Math.Abs(q[4].X-p[4].X-60)<1.5,"release point: R="+e.R);
  Drag(v,q[4],-500,-500); Ok(e.R==0,"far outside clamps"); q=Pts(v); Drag(v,q[4],q[4].X+30,q[4].Y); Ok(e.R>0,"release can be pulled back out from 0"); Ok(ed>=6,"edits reported");
  var en=new Engine(); var k=new Piano(en){Dock=DockStyle.None,Size=new Size(828,78)}; float w=828f/36;
  M(k,"OnMouseDown",w*14.5f,70); Ok(en.IsDown(60),"piano click plays C4"); M(k,"OnMouseMove",w*15.5f,70); Ok(!en.IsDown(60)&&en.IsDown(62),"sliding moves to D4"); M(k,"OnMouseUp",0,0); Ok(!en.IsDown(62),"letting go stops it");
  // the playheads, over a silent wave of 1000 samples, 400 pixels wide
  var wv=new WaveView{Dock=DockStyle.None,Size=new Size(400,100)}; wv.Show(new Wave{Rate=1000,Data=new float[1000],LoopStart=500,LoopEnd=749},Join.Smooth,false,LoopMode.Section);
  Func<int,bool> lit=x=>{using(var b=new Bitmap(400,100)){wv.DrawToBitmap(b,new Rectangle(0,0,400,100)); return b.GetPixel(x,20).R>150;}};
  Func<double,System.Collections.Generic.List<Head>> head=at=>new System.Collections.Generic.List<Head>{new Head{Pos=at,Level=1}};
  Ok(!lit(100),"no playhead at first"); wv.ShowHeads(head(250)); Ok(lit(100)&&!lit(300),"playhead is where the note is"); wv.ShowHeads(head(750)); Ok(!lit(100)&&lit(300),"and leaves no trail");
  wv.Show(new Wave{Rate=1000,Data=new float[1000],LoopStart=500,LoopEnd=749},Join.Smooth,true,LoopMode.Section); wv.ShowHeads(head(625)); Ok(lit(200),"it follows the loop-only view"); wv.ShowHeads(new System.Collections.Generic.List<Head>()); Ok(!lit(200),"and goes");
  // the folder list, on real files in a temporary folder
  string dir=Path.Combine(Path.GetTempPath(),"SampCheck list "+System.Diagnostics.Process.GetCurrentProcess().Id),sub=Path.Combine(dir,"sub"); Directory.CreateDirectory(sub);
  try { foreach(var n in new[]{"a.wav","b.wav"}) File.WriteAllText(Path.Combine(dir,n),n);
  var t=new FolderTree(); var form=new Form(); form.Controls.Add(t); var hh=form.Handle; hh=t.Handle; string failed=null,moved=null; int picks=0; t.Failed+=m=>failed=m; t.Renamed+=(a,b)=>moved=b; t.FilePicked+=x=>picks++;
  Ok(t.Go(Path.Combine(dir,"a.wav"))==null&&picks==1,"list opens a file"); var file=t.SelectedNode; var folder=file.Parent;
  t.Rename(file,"kick"); Ok(file.Text=="kick.wav"&&File.ReadAllText(Path.Combine(dir,"kick.wav"))=="a.wav"&&!File.Exists(Path.Combine(dir,"a.wav"))&&moved==(string)file.Tag,"rename keeps the extension");
  t.Rename(file,"b.wav"); Ok(failed!=null&&File.ReadAllText(Path.Combine(dir,"b.wav"))=="b.wav"&&file.Text=="kick.wav","rename never replaces another file"); failed=null;
  t.Rename(file,"x/y"); Ok(failed!=null&&file.Text=="kick.wav","bad names are refused"); failed=null; t.Rename(file,"Kick"); Ok(failed==null&&Directory.GetFiles(dir,"kick.wav")[0].EndsWith("Kick.wav"),"rename can change only the case");
  FileActions.Put(IntPtr.Zero,new[]{(string)file.Tag},sub,false); Ok(File.Exists(Path.Combine(sub,"Kick.wav"))&&File.Exists((string)file.Tag),"copy to another folder");
  FileActions.Put(IntPtr.Zero,new[]{(string)file.Tag},dir,false); Ok(Directory.GetFiles(dir).Length==3,"copy beside itself gets a new name");
  t.Reload(folder); Ok(folder.Nodes.Count==4&&t.SelectedNode!=null&&t.SelectedNode.Text=="Kick.wav"&&picks==1,"refresh keeps the selection and plays nothing");
  FileActions.Put(IntPtr.Zero,new[]{Path.Combine(dir,"b.wav")},sub,true); Ok(File.Exists(Path.Combine(sub,"b.wav"))&&!File.Exists(Path.Combine(dir,"b.wav")),"cut and paste moves");
  foreach(TreeNode n in folder.Nodes) if(n.Text=="sub"){ n.Expand(); t.Rename(n,"drums"); Ok(Directory.Exists(Path.Combine(dir,"drums"))&&n.IsExpanded&&n.Nodes.Count==2&&((string)n.Nodes[0].Tag).Contains("drums"),"renaming a folder updates what is in it"); break; }
  t.Editable=false; string before=string.Join("|",Directory.GetFileSystemEntries(dir,"*",SearchOption.AllDirectories)); t.SelectedNode=file;
  foreach(var kd in new[]{Keys.F2,Keys.Delete,Keys.Control|Keys.V}) typeof(FolderTree).GetMethod("OnKeyDown",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(t,new object[]{new KeyEventArgs(kd)});
  Ok(!t.Renaming&&before==string.Join("|",Directory.GetFileSystemEntries(dir,"*",SearchOption.AllDirectories)),"with editing off, F2, Del and Ctrl+V do nothing"); t.Editable=true;
  int was=picks; t.CloseFolders(); bool shut=true; foreach(TreeNode n in t.Nodes) shut&=!n.IsExpanded; Ok(shut&&picks==was,"collapse all closes every folder and plays nothing");
  // changes made by other programs, which the list picks up by itself
  string live=Path.Combine(dir,"live"),inner=Path.Combine(live,"inner"); Directory.CreateDirectory(inner); foreach(var n in new[]{"a.wav","c.wav"}) File.WriteAllText(Path.Combine(live,n),n);
  t.Go(inner); t.Go(Path.Combine(live,"c.wav")); foreach(TreeNode n in t.SelectedNode.Parent.Nodes) if(n.Text=="inner") n.Expand();
  var c=t.SelectedNode; var lf=c.Parent; var inn=lf.Nodes[0]; was=picks; Func<string> names=()=>{var s1=""; foreach(TreeNode n in lf.Nodes) s1+=n.Text+" "; return s1;};
  File.WriteAllText(Path.Combine(live,"b.wav"),"b"); File.WriteAllText(Path.Combine(live,"b.txt"),"b"); Directory.CreateDirectory(Path.Combine(live,"zoo"));
  Ok(Until(()=>names()=="inner zoo a.wav b.wav c.wav ")&&t.SelectedNode==c&&picks==was&&inn.IsExpanded,"new files and folders appear in order, and nothing else moves or plays");
  File.WriteAllBytes(Path.Combine(live,"b.wav"),Looped()); Ok(Until(()=>lf.Nodes[3].StateImageIndex==3),"a file that changed gets its marks: "+lf.Nodes[3].ToolTipText);
  File.WriteAllText(Path.Combine(live,"b.wav"),"plain"); Ok(Until(()=>lf.Nodes[3].StateImageIndex==0&&lf.Nodes[3].ToolTipText==""),"and loses them again");
  File.WriteAllText(Path.Combine(inner,"deep.wav"),"d"); Ok(Until(()=>inn.Nodes.Count==1&&inn.Nodes[0].Text=="deep.wav"),"an empty open folder fills up");
  File.Delete(Path.Combine(inner,"deep.wav")); Ok(Until(()=>inn.Nodes[0].Text=="(no sound files)")&&inn.Nodes.Count==1&&inn.IsExpanded,"and empties, staying open");
  File.Move(Path.Combine(live,"a.wav"),Path.Combine(live,"d.wav")); Ok(Until(()=>names()=="inner zoo b.wav c.wav d.wav ")&&t.SelectedNode==c,"a renamed file moves to its new place");
  File.Delete(Path.Combine(live,"c.wav")); Ok(Until(()=>names()=="inner zoo b.wav d.wav ")&&picks==was,"deleting the selected file plays nothing");
  string wf=Path.Combine(live,"d.wav"); int told=0; t.FileChanged+=x=>{if(x==wf)told++;}; t.Watch(wf); Pump(1200); Ok(told==0,"an unchanged file is not reported");
  File.WriteAllText(wf,"new contents"); Ok(Until(()=>told==1),"the loaded file is reported when it changes");
  lf.Collapse(); File.Delete(wf); Pump(1200); int gone=told; File.WriteAllText(wf,"written again"); Ok(gone==1&&Until(()=>told==2),"also when it is deleted and written again, in a closed folder"); Pump(1200); Ok(told==2,"once each time"); lf.Expand();
  bool moves=false; for(int i=0;i<20&&!moves;i++) try{Directory.Move(live,live+"2");moves=true;}catch(IOException){Pump(20);} Ok(moves&&Until(()=>lf.TreeView==null),"a folder with an open folder in it can still be renamed by others");
  Ok(FolderTree.Nearest((string)file.Tag)==(string)file.Tag&&FolderTree.Nearest(dir)==dir,"a path that is there is its own nearest");
  Ok(FolderTree.Nearest(Path.Combine(dir,"gone.wav"))==dir&&FolderTree.Nearest(Path.Combine(dir,"no\\such\\folder\\x.wav"))==dir,"a missing one gives the nearest folder above it");
  string free=null; foreach(char l in "QRTUVWXYZ") if(!Directory.Exists(l+":\\")){free=l+":\\a\\b.wav";break;} Ok((free==null||FolderTree.Nearest(free)==null)&&FolderTree.Nearest("kick")==null&&FolderTree.Nearest("C:\\a<|>b")==null,"a missing drive or a bad path gives nothing");
  Ok(FileActions.Data((string)file.Tag).GetFileDropList()[0]==(string)file.Tag,"dragging offers the file");
  if(Environment.GetEnvironmentVariable("CI")!=null){ FileActions.Recycle(IntPtr.Zero,Path.Combine(dir,"Kick.wav")); Ok(!File.Exists(Path.Combine(dir,"Kick.wav")),"delete"); }
  } finally { Directory.Delete(dir,true); }
  // the update dialog, with a pretend GitHub and installer
  Func<string,string,Updates> rel=(ver,setup)=>new Updates{Version=ver,Setup=setup};
  Action<Action<UpdateDialog>,Action<UpdateDialog>> show=(set,use)=>{ using(var u=new UpdateDialog{Current="1.1.0",Installed=true,StartPosition=FormStartPosition.Manual,Location=new Point(-3000,-3000)}){ u.OpenPage=()=>{throw new Exception("unexpected page");}; u.Install=x=>{throw new Exception("unexpected install");}; set(u); u.Show(); use(u);} };
  Updates seen=null; int asked=0;
  show(u=>{u.Latest=()=>rel("1.1.0","x");u.Checked+=r=>seen=r;},u=>{Ok(Wait(u,"up to date")&&Has(u,"1.1.0")&&!B(u,"yes").Visible&&seen!=null,"says when it is up to date"); B(u,"no").PerformClick(); Ok(!u.Visible,"and closes");});
  show(u=>u.Latest=()=>null,u=>Ok(Wait(u,"up to date"),"no releases counts as up to date"));
  show(u=>u.Latest=()=>{if(asked++==0)throw new Exception("No internet");return rel("1.1.0","x");},u=>{Ok(Wait(u,"No internet"),"says why it can't check"); B(u,"yes").PerformClick(); Ok(Wait(u,"up to date"),"and can try again");});
  bool page=false; show(u=>{u.Installed=false;u.Latest=()=>rel("1.2.0","x");u.OpenPage=()=>page=true;},u=>{Ok(Wait(u,"1.2.0 is available")&&B(u,"yes").Text=="Open download page","standalone offers the page"); B(u,"yes").PerformClick(); Ok(page&&!u.Visible,"and opens it");});
  var go=new System.Threading.ManualResetEvent(false); string ran=null;
  show(u=>{u.Latest=()=>rel("1.2.0","x");u.Download=(r,pr)=>{pr(40);go.WaitOne(5000);return "setup of "+r.Version;};u.Install=x=>{ran=x;return 2;};},u=>{Ok(Wait(u,"1.2.0 is available")&&B(u,"yes").Text=="Update now"&&ran==null,"installed offers to update, and waits to be told"); B(u,"yes").PerformClick(); Ok(Wait(u,"Downloading")&&B(u,"no").Text=="Cancel","shows the download"); go.Set(); Ok(Wait(u,"wasn't installed")&&ran=="setup of 1.2.0","runs the installer, and says if it was cancelled");});
  var stopped=new System.Threading.ManualResetEvent(false); ran=null; var hold=new System.Threading.ManualResetEvent(false);
  show(u=>{u.Latest=()=>rel("1.2.0","x");u.Download=(r,pr)=>{hold.WaitOne(5000);try{pr(50);}catch(OperationCanceledException){stopped.Set();throw;}return "x";};u.Install=x=>{ran=x;return 0;};},u=>{Wait(u,"available"); B(u,"yes").PerformClick(); B(u,"no").PerformClick(); hold.Set(); bool s1=stopped.WaitOne(5000); Pump(100); Ok(s1&&ran==null,"cancelling stops the download and installs nothing");});
  show(u=>{u.Latest=()=>rel("1.2.0","x");u.Download=(r,pr)=>{throw new Exception("cut short");};},u=>{Wait(u,"available"); B(u,"yes").PerformClick(); Ok(Wait(u,"cut short"),"says why a download failed");});
  return f; }
 static bool Until(Func<bool> done){var t=System.Diagnostics.Stopwatch.StartNew();while(!done()&&t.ElapsedMilliseconds<8000)Pump(10);return done();}
 // a short WAV that stores root note C4 and a loop
 static byte[] Looped(){var s=new MemoryStream();var w=new BinaryWriter(s);Action<string> tag=x=>w.Write(System.Text.Encoding.ASCII.GetBytes(x));
  tag("RIFF");w.Write(4+24+8+200+8+60);tag("WAVEfmt ");w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(44100);w.Write(88200);w.Write((short)2);w.Write((short)16);tag("data");w.Write(200);w.Write(new byte[200]);
  tag("smpl");w.Write(60);foreach(int x in new[]{0,0,0,60,0,0,0,1,0,0,0,10,90,0,0})w.Write(x);return s.ToArray();}
 static void Pump(int ms){var t=System.Diagnostics.Stopwatch.StartNew();while(t.ElapsedMilliseconds<ms){Application.DoEvents();System.Threading.Thread.Sleep(2);}}
 static Control G(UpdateDialog u,string n){return (Control)typeof(UpdateDialog).GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(u);}
 static Button B(UpdateDialog u,string n){return (Button)G(u,n);}
 static bool Has(UpdateDialog u,string s){return (G(u,"heading").Text+"|"+G(u,"detail").Text).Contains(s);}
 static bool Wait(UpdateDialog u,string s){var t=System.Diagnostics.Stopwatch.StartNew();while(!Has(u,s)&&t.ElapsedMilliseconds<5000)Pump(5);return Has(u,s);} }
