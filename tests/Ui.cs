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
  Ok(FileActions.Data((string)file.Tag).GetFileDropList()[0]==(string)file.Tag,"dragging offers the file");
  if(Environment.GetEnvironmentVariable("CI")!=null){ FileActions.Recycle(IntPtr.Zero,Path.Combine(dir,"Kick.wav")); Ok(!File.Exists(Path.Combine(dir,"Kick.wav")),"delete"); }
  } finally { Directory.Delete(dir,true); }
  return f; } }
