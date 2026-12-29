using System; using System.Drawing; using System.Reflection; using System.Windows.Forms; using SampCheck;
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
  return f; } }
