using System;using System.IO;using System.Text;using System.Drawing;using System.Drawing.Imaging;using System.Globalization;using System.ComponentModel;using System.Runtime.InteropServices;
namespace EanEtikety {
 public sealed class ZebraSettings {
  public bool Enabled;public double Dpi=300;public decimal? Darkness;
  public ZebraSettings Copy(){return (ZebraSettings)MemberwiseClone();}
  public void Validate(){if(double.IsNaN(Dpi)||double.IsInfinity(Dpi)||Dpi<50||Dpi>1200||Darkness.HasValue&&(!Enabled||Darkness.Value<0||Darkness.Value>30||decimal.Round(Darkness.Value,1)!=Darkness.Value))throw new ArgumentException(Loc.T("Neplatné nastavenie tlače Zebra ZPL."));}
  public string Context(){Validate();return Enabled?"ZPL|"+Dpi.ToString("R",CultureInfo.InvariantCulture)+"|"+(Darkness.HasValue?Darkness.Value.ToString("0.0",CultureInfo.InvariantCulture):"printer"):"Windows";}
 }
 public interface IRawPrintJob:IDisposable {int Write(byte[] bytes,int offset,int count);void Complete();}
 public interface IRawPrinter {IRawPrintJob Open(string printer,string title);}
 public static class ZebraPrint {
  const long Limit=256L*1024*1024;
  sealed class BoundedOutput:Stream {
   readonly Stream output;long written;public BoundedOutput(Stream value){output=value;}
   public override void Write(byte[] b,int o,int n){if(n>Limit-written)throw new IOException(Loc.T("Tlačová úloha ZPL prekročila limit 256 MB."));output.Write(b,o,n);written+=n;}
   public override void Flush(){output.Flush();}public override bool CanRead{get{return false;}}public override bool CanSeek{get{return false;}}public override bool CanWrite{get{return true;}}public override long Length{get{return written;}}public override long Position{get{return written;}set{throw new NotSupportedException();}}
   public override int Read(byte[] b,int o,int n){throw new NotSupportedException();}public override long Seek(long o,SeekOrigin s){throw new NotSupportedException();}public override void SetLength(long n){throw new NotSupportedException();}
  }
  internal static Size RasterSize(PrinterPageGeometry geometry,ZebraSettings settings){
   ArgumentNullException.ThrowIfNull(geometry);
   ArgumentNullException.ThrowIfNull(settings);
   settings.Validate();
   if(!settings.Enabled||geometry.Bounds.Width<=0||geometry.Bounds.Height<=0)
    throw new ArgumentException(Loc.T("Neplatné nastavenie tlače Zebra ZPL."));
   double width=geometry.Bounds.Width*settings.Dpi/100,height=geometry.Bounds.Height*settings.Dpi/100;
   if(width>24000||height>24000||width*height>40000000)
    throw new InvalidOperationException(Loc.T("Strana pre tlač Zebra ZPL je príliš veľká."));
   return new Size(Math.Max(1,(int)Math.Round(width)),Math.Max(1,(int)Math.Round(height)));
  }
  static byte[] PackPage(LabelPrintDocument document,PrinterPageGeometry geometry,double dpi,Size dots,int page){
   WorkContext.Check();
   using var image=new Bitmap(dots.Width,dots.Height,PixelFormat.Format24bppRgb);
   image.SetResolution((float)dpi,(float)dpi);
   using(var graphics=Graphics.FromImage(image)){
    graphics.Clear(Color.White);
    document.RenderPrinterPage(graphics,page,geometry.PrintableArea,0,0,false);
   }
   return Engine.Packed(image,true);
  }
  public static Bitmap CreatePreview(LabelPrintDocument document,PrinterPageGeometry geometry,ZebraSettings settings,int page){
   ArgumentNullException.ThrowIfNull(document);
   var dots=RasterSize(geometry,settings);
   var data=PackPage(document,geometry,settings.Dpi,dots,page);
   var preview=new Bitmap(dots.Width,dots.Height,PixelFormat.Format1bppIndexed);
   try{
    preview.SetResolution((float)settings.Dpi,(float)settings.Dpi);
    var palette=preview.Palette;
    palette.Entries[0]=Color.White;
    palette.Entries[1]=Color.Black;
    preview.Palette=palette;
    int stride=(dots.Width+7)/8;
    var pixels=preview.LockBits(new Rectangle(Point.Empty,dots),ImageLockMode.WriteOnly,PixelFormat.Format1bppIndexed);
    try{
     for(int row=0;row<dots.Height;row++){
      WorkContext.Check();
      Marshal.Copy(data,row*stride,IntPtr.Add(pixels.Scan0,row*pixels.Stride),stride);
     }
    }finally{preview.UnlockBits(pixels);}
    return preview;
   }catch{preview.Dispose();throw;}
  }
  public static void Render(LabelPrintDocument document,PrinterPageGeometry geometry,ZebraSettings settings,int repetitions,Stream output){
   ArgumentNullException.ThrowIfNull(document);
   ArgumentNullException.ThrowIfNull(output);
   if(repetitions<1||repetitions>32767||(long)document.PageCount*repetitions>1000000)
    throw new ArgumentException(Loc.T("Neplatné nastavenie tlače Zebra ZPL."));
   var dots=RasterSize(geometry,settings);
   int width=dots.Width,height=dots.Height,stride=(width+7)/8,rows=Math.Max(1,60000/stride);
   using(var limited=new BoundedOutput(output))using(var writer=new StreamWriter(limited,Encoding.ASCII,32768,true)){
    if(settings.Darkness.HasValue)writer.Write("~SD"+settings.Darkness.Value.ToString("0.0",CultureInfo.InvariantCulture)+"\n");
    for(int copy=0;copy<repetitions;copy++)for(int page=0;page<document.PageCount;page++){
      var data=PackPage(document,geometry,settings.Dpi,dots,page);
      writer.Write("^XA\n^MUD,300,300\n^PW"+width+"\n^LL"+height+"\n^LH0,0\n^LS0\n^LT0\n^PON\n^PMN\n^LRN\n");if(settings.Darkness.HasValue)writer.Write("^MD0\n");
      for(int y=0;y<height;y+=rows){WorkContext.Check();int count=Math.Min(rows,height-y)*stride;writer.Write("^FO0,"+y+"^GFA,"+count+","+count+","+stride+",");var hex=new char[count*2];const string digits="0123456789ABCDEF";for(int i=0;i<count;i++){byte b=data[y*stride+i];hex[i*2]=digits[b>>4];hex[i*2+1]=digits[b&15];}writer.Write(hex);writer.Write("^FS\n");}
      writer.Write("^PQ1,0,1,N\n^XZ\n");
    }
   }
  }
  public static void SendFile(string printer,string path,IRawPrinter transport){SendFile(printer,path,transport,1);}
  public static void SendFile(string printer,string path,IRawPrinter transport,int repetitions){SendFile(printer,path,transport,repetitions,"ND LabelDesigner — Pre-release");}
  static void SendFile(string printer,string path,IRawPrinter transport,int repetitions,string documentName){if(transport==null)throw new ArgumentNullException("transport");using(var input=File.OpenRead(path)){if(repetitions<1||repetitions>32767||input.Length==0||input.Length*repetitions>Limit)throw new InvalidDataException(Loc.T("Tlačová úloha ZPL prekročila limit 256 MB."));WorkContext.Check();using(var job=transport.Open(printer,documentName)){var buffer=new byte[65536];for(int copy=0;copy<repetitions;copy++){input.Position=0;int count;while((count=input.Read(buffer,0,buffer.Length))>0){int offset=0;while(offset<count){WorkContext.Check();int written=job.Write(buffer,offset,count-offset);if(written<=0||written>count-offset)throw new IOException(Loc.T("Tlačiareň neprijala všetky dáta úlohy."));offset+=written;}}}WorkContext.Check();job.Complete();}}}
  public static void Send(LabelPrintDocument document,PrinterPageGeometry geometry,ZebraSettings settings,int repetitions,IRawPrinter transport=null){if(document==null||repetitions<1||repetitions>32767||(long)document.PageCount*repetitions>1000000)throw new ArgumentException("repetitions");string path=Path.Combine(Path.GetTempPath(),"NDLabelDesigner-ZPL-"+Guid.NewGuid().ToString("N")+".tmp");try{using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))Render(document,geometry,settings,1,output);SendFile(document.PrinterSettings.PrinterName,path,transport??new WindowsRawPrinter(),repetitions,document.DocumentName);}finally{try{if(File.Exists(path))File.Delete(path);}catch(IOException e){DiagnosticLog.Write("zebra-temp-cleanup",e);}catch(UnauthorizedAccessException e){DiagnosticLog.Write("zebra-temp-cleanup",e);}}}
 }
 public sealed class WindowsRawPrinter:IRawPrinter {
  public IRawPrintJob Open(string printer,string title){return new Job(printer,title);}
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct DocInfo{[MarshalAs(UnmanagedType.LPWStr)]public string Name;public IntPtr Output;[MarshalAs(UnmanagedType.LPWStr)]public string Type;}
  [DllImport("winspool.drv",EntryPoint="OpenPrinterW",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool OpenPrinter(string name,out IntPtr handle,IntPtr defaults);
  [DllImport("winspool.drv",EntryPoint="StartDocPrinterW",CharSet=CharSet.Unicode,SetLastError=true)]static extern int StartDocPrinter(IntPtr handle,int level,ref DocInfo info);
  [DllImport("winspool.drv",SetLastError=true)]static extern bool StartPagePrinter(IntPtr handle);
  [DllImport("winspool.drv",SetLastError=true)]static extern bool WritePrinter(IntPtr handle,IntPtr bytes,int count,out int written);
  [DllImport("winspool.drv",SetLastError=true)]static extern bool EndPagePrinter(IntPtr handle);
  [DllImport("winspool.drv",SetLastError=true)]static extern bool EndDocPrinter(IntPtr handle);
  [DllImport("winspool.drv",SetLastError=true)]static extern bool AbortPrinter(IntPtr handle);
  [DllImport("winspool.drv",SetLastError=true)]static extern bool ClosePrinter(IntPtr handle);
  sealed class Job:IRawPrintJob {
   IntPtr handle;bool started,completed;
   static void Required(bool value){if(!value)throw new Win32Exception(Marshal.GetLastWin32Error());}
   public Job(string printer,string title){try{Required(OpenPrinter(printer,out handle,IntPtr.Zero));var info=new DocInfo{Name=title,Type="RAW"};Required(StartDocPrinter(handle,1,ref info)!=0);started=true;Required(StartPagePrinter(handle));}catch{Dispose();throw;}}
   public int Write(byte[] bytes,int offset,int count){if(handle==IntPtr.Zero||completed)throw new ObjectDisposedException("print job");if(bytes==null||offset<0||count<0||offset>bytes.Length-count)throw new ArgumentOutOfRangeException();var pinned=GCHandle.Alloc(bytes,GCHandleType.Pinned);try{int written;Required(WritePrinter(handle,IntPtr.Add(pinned.AddrOfPinnedObject(),offset),count,out written));return written;}finally{pinned.Free();}}
   public void Complete(){if(handle==IntPtr.Zero||completed)throw new ObjectDisposedException("print job");Required(EndPagePrinter(handle));Required(EndDocPrinter(handle));completed=true;}
   public void Dispose(){if(handle==IntPtr.Zero)return;if(started&&!completed)AbortPrinter(handle);ClosePrinter(handle);handle=IntPtr.Zero;}
  }
 }
}
