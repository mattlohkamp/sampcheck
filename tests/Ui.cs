using System; using System.IO; using System.Drawing; using System.Reflection; using System.Windows.Forms; using SampCheck;
class U { static int f=0; static void Ok(bool c,string s){Console.WriteLine((c?"ok   ":"FAIL ")+s); if(!c)f++;}
 static void M(Control c,string n,float x,float y){typeof(Control).GetMethod(n,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(c,new object[]{new MouseEventArgs(MouseButtons.Left,1,(int)Math.Round(x),(int)Math.Round(y),0)});}
 static PointF[] Pts(Control c){return (PointF[])c.GetType().GetMethod("Points",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(c,null);}
 static void Drag(Control c,PointF a,float x,float y){M(c,"OnMouseDown",a.X,a.Y);M(c,"OnMouseMove",x,y);M(c,"OnMouseUp",x,y);}
 [STAThread] static int Main(){
  Theme.Set(Look.Dark); Ok(Theme.Dark&&Theme.Text.GetBrightness()>Theme.Back.GetBrightness(),"dark is light on dark");
  var e=new Envelope{A=0,D=1,S=.5,R=.2}; var v=new EnvelopeView(e){Dock=DockStyle.None,Size=new Size(828,180)}; int ed=0; v.Edited+=delegate{ed++;};
  var p=Pts(v); Drag(v,p[2],p[2].X+50,p[2].Y-30); var q=Pts(v);
  Ok(Math.Abs(q[2].X-p[2].X-50)<1.5&&Math.Abs(q[2].Y-p[2].Y+30)<1.5&&e.A==0&&e.R==.2,"decay point follows the mouse: D="+e.D+" S="+e.S);
  p=q; Drag(v,p[1],p[1].X+40,p[1].Y+60); q=Pts(v); double d=e.D,s=e.S; Ok(Math.Abs(q[1].X-p[1].X-40)<1.5&&Math.Abs(q[1].Y-p[1].Y-60)<1.5&&e.S==s&&v.Volume<.7,"attack point sets the volume too, and the sustain goes along: A="+e.A+" volume="+v.Volume);
  p=q; Drag(v,p[3],p[3].X+90,p[3].Y+20); q=Pts(v); Ok(Math.Abs(q[3].Y-p[3].Y-20)<1.5&&q[3].X==p[3].X&&e.D==d,"hold point moves only up and down: S="+e.S);
  p=q; Drag(v,p[4],p[4].X+60,p[4].Y); q=Pts(v); Ok(Math.Abs(q[4].X-p[4].X-60)<1.5,"release point: R="+e.R);
  Drag(v,q[4],-500,-500); Ok(e.R==0,"far outside clamps"); q=Pts(v); Drag(v,q[4],q[4].X+30,q[4].Y); Ok(e.R>0,"release can be pulled back out from 0"); Ok(ed>=6,"edits reported");
  var en=new Engine(); var k=new Piano(en){Dock=DockStyle.None,Size=new Size(828,78)}; float w=828f/36;
  M(k,"OnMouseDown",w*14.5f,70); Ok(en.IsDown(60),"piano click plays C4"); M(k,"OnMouseMove",w*15.5f,70); Ok(!en.IsDown(60)&&en.IsDown(62),"sliding moves to D4"); M(k,"OnMouseUp",0,0); Ok(!en.IsDown(62),"letting go stops it");
  // the playheads, over a silent wave of 1000 samples, 400 pixels wide
  var wv=new WaveView{Dock=DockStyle.None,Size=new Size(400,100)}; wv.Show(new Wave{Path="1",Rate=1000,Data=new float[1000],LoopStart=500,LoopEnd=749},Join.Smooth,LoopMode.Section);
  Func<int,bool> lit=x=>{using(var b=new Bitmap(400,100)){wv.DrawToBitmap(b,new Rectangle(0,0,400,100)); return b.GetPixel(x,20).R>150;}};
  Func<double,System.Collections.Generic.List<Head>> head=at=>new System.Collections.Generic.List<Head>{new Head{Pos=at,Level=1}};
  Ok(!lit(100),"no playhead at first"); wv.ShowHeads(head(250)); Ok(lit(100)&&!lit(300),"playhead is where the note is"); wv.ShowHeads(head(750)); Ok(!lit(100)&&lit(300),"and leaves no trail");
  wv.FitLoop=true; wv.ShowHeads(head(625)); Ok(lit(200),"it follows the loop-only view"); wv.ShowHeads(new System.Collections.Generic.List<Head>()); Ok(!lit(200),"and goes");
  // the play count's bubble: how much of the corner before pixel x is solid loop green
  Func<int,int> green=x=>{using(var b=new Bitmap(400,100)){wv.DrawToBitmap(b,new Rectangle(0,0,400,100)); int n=0; for(int i=Math.Max(0,x-40);i<x-3;i++) for(int j=42;j<58;j++){var g1=b.GetPixel(i,j); if(g1.G>200&&g1.R<140) n++;} return n;}};
  Func<uint,Wave> counted=n=>new Wave{Path="1",Rate=1000,Data=new float[1000],LoopStart=500,LoopEnd=749,LoopCount=n}; wv.FitLoop=false;
  wv.Show(counted(0),Join.Smooth,LoopMode.Section); Ok(green(300)==0,"an endless loop has no bubble"); wv.Show(counted(4),Join.Smooth,LoopMode.Section); int solid=green(300); Ok(solid>100&&green(200)==0&&green(400)==0,"a counted one has it at its right edge");
  wv.Show(counted(4),Join.Smooth,LoopMode.Section,LoopWay.Forward); int line=green(300); Ok(line>0&&line<solid/2,"only an outline when another type is chosen"); wv.Show(counted(4),Join.Smooth,LoopMode.Off); Ok(green(300)==0&&green(400)==0,"and nothing is green with looping off"); var cant=counted(4); cant.LoopFails=true; wv.Show(cant,Join.Smooth,LoopMode.Section); Ok(green(300)==0&&green(400)==0,"or for a loop that can't be played"); wv.Show(counted(4),Join.Smooth,LoopMode.Whole); Ok(green(300)==0&&green(400)==0,"and gone when the whole file loops");
  wv.Show(counted(4),Join.Smooth,LoopMode.Section); wv.ZoomTo(4,250); Ok(green(400)>100,"it stays in view while the loop runs off the edge"); wv.PanTo(0); Ok(green(400)==0,"and goes when the loop is out of sight"); wv.FitLoop=true; Ok(green(400)>100,"it is there with the loop fitted");
  wv.Show(new Wave{Path="1",Rate=1000,Data=new float[1000],LoopStart=500,LoopEnd=749},Join.Smooth,LoopMode.Section);
  // zooming and moving: 400 pixels wide, over 1000 samples
  double vs=0,vc=0; Func<double,double,bool> view=(a,b)=>{wv.Range(out vs,out vc); return Math.Abs(vs-a)<2.6&&Math.Abs(vc-b)<.01;}; int told2=0; wv.ViewChanged+=()=>told2++;
  wv.Wheel(120,200,false); Ok(!wv.FitLoop&&Math.Abs(wv.Zoom-5)<1e-9&&view(525,200),"the wheel zooms on from the fitted loop"); wv.FitLoop=false; Ok(view(0,1000)&&wv.Zoom==1,"fit shows everything");
  wv.Wheel(120,100,false); Ok(view(50,800)&&told2>=3,"zooming in keeps what is under the mouse in place"); wv.Wheel(-120,100,false); Ok(view(0,1000)&&wv.Zoom==1,"and zooming out goes back to fit"); wv.Wheel(-120,100,false); Ok(wv.Zoom==1,"but no further");
  wv.ZoomTo(4,200); Ok(view(375,250),"a level from the list zooms on the middle"); wv.ShowHeads(head(500)); Ok(lit(200),"the playhead follows"); wv.ShowHeads(head(900)); Ok(!lit(200)&&!lit(399),"or is out of sight");
  wv.Wheel(120,0,true); Ok(view(400,250),"sideways moves along"); Drag(wv,new PointF(100,50),20,50); Ok(view(450,250),"dragging left moves on"); M(wv,"OnMouseMove",300,50); Ok(view(450,250),"until it is let go"); Drag(wv,new PointF(0,50),5000,50); Ok(view(0,250),"and stops at the start"); wv.PanTo(1e9); Ok(view(750,250),"and at the end");
  for(int i=0;i<60;i++) wv.Wheel(120,200,false); double most=wv.Zoom; Ok(most>=8&&most<=1000&&lit(5)==false,"zooming in ends at single samples: "+most.ToString("0")+" times"); wv.Range(out vs,out vc); double keep=vs;
  wv.Show(new Wave{Path="1",Rate=1000,Data=new float[1000]},Join.Smooth,LoopMode.Section); wv.Range(out vs,out vc); Ok(wv.Zoom==most&&vs==keep,"the same file loaded again stays zoomed"); wv.Show(new Wave{Path="2",Rate=1000,Data=new float[300]},Join.Smooth,LoopMode.Section); Ok(wv.Zoom==1&&view(0,300),"another one is shown whole");
  var rn=new Random(3); var noise=new float[5000]; for(int i=0;i<5000;i++) noise[i]=(float)(rn.NextDouble()*3-1.5); wv.Show(new Wave{Path="3",Rate=1000,Data=noise},Join.Smooth,LoopMode.Section); bool exact=true;
  for(int i=0;i<2000;i++){int a=rn.Next(5000),b=a+rn.Next(5001-a); var ar=new object[]{noise,0,a,b,0.0,0.0}; typeof(WaveView).GetMethod("Peaks",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(wv,ar); double mn=a<b?double.MaxValue:0,mx=a<b?double.MinValue:0; for(int o=a;o<b;o++){mn=Math.Min(mn,noise[o]);mx=Math.Max(mx,noise[o]);} exact&=mn==(double)ar[4]&&mx==(double)ar[5];} Ok(exact,"the kept peaks are exact");
  wv.Keep("4",4,300); wv.Show(new Wave{Path="4",Rate=1000,Data=new float[1000]},Join.Smooth,LoopMode.Section); Ok(view(300,250)&&wv.Start==300,"a file can open where it was last time"); wv.Keep("5",1e9,300); wv.Show(new Wave{Path="5",Rate=1000,Data=new float[100]},Join.Smooth,LoopMode.Section); Ok(wv.Zoom<=1000&&wv.Zoom>1,"but no further in than it goes"); wv.Keep("6",4,300); wv.Show(new Wave{Path="7",Rate=1000,Data=new float[1000]},Join.Smooth,LoopMode.Section); Ok(view(0,1000),"and another file is shown whole");
  wv.Show(null,Join.Smooth,LoopMode.Off); wv.Wheel(120,5,false); wv.Wheel(120,5,true); Drag(wv,new PointF(5,5),50,5); wv.PanTo(9); Ok(wv.Zoom==1,"and with no file nothing happens");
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
  int opened=0,wrong=0; Action<TreeNodeCollection> icons=null; icons=ns=>{foreach(TreeNode n in ns)if(n.Nodes.Count>0){if(n.IsExpanded)opened++;if(n.StateImageIndex!=(n.IsExpanded?5:4))wrong++;icons(n.Nodes);}};
  icons(t.Nodes); Ok(opened>2&&wrong==0,"every folder's icon shows whether it is open: "+opened+" open"); int was=picks;
  TreeNode drums=null, loaded=null; foreach(TreeNode n in folder.Nodes) if(n.Text=="drums") drums=n; else if(n.Text=="Kick.wav") loaded=n; bool wasOpen=drums.IsExpanded; t.SelectedNode=drums.Nodes[0]; was=picks; t.Watch(((string)loaded.Tag).ToUpper()); t.CloseFolders(); opened=0; icons(t.Nodes); int above=0; for(var n=loaded.Parent;n!=null;n=n.Parent) above++;
  Ok(wasOpen&&!drums.IsExpanded&&folder.IsExpanded&&loaded.IsVisible&&above>1&&opened==above&&wrong==0&&picks==was,"collapse leaves only the folders open that lead to the loaded file, and plays nothing"); drums.Expand(); t.Watch(null);
  t.CloseFolders(); opened=0; icons(t.Nodes); Ok(opened==0&&wrong==0,"and that it was closed"); bool shut=true; foreach(TreeNode n in t.Nodes) shut&=!n.IsExpanded; Ok(shut&&picks==was,"with nothing loaded it closes every folder");
  { var spot=new Point(50,50); t.Mouse=()=>spot; var on=t.SelectedNode; was=picks; Action<int> mouse=msg=>{var mm=Message.Create(t.Handle,msg,IntPtr.Zero,(IntPtr)(5<<16|30)); typeof(FolderTree).GetMethod("WndProc",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(t,new object[]{mm});};
    mouse(0x207); bool held=t.Panning; spot.Y+=40; Pump(80); held&=t.Panning; mouse(0x208); Ok(held&&!t.Panning,"holding the middle button and moving scrolls until it is let go");
    mouse(0x207); mouse(0x208); held=t.Panning; mouse(0x201); mouse(0x202); Ok(held&&!t.Panning&&t.SelectedNode==on&&picks==was,"a middle click scrolls until the next click, which picks nothing"); }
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
  string cave=Path.Combine(live,"cave"); Directory.CreateDirectory(cave); File.WriteAllText(Path.Combine(cave,"h.wav"),"h"); File.SetAttributes(cave,FileAttributes.Directory|FileAttributes.Hidden); Pump(1300);
  Ok(names()=="inner zoo b.wav d.wav ","hidden folders are left out"); t.ShowHidden=true; Ok(Until(()=>names()=="cave inner zoo b.wav d.wav ")&&picks==was,"unless they are asked for, and then in order");
  t.ShowHidden=false; Ok(names()=="inner zoo b.wav d.wav ","and they go again"); Pump(1300); Ok(names()=="inner zoo b.wav d.wav ","and stay gone");
  t.Go(Path.Combine(cave,"h.wav")); lf=t.SelectedNode.Parent.Parent; was=picks; Pump(1300); Ok(names()=="inner zoo b.wav d.wav cave "&&t.SelectedNode.Text=="h.wav","one opened by its path stays");
  t.ShowHidden=true; Directory.CreateDirectory(Path.Combine(live,"dub")); Ok(Until(()=>names()=="dub inner zoo b.wav d.wav cave "),"and does not upset the order of the rest"); t.ShowHidden=false; Ok(t.SelectedNode.Text=="h.wav"&&picks==was,"turning it off keeps the folder in use");
  t.Reload(lf); t.SelectedNode=lf; Ok(names()=="dub inner zoo b.wav d.wav ","a refresh leaves it out again");
  string wf=Path.Combine(live,"d.wav"); int told=0; t.FileChanged+=x=>{if(x==wf)told++;}; t.Watch(wf); Pump(1200); Ok(told==0,"an unchanged file is not reported");
  File.WriteAllText(wf,"new contents"); Ok(Until(()=>told==1),"the loaded file is reported when it changes");
  lf.Collapse(); File.Delete(wf); Pump(1200); int gone=told; File.WriteAllText(wf,"written again"); Ok(gone==1&&Until(()=>told==2),"also when it is deleted and written again, in a closed folder"); Pump(1200); Ok(told==2,"once each time"); lf.Expand();
  bool moves=false; for(int i=0;i<20&&!moves;i++) try{Directory.Move(live,live+"2");moves=true;}catch(IOException){Pump(20);} Ok(moves&&Until(()=>lf.TreeView==null),"a folder with an open folder in it can still be renamed by others");
  // opened again as it was
  for(int i=0;i<60;i++) File.WriteAllText(Path.Combine(dir,"drums","x"+i+".wav"),"x"); t.Go(Path.Combine(dir,"drums")); var wasOpen2=t.OpenFolders; string topped=Path.Combine(dir,"drums","x30.wav"); form.ClientSize=new Size(300,200); t.PutBack(wasOpen2,topped);
  Ok(t.TopPath==topped&&Array.IndexOf(wasOpen2,Path.Combine(dir,"drums"))>Array.IndexOf(wasOpen2,dir),"the list says what is open and how far it is scrolled");
  using(var t2=new FolderTree()){var form2=new Form{ClientSize=new Size(300,200)}; form2.Controls.Add(t2); hh=form2.Handle; hh=t2.Handle; int p2=0; t2.FilePicked+=x=>p2++; t2.PutBack(wasOpen2,topped); Ok(string.Join("|",t2.OpenFolders)==string.Join("|",wasOpen2)&&t2.TopPath==topped&&p2==0,"a new one opens and scrolls the same way, and plays nothing");
    string at2=t2.TopPath; t2.PutBack(new[]{Path.Combine(dir,"gone"),"Q","\\\\nowhere\\share"},Path.Combine(dir,"gone","y.wav")); Ok(t2.TopPath==at2,"what is gone is skipped");}
  File.SetAttributes(Path.Combine(dir,"drums"),FileAttributes.Hidden); using(var t3=new FolderTree()){var form3=new Form{ClientSize=new Size(300,200)}; form3.Controls.Add(t3); hh=form3.Handle; hh=t3.Handle; t3.PutBack(wasOpen2,topped); Ok(t3.OpenFolders.Length==wasOpen2.Length&&t3.TopPath==topped,"a hidden folder that was open is opened too");} File.SetAttributes(Path.Combine(dir,"drums"),FileAttributes.Normal);
  for(int i=0;i<60;i++) File.Delete(Path.Combine(dir,"drums","x"+i+".wav")); t.Go(dir); was=picks;
  // drives that come and go
  Func<string> tops=()=>{var s1=""; foreach(TreeNode n in t.Nodes) s1+=n.Text[0]; return s1;}; string real=tops(); var hidden=t.Drives; string home=Path.GetPathRoot(dir); was=picks;
  t.Drives=()=>new[]{"A:\\",home,"Z:\\"}; string all="A"+(home[0]=='A'?"":home.Substring(0,1))+(home[0]=='Z'?"":"Z"); Ok(Until(()=>tops()==all),"drives appear in order, and those that are gone disappear");
  t.Go(dir); t.Drives=()=>new[]{"Z:\\"}; Ok(Until(()=>tops()=="Z")&&picks==was,"even the one in use, which plays nothing"); t.Drives=hidden; Ok(Until(()=>tops()==real),"and they come back");
  // the samples that come with the app
  string demo=Path.Combine(dir,"Demo"); Directory.CreateDirectory(demo); File.WriteAllText(Path.Combine(demo,"d.wav"),"d"); t.Samples=demo; Ok(t.Nodes[0].Text=="Demo"&&tops()=="D"+real,"the samples folder is above the drives");
  was=picks; Ok(t.Go(Path.Combine(demo,"d.wav"))==null&&picks==was+1&&t.SelectedNode.Parent==t.Nodes[0],"a file in it opens there, not under its drive"); t.Go(Path.Combine(demo,"d.wav")); Ok(picks==was+2,"and opens again when asked for again");
  Ok(t.Go(Path.Combine(dir,"drums"))==null&&t.SelectedNode.Parent!=t.Nodes[0]&&t.SelectedNode.Text=="drums","other folders are still under their drive");
  t.Drives=()=>new[]{"Z:\\"}; Ok(Until(()=>tops()=="DZ"),"it stays when drives go"); t.Drives=hidden; Ok(Until(()=>tops()=="D"+real),"and stays first when they come back");
  Directory.Move(demo,demo+"2"); Ok(Until(()=>tops()==real),"it goes if the folder does"); Directory.Move(demo+"2",demo); Ok(Until(()=>tops()=="D"+real),"and comes back with it"); t.Samples=null; Ok(tops()==real,"without one there are only drives");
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
  // the dots that bend the envelope's lines
  { var be=new Envelope{A=0,D=2,S=.5,R=2}; var bv=new EnvelopeView(be){Dock=DockStyle.None,Size=new Size(828,180)}; int told3=0; bv.Edited+=delegate{told3++;}; Func<int,PointF> dot=i=>{var bp=Pts(bv); var c=i==0?be.Attack:i==1?be.Decay:be.Release; var a=bp[i==2?3:i]; var b=bp[i==2?4:i+1]; return new PointF((a.X+b.X)/2,a.Y+(b.Y-a.Y)*(float)c.Middle);};
    Action<PointF> right=q2=>typeof(Control).GetMethod("OnMouseDown",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(bv,new object[]{new MouseEventArgs(MouseButtons.Right,1,(int)Math.Round(q2.X),(int)Math.Round(q2.Y),0)});
    var o=dot(1); Drag(bv,o,o.X+40,o.Y+20); Ok(Math.Abs(dot(1).Y-o.Y-20)<1.5&&be.Decay.Tension>0&&be.D==2&&be.S==.5&&be.Release.Tension==0,"a dot follows the mouse up and down, and nothing else moves");
    o=dot(2); Drag(bv,o,o.X,o.Y-20); Ok(be.Release.Tension<0&&be.Decay.Tension>0,"each line has its own"); told3=0; right(dot(1)); Ok(be.Decay.Tension==0&&be.Release.Tension<0&&told3==1,"a right click straightens one line");
    var bq=Pts(bv); right(new PointF(bq[2].X,bq[2].Y)); Ok(be.D==2&&be.S==.5&&be.Release.Tension<0,"and does nothing to a point"); Drag(bv,bq[2],bq[2].X+30,bq[2].Y); Ok(be.D>2,"the points can still be dragged");
    be.A=.3; bv.Volume=1; bq=Pts(bv); Drag(bv,new PointF(bq[1].X+4,bq[1].Y+3),bq[1].X+4,bq[1].Y+63); Ok(Math.Abs(be.A-.3)<.0006&&bv.Volume<.7,"a point taken by its edge doesn't jump, so straight down leaves the attack alone: A="+be.A);
    be.A=0; bv.Volume=1; be.S=1; o=dot(1); Drag(bv,o,o.X,o.Y+40); Ok(be.Decay.Tension==0,"a level line has no dot"); o=dot(0); Drag(bv,o,o.X,o.Y-30); Ok(be.Attack.Tension==0,"nor has one that takes no time");
    foreach(double quick in new[]{.001,.013}){ be.A=quick; be.Attack.Tension=0; o=dot(0); Drag(bv,o,o.X,o.Y-30); bool bent=be.Attack.Tension>0&&be.A==quick; Drag(bv,dot(0),o.X,-500); bool far=be.Attack.Tension==10&&be.A==quick; right(dot(0)); Ok(bent&&far&&be.Attack.Tension==0,"an attack of "+quick*1000+" ms can be bent, all the way, and straightened"); } bv.Dispose(); }
  // light and dark
  { var win=new Form(); string spot=Path.Combine(Path.GetTempPath(),"sampcheck-theme"); Directory.CreateDirectory(spot); File.WriteAllText(Path.Combine(spot,"a.wav"),""); var lst=new FolderTree(); win.Controls.Add(lst); var pic=new WaveView(); win.Controls.Add(pic); var hnd=win.Handle; hnd=lst.Handle; lst.Go(Path.Combine(spot,"a.wav")); int more=0; lst.FilePicked+=x=>more++; var one=lst.SelectedNode;
    Theme.Set(Look.Light); Theme.Apply(win);
    Ok(!Theme.Dark&&lst.BackColor==SystemColors.Window&&pic.BackColor==SystemColors.Window&&win.BackColor==SystemColors.Control,"light uses Windows' own colours");
    Ok(one.TreeView==lst&&lst.SelectedNode==one&&one.Parent.IsExpanded&&more==0&&one.ForeColor==Theme.Wave,"the list stays open, and nothing plays again");
    Theme.WindowsIsDark=()=>true; Ok(Theme.Set(Look.Windows)&&Theme.Dark&&!Theme.Set(Look.Windows),"it follows Windows into the dark, once"); Theme.WindowsIsDark=()=>false; Ok(Theme.Set(Look.Windows)&&!Theme.Dark&&Theme.Set(Look.Dark)&&Theme.Dark,"and out, unless told to stay dark");
    win.Dispose(); Directory.Delete(spot,true); }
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
