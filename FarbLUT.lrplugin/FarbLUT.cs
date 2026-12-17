using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using PF = System.Windows.Media.PixelFormats;
using BS = System.Windows.Media.Imaging.BitmapSource;

class Lut {
 public string path;
 public int strength=100;
 int n;
 bool three;
 float[] data;
 float[] lo={0,0,0}, hi={1,1,1};
 public override string ToString(){return strength+" %    "+Path.GetFileName(path);}
 static float Num(string s){
  float v=float.Parse(s,NumberStyles.Float,CultureInfo.InvariantCulture);
  if(float.IsNaN(v)||float.IsInfinity(v))throw new FormatException();
  return v;
 }
 public Lut(string p){
  path=p;
  int k=0,line=0,channels=0,levels=0;
  try{
   foreach(string raw in File.ReadLines(p)){
    line++;
    string s=raw.Split('#')[0].Trim();
    if(s=="")continue;
    string[] a=s.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
    string key=a[0].ToUpperInvariant();
    if(key=="TITLE")continue;
    if(key=="LUT:"&&data==null){
     channels=int.Parse(a[1]);n=int.Parse(a[2]);levels=a.Length==4?int.Parse(a[3]):n;
     if(a.Length>4||(channels!=1&&channels!=3)||n<2||n>65536||levels<2||levels>65536)
      throw new Exception("Discreet-LUT mit 1 oder 3 ganzzahligen Tabellen erwartet.");
     data=new float[n*3];continue;
    }
    if(channels!=0){
     foreach(string token in a){
      int value=int.Parse(token);
      if(k>=channels*n||value<0||value>=levels)throw new FormatException();
      float y=(float)value/(levels-1);
      if(channels==1)data[3*k]=data[3*k+1]=data[3*k+2]=y;
      else data[3*(k%n)+k/n]=y;
      k++;
     }
     continue;
    }
    if(key=="LUT_3D_SIZE"||key=="LUT_1D_SIZE"){
     if(data!=null)throw new Exception("Kombinierte Tabellen bitte als separate LUTs laden.");
     three=key=="LUT_3D_SIZE"; n=int.Parse(a[1]);
     if(n<2||n>(three?129:1048576))throw new Exception("Ungültige Tabellengröße.");
     data=new float[3*(three?n*n*n:n)]; continue;
    }
    if(key=="DOMAIN_MIN"||key=="DOMAIN_MAX"){
     for(int c=0;c<3;c++)(key=="DOMAIN_MIN"?lo:hi)[c]=Num(a[c+1]); continue;
    }
    if(key=="LUT_1D_INPUT_RANGE"||key=="LUT_3D_INPUT_RANGE"){
     for(int c=0;c<3;c++){lo[c]=Num(a[1]);hi[c]=Num(a[2]);}continue;
    }
    if(data==null||a.Length!=3||k>=data.Length)throw new Exception("CUBE-Format oder Anzahl der Einträge ungültig.");
    foreach(string v in a)data[k++]=Num(v);
   }
   if(data==null||data.Length!=(channels==1?3*k:k))throw new Exception("Unvollständige LUT.");
   for(int c=0;c<3;c++)if(hi[c]<=lo[c])throw new Exception("Ungültiger Wertebereich.");
  }catch(Exception e){throw new Exception(Path.GetFileName(p)+", Zeile "+line+" – "+e.Message);}
 }
 static float Clip(float x){return x<0?0:x>1?1:x;}
 static float Mix(float a,float b,float x){return a+(b-a)*x;}
 float Pos(float x,int c){return Clip((x-lo[c])/(hi[c]-lo[c]))*(n-1);}
 float Curve(float x,int c){
  float u=Pos(x,c);int i=Math.Min((int)u,n-2);
  return Mix(data[3*i+c],data[3*i+c+3],u-i);
 }
 float Plane(int i,float x,float y){
  int j=i+3*n;
  return Mix(Mix(data[i],data[i+3],x),Mix(data[j],data[j+3],x),y);
 }
 float Cube(int i,float x,float y,float z){return Mix(Plane(i,x,y),Plane(i+3*n*n,x,y),z);}
 public void Apply(ref float r,ref float g,ref float b){
  if(strength==0)return;
  float R,G,B,t=strength*.01f;
  if(three){
   float x=Pos(r,0),y=Pos(g,1),z=Pos(b,2);
   int a=Math.Min((int)x,n-2),d=Math.Min((int)y,n-2),h=Math.Min((int)z,n-2);
   int i=3*(a+n*(d+n*h));x-=a;y-=d;z-=h;
   R=Cube(i,x,y,z);G=Cube(i+1,x,y,z);B=Cube(i+2,x,y,z);
  }else{R=Curve(r,0);G=Curve(g,1);B=Curve(b,2);}
  r=Clip(Mix(r,R,t));g=Clip(Mix(g,G,t));b=Clip(Mix(b,B,t));
 }
}
class Engine {
 public static void Transform(ushort[] pixels,Lut[] chain){
  Parallel.For(0,(pixels.Length+12287)/12288,block=>{
   int end=Math.Min(pixels.Length,(block+1)*12288);
   for(int i=block*12288;i<end;i+=3){
    float r=pixels[i]/65535f,g=pixels[i+1]/65535f,b=pixels[i+2]/65535f;
    foreach(Lut l in chain)l.Apply(ref r,ref g,ref b);
    pixels[i]=(ushort)(r*65535+.5);pixels[i+1]=(ushort)(g*65535+.5);pixels[i+2]=(ushort)(b*65535+.5);
   }
  });
 }
 public static void Process(string input,string output,Lut[] chain,string type="tif",int quality=92,bool filter=false){
  using(var stream=File.OpenRead(input)){
   var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnDemand).Frames[0];
   int w=frame.PixelWidth,h=frame.PixelHeight;
   bool high=frame.Format==PF.Rgb48;
   if(!high&&!filter)throw new Exception("16-Bit-RGB-TIFF erwartet. Erhalten: "+frame.Format);
   var pixels=new ushort[checked(w*h*3)];
   if(high)frame.CopyPixels(pixels,w*6,0);
   else{
    var rgb=new FormatConvertedBitmap(frame,PF.Rgb24,null,0);
    var bytes=new byte[pixels.Length];rgb.CopyPixels(bytes,w*3,0);
    for(int i=0;i<bytes.Length;i++)pixels[i]=(ushort)(bytes[i]*257);
   }
   Transform(pixels,chain);
   BS source;
   if(type=="jpg"||!high){
    var bytes=new byte[pixels.Length];
    for(int i=0;i<bytes.Length;i++)bytes[i]=(byte)((pixels[i]+128)/257);
    source=BS.Create(w,h,frame.DpiX,frame.DpiY,PF.Rgb24,null,bytes,w*3);
   }else source=BS.Create(w,h,frame.DpiX,frame.DpiY,PF.Rgb48,null,pixels,w*6);
   BitmapEncoder enc;
   if(type=="jpg")enc=new JpegBitmapEncoder{QualityLevel=Math.Max(1,Math.Min(100,quality))};
   else if(type=="png")enc=new PngBitmapEncoder();
   else if(type=="tif")enc=new TiffBitmapEncoder{Compression=TiffCompressOption.None};
   else throw new Exception("Format nicht unterstützt.");
   var meta=filter?frame.Metadata as BitmapMetadata:null;
   enc.Frames.Add(BitmapFrame.Create(source,null,meta,frame.ColorContexts));
   using(var dest=File.Open(output,FileMode.CreateNew,FileAccess.Write))enc.Save(dest);
  }
 }
 static void Filter(string job){
  string[] a=File.ReadAllLines(Path.Combine(job,"filter.txt"));
  string path=a[0],type=Path.GetExtension(path).ToLowerInvariant().TrimStart('.');
  if(type=="jpeg")type="jpg";if(type=="tiff")type="tif";
  int strength=int.Parse(a[2]);
  if(strength==0)return;
  var lut=new Lut(a[1]){strength=strength};
  string tmp=Path.Combine(Path.GetDirectoryName(path),".farblut-"+Guid.NewGuid().ToString("N")+".tmp");
  try{
   Process(path,tmp,new[]{lut},type,int.Parse(a[3]),true);
   File.Replace(tmp,path,null);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 [STAThread] public static int Main(string[] args){
  if(args.Length!=3)return 2;
  string job=args[0],plan=Path.Combine(job,"plan.txt"),err=Path.Combine(job,"error.txt");
  try{
   File.Delete(err);
   if(args[1]=="filter"){Filter(job);}else if(args[1]=="choose"){
    Application.EnableVisualStyles();
    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
    using(var ui=new Editor(Directory.GetFiles(job,"*.jpg*").FirstOrDefault()??Directory.GetFiles(job,"*.jpeg").First(),int.Parse(args[2]),job)){
     if(ui.ShowDialog()==DialogResult.OK){
      File.WriteAllText(Path.Combine(job,"type.txt"),ui.Extension);
      File.WriteAllText(Path.Combine(job,"quality.txt"),ui.Quality.ToString());
      File.WriteAllLines(plan,ui.chain.Select(l=>l.strength+"\t"+l.path).ToArray());
     }
    }
   }else if(args[1]=="apply"){
    var chain=File.ReadAllLines(plan).Select(line=>line.Split('\t')).Select(a=>new Lut(a[1]){strength=int.Parse(a[0])}).ToArray();
    string dir=Path.Combine(job,"bild"+int.Parse(args[2]));
    string format=Path.Combine(job,"type.txt");
    string ext=File.Exists(format)?File.ReadAllText(format):"tif";
    int quality=File.Exists(format)?int.Parse(File.ReadAllText(Path.Combine(job,"quality.txt"))):92;
    Process(Directory.GetFiles(dir,"*.tif*").Single(),Path.Combine(dir,"output.tmp"),chain,ext,quality);
    File.Move(Path.Combine(dir,"output.tmp"),Path.Combine(job,"result"+args[2]+"."+ext));
   }else return 2;
   return 0;
  }catch(Exception ex){File.WriteAllText(err,ex.GetBaseException().Message);return 1;}
 }
}

class Editor:Form {
 public List<Lut> chain=new List<Lut>();
 ListBox files=new ListBox(),list=new ListBox();
 PictureBox picture=new PictureBox();
 NumericUpDown amount=new NumericUpDown(),quality=new NumericUpDown();
 ComboBox format=new ComboBox();
 Button apply,add,up,down,remove,cancel,choose,reload;
 Label folder,status,available,order,level,qualityLabel;
 Bitmap before,after;
 ushort[] original;
 int stride;
 string root,settings;
 bool busy;
 CheckBox compare=new CheckBox();
 Lut candidate;
 Timer delay=new Timer{Interval=110};
 public string Extension{get{return new[]{"tif","jpg","png"}[format.SelectedIndex];}}
 public int Quality{get{return (int)quality.Value;}}
 Label Caption(string text){
  var l=new Label{Text=text,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
  l.UseMnemonic=false;Controls.Add(l);return l;
 }
 Button Btn(string text,Action action){
  var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=Color.White};
  b.FlatAppearance.BorderColor=Color.Silver;
  Controls.Add(b);b.Click+=(s,e)=>action();return b;
 }
 public Editor(string jpeg,int count,string job){
  settings=Path.Combine(job,"folder.txt");
  if(File.Exists(settings))root=File.ReadAllText(settings);
  Text="FarbLUT  2.0    /    Lightroom 5.5";StartPosition=FormStartPosition.CenterScreen;
  Font=new Font("Segoe UI",10);BackColor=Color.FromArgb(242,244,245);
  MinimumSize=new Size(880,570);ClientSize=new Size(1100,660);
  before=new Bitmap(jpeg);
  int w=before.Width,h=before.Height;
  after=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format24bppRgb);
  after.SetResolution(96,96);
  using(var g=Graphics.FromImage(after)){
   g.PageUnit=GraphicsUnit.Pixel;
   g.DrawImage(before,new Rectangle(0,0,w,h),0,0,w,h,GraphicsUnit.Pixel);
  }
  var bits=Lock();stride=bits.Stride;
  byte[] bytes=new byte[stride*h];
  System.Runtime.InteropServices.Marshal.Copy(bits.Scan0,bytes,0,bytes.Length);after.UnlockBits(bits);
  original=new ushort[w*h*3];
  for(int y=0;y<h;y++)for(int x=0;x<w;x++)for(int c=0;c<3;c++)
   original[(y*w+x)*3+c]=(ushort)(257*bytes[y*stride+x*3+2-c]);
  choose=Btn("Ordner wählen …",Choose);reload=Btn("Aktualisieren",Scan);
  folder=Caption("LUT-Ordner auswählen");available=Caption("Verfügbare LUTs");
  foreach(var box in new[]{files,list}){box.IntegralHeight=false;box.HorizontalScrollbar=true;Controls.Add(box);}
  delay.Tick+=(s,e)=>{delay.Stop();Preview();};
  files.SelectedIndexChanged+=(s,e)=>{
   if(busy)return;
   candidate=null;add.Enabled=false;delay.Stop();
   if(files.SelectedIndex>=0){status.Text="Vorschau wird berechnet …";delay.Start();}
   else Render();
  };
  files.DoubleClick+=(s,e)=>Add();
  add=Btn("+   LUT hinzufügen",Add);add.Enabled=false;
  order=Caption("Reihenfolge von oben nach unten");
  list.SelectedIndexChanged+=(s,e)=>{if(!busy&&list.SelectedIndex>=0){ClearCandidate();amount.Value=chain[list.SelectedIndex].strength;Render();}};
  up=Btn("Hoch",()=>Shift(-1));down=Btn("Runter",()=>Shift(1));
  remove=Btn("Entfernen",()=>{int i=list.SelectedIndex;if(i>=0){chain.RemoveAt(i);RefreshList(Math.Min(i,chain.Count-1));}});
  level=Caption("Stärke in %");Controls.Add(amount);
  amount.ValueChanged+=(s,e)=>{int i=list.SelectedIndex;if(!busy&&i>=0&&chain[i].strength!=amount.Value){chain[i].strength=(int)amount.Value;RefreshList(i);}};
  picture.BackColor=Color.FromArgb(28,30,32);picture.SizeMode=PictureBoxSizeMode.Zoom;picture.Image=before;Controls.Add(picture);
  compare.Text="Vorher anzeigen";Controls.Add(compare);
  compare.CheckedChanged+=(s,e)=>picture.Image=compare.Checked?before:after;
  status=Caption("Aktives Foto   ·   sRGB");
  format.DropDownStyle=ComboBoxStyle.DropDownList;format.Items.AddRange(new[]{"TIFF · 16 Bit","JPG","PNG · 16 Bit"});
  Controls.Add(format);qualityLabel=Caption("JPG-Qualität %");quality.Value=92;Controls.Add(quality);
  format.SelectedIndexChanged+=(s,e)=>quality.Visible=qualityLabel.Visible=format.SelectedIndex==1;
  format.SelectedIndex=0;
  cancel=Btn("Abbrechen",()=>DialogResult=DialogResult.Cancel);CancelButton=cancel;
  apply=Btn("Auf "+count+" Foto"+(count==1?"":"s")+" anwenden",()=>DialogResult=DialogResult.OK);
  apply.BackColor=Color.FromArgb(0,100,95);apply.ForeColor=Color.White;
  Resize+=(s,e)=>Arrange();Arrange();RefreshList(-1);
  Shown+=(s,e)=>{Activate();if(Directory.Exists(root))Scan();else Choose();};
 }
 void Arrange(){
  int w=ClientSize.Width,h=ClientSize.Height;
  if(w<800||h<500)return;
  int l=Math.Max(330,(int)(w*.34)),x=l+32,mid=90+(int)((h-308)*.60);
  choose.SetBounds(16,12,158,32);reload.SetBounds(182,12,145,32);folder.SetBounds(340,14,w-356,28);
  available.SetBounds(16,51,l,27);files.SetBounds(16,80,l,mid-80);add.SetBounds(16,mid+7,l,32);
  order.SetBounds(16,mid+45,l,26);list.SetBounds(16,mid+73,l,h-mid-224);
  int a=(l-16)/3;up.SetBounds(16,h-144,a,32);down.SetBounds(24+a,h-144,a,32);remove.SetBounds(32+2*a,h-144,l-16-2*a,32);
  level.SetBounds(16,h-101,120,28);amount.SetBounds(140,h-101,90,28);
  picture.SetBounds(x,56,w-x-16,h-165);
  compare.SetBounds(x,h-101,160,28);status.SetBounds(x+162,h-101,w-x-178,28);
  format.SetBounds(16,h-49,145,30);qualityLabel.SetBounds(172,h-49,116,26);quality.SetBounds(290,h-49,80,28);
  cancel.SetBounds(w-382,h-53,120,36);apply.SetBounds(w-252,h-53,236,36);
 }
 System.Drawing.Imaging.BitmapData Lock(){
  return after.LockBits(new Rectangle(0,0,after.Width,after.Height),System.Drawing.Imaging.ImageLockMode.ReadWrite,after.PixelFormat);
 }
 void Choose(){
  using(var dlg=new FolderBrowserDialog{Description="Ordner mit .cube- oder .lut-Dateien auswählen",ShowNewFolderButton=false}){
   if(root!=null)dlg.SelectedPath=root;
   if(dlg.ShowDialog(this)!=DialogResult.OK)return;
   root=dlg.SelectedPath;File.WriteAllText(settings,root);Scan();
  }
 }
 public static List<string> Discover(string path,out int skipped){
  skipped=0;var stack=new Stack<string>();stack.Push(path);
  var names=new List<string>();
  int start=path.TrimEnd('\\','/').Length+1;
  while(stack.Count>0){
   string dir=stack.Pop();
   try{
    foreach(var f in Directory.GetFiles(dir)){
     string ext=Path.GetExtension(f).ToLowerInvariant();
     if(ext==".cube"||ext==".lut")names.Add(f.Substring(start));
    }
    foreach(var d in Directory.GetDirectories(dir)){
     var attr=File.GetAttributes(d);
     if((attr&FileAttributes.ReparsePoint)==0||((int)attr&0x400000)!=0)stack.Push(d);
     else skipped++;
    }
   }catch(IOException){skipped++;}catch(UnauthorizedAccessException){skipped++;}
  }
  names.Sort(StringComparer.CurrentCultureIgnoreCase);return names;
 }
 void Scan(){
  if(!Directory.Exists(root)){Choose();return;}
  ClearCandidate();folder.Text=root;
  int skipped;var names=Discover(root,out skipped);
  files.BeginUpdate();files.Items.Clear();files.Items.AddRange(names.ToArray());files.EndUpdate();
  available.Text="Verfügbare LUTs  ("+names.Count+")"+(skipped>0?"   ·   "+skipped+" Ordner übersprungen":"");
  Render();
 }
 void ClearCandidate(){
  delay.Stop();candidate=null;add.Enabled=false;
  busy=true;files.ClearSelected();busy=false;
 }
 void Preview(){
  if(files.SelectedItem==null)return;
  try{
   candidate=new Lut(Path.Combine(root,(string)files.SelectedItem));
   compare.Checked=false;add.Enabled=true;Render();
  }catch(Exception e){candidate=null;Render();status.Text=e.Message;}
 }
 void Add(){
  delay.Stop();if(candidate==null)Preview();
  if(candidate==null)return;
  chain.Add(candidate);RefreshList(chain.Count-1);
 }
 void Shift(int d){
  int i=list.SelectedIndex,j=i+d;if(i<0||j<0||j>=chain.Count)return;
  var a=chain[i];chain.RemoveAt(i);chain.Insert(j,a);RefreshList(j);
 }
 void RefreshList(int index){
  ClearCandidate();
  busy=true;list.Items.Clear();list.Items.AddRange(chain.Cast<object>().ToArray());list.SelectedIndex=index;
  amount.Enabled=apply.Enabled=up.Enabled=down.Enabled=remove.Enabled=index>=0;
  if(index>=0)amount.Value=chain[index].strength;busy=false;
  Render();
 }
 void Render(){
  status.Text=candidate==null?"Ausgabe  ·  "+chain.Count+" LUTs  ·  sRGB":"Nur Vorschau  ·  zum Übernehmen hinzufügen";
  var values=(ushort[])original.Clone();
  Engine.Transform(values,candidate==null?chain.ToArray():chain.Concat(new[]{candidate}).ToArray());
  int w=after.Width,h=after.Height;var bytes=new byte[stride*h];
  for(int y=0;y<h;y++)for(int x=0;x<w;x++)for(int c=0;c<3;c++)
   bytes[y*stride+x*3+2-c]=(byte)((values[(y*w+x)*3+c]+128)/257);
  var bits=Lock();System.Runtime.InteropServices.Marshal.Copy(bytes,0,bits.Scan0,bytes.Length);after.UnlockBits(bits);
  picture.Image=compare.Checked?before:after;picture.Invalidate();
 }
 protected override void Dispose(bool disposing){
  if(disposing){delay.Dispose();if(before!=null)before.Dispose();if(after!=null)after.Dispose();}base.Dispose(disposing);
 }
}
