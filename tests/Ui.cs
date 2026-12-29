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
 static void Pump(int ms){var t=System.Diagnostics.Stopwatch.StartNew();while(t.ElapsedMilliseconds<ms){Application.DoEvents();System.Threading.Thread.Sleep(2);}}
 static Control G(UpdateDialog u,string n){return (Control)typeof(UpdateDialog).GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(u);}
 static Button B(UpdateDialog u,string n){return (Button)G(u,n);}
 static bool Has(UpdateDialog u,string s){return (G(u,"heading").Text+"|"+G(u,"detail").Text).Contains(s);}
 static bool Wait(UpdateDialog u,string s){var t=System.Diagnostics.Stopwatch.StartNew();while(!Has(u,s)&&t.ElapsedMilliseconds<5000)Pump(5);return Has(u,s);} }
