# Brightens only the walls of the four exact concepts (always from _before). P = wall outlines, X = cut out, L = thin rods cut out.
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;using System.Drawing;using System.Drawing.Imaging;using System.Runtime.InteropServices;
public static class Wall{
 static PointF[] P(string s){var a=s.Split(' ');var r=new PointF[a.Length];for(int i=0;i<a.Length;i++){var c=a[i].Split(',');r[i]=new PointF(float.Parse(c[0]),float.Parse(c[1]));}return r;}
 static byte[] Get(Bitmap b){var d=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);var o=new byte[d.Stride*b.Height];Marshal.Copy(d.Scan0,o,0,o.Length);b.UnlockBits(d);return o;}
 public static string Do(string src,string dst,double gamma,string[] walls,string[] cut,string[] rods){
  Bitmap b;using(var t=new Bitmap(src))b=new Bitmap(t);int w=b.Width,h=b.Height;
  var m=new Bitmap(w,h);using(var g=Graphics.FromImage(m)){g.Clear(Color.Black);
   foreach(var s in walls)g.FillPolygon(Brushes.White,P(s));foreach(var s in cut)g.FillPolygon(Brushes.Black,P(s));
   using(var p=new Pen(Color.Black,17))foreach(var s in rods)g.DrawLines(p,P(s));}
  var mk=Get(m);var a=new float[w*h];for(int i=0;i<a.Length;i++)a[i]=mk[i*4]/255f;
  for(int k=0;k<2;k++){a=Blur(a,w,h,1,3);a=Blur(a,w,h,w,3);}
  var px=Get(b);double before=0,after=0;long n=0;
  for(int i=0;i<a.Length;i++){float q=a[i];if(q<=0)continue;int j=i*4;double l=(.114*px[j]+.587*px[j+1]+.299*px[j+2])/255;
   double k=1+(Math.Pow(Math.Max(l,.03),gamma)/Math.Max(l,.03)-1)*q*(1-l);
   if(q>.99){before+=l;after+=l*k;n++;}
   for(int c=0;c<3;c++)px[j+c]=(byte)Math.Min(255,px[j+c]*k+.5);}
  var d=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);Marshal.Copy(px,0,d.Scan0,px.Length);b.UnlockBits(d);
  b.Save(dst,ImageFormat.Png);return string.Format("{0}: wall {1:0.000} -> {2:0.000}",System.IO.Path.GetFileName(dst),before/n,after/n);}
 static float[] Blur(float[] a,int w,int h,int step,int r){var o=new float[a.Length];for(int y=0;y<h;y++)for(int x=0;x<w;x++){float s=0;for(int k=-r;k<=r;k++){int X=x,Y=y;if(step==1)X=Math.Min(w-1,Math.Max(0,x+k));else Y=Math.Min(h-1,Math.Max(0,y+k));s+=a[Y*w+X];}o[y*w+x]=s/(2*r+1);}return o;}
}
'@
$d=$PSScriptRoot
function Fix($n,$g,$P,$X,$L){ [Wall]::Do("$d\_before\$n.png","$d\$n.png",$g,[string[]]$P,[string[]]$X,[string[]]$L) }
Fix 'ALX_01_lead_bellows' 0.68 @('0,0 165,0 175,36 270,36 300,300 150,300 145,268 0,268','522,0 960,0 930,66 868,60 766,78 766,178 543,178','1050,80 1050,0 1536,0 1536,990 1330,845 1215,905 1157,830 1157,740 1180,620 1205,380 1045,335') @('1210,0 1252,0 1162,740 1120,715') @('578,0 598,310','618,0 632,340','672,0 685,390','737,0 742,460','766,0 767,210','829,0 826,470','1066,0 1035,365')
Fix 'ALX_02_silver_steam_jump' 0.68 @('75,45 75,0 157,0 180,240 200,420 235,830 200,860 150,830 0,960 0,500 60,500 150,470 190,380 170,310 60,265 20,45','480,0 600,0 600,45 700,92 733,92 733,125 540,120 540,480 490,480','578,165 735,165 735,330 640,370 610,420 612,480 590,480','1057,0 1470,0 1412,385 1290,300 1060,270 1055,325 1018,325 1018,145 962,130 962,77 1050,58') @('575,245 670,245 670,278 575,312') @('1084,0 1066,270','1120,0 1102,285','1145,0 1122,335','1210,0 1178,305','1262,0 1230,300','1278,0 1243,300','1312,0 1275,335','1363,0 1322,375','1410,0 1373,385')
Fix 'ALX_03_red_furnace_pots' 0.70 @('985,0 1536,0 1536,1024 1280,1024 1420,640 1300,620 1270,480 1180,390 1060,270 962,230','0,0 510,0 430,135 385,180 330,195 215,235 175,235 60,310 0,335') @() @('55,0 215,255','80,0 228,250','180,0 325,280','205,0 338,275','300,0 368,185','320,0 385,180','0,90 160,330','0,120 172,330','0,245 90,370')
Fix 'ALX_04_gold_four_circles' 0.74 @('0,0 650,0 650,150 600,180 410,235 395,300 390,380 265,410 240,435 155,470 160,510 235,522 393,480 388,620 340,700 340,800 400,850 345,900 235,1024 0,1024','712,0 1030,0 1030,60 705,145','1050,0 1340,0 1340,12 1050,68','460,275 600,247 652,247 652,460 480,480 460,400 540,380 445,365','715,225 1025,187 1025,285 940,300 940,325 745,325 745,460 720,460','1045,185 1290,150 1270,240 1240,390 1182,400 1178,248 1045,262') @('262,412 262,230 285,165 318,133 350,160 370,220 372,385') @('1040,0 1022,290','1188,150 1172,250')
