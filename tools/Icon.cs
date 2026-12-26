using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class IconMaker {
    static void Main() {
        int[] sizes = {16,24,32,48,64,128,256};
        using(var file = new BinaryWriter(File.Create("build/BlueSpeaker.ico"))) {
            file.Write((short)0);
            file.Write((short)1);
            file.Write((short)sizes.Length);
            int offset = 6+sizes.Length*16;
            foreach(int size in sizes) {
                using(var bitmap = new Bitmap(size,size))
                using(var g = Graphics.FromImage(bitmap))
                using(var gradient = new LinearGradientBrush(new Point(0,0),new Point(75,100),Color.FromArgb(102,170,255),Color.FromArgb(99,62,230)))
                using(var frame = new GraphicsPath())
                using(var pen = new Pen(Color.White,7))
                using(var data = new MemoryStream()) {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(size/100f,size/100f);
                    frame.AddArc(2,2,44,44,180,90);
                    frame.AddArc(54,2,44,44,270,90);
                    frame.AddArc(54,54,44,44,0,90);
                    frame.AddArc(2,54,44,44,90,90);
                    frame.CloseFigure();
                    g.FillPath(gradient,frame);
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    int[] heights = {8,19,30,15,6};
                    for(int i=0;i<5;i++) g.DrawLine(pen,22+14*i,50-heights[i],22+14*i,50+heights[i]);
                    bitmap.Save(data,ImageFormat.Png);
                    file.Write((byte)size); file.Write((byte)size); file.Write((short)0);
                    file.Write((short)1); file.Write((short)32);
                    file.Write((int)data.Length); file.Write(offset);
                    long next = file.BaseStream.Position;
                    file.BaseStream.Position = offset;
                    file.Write(data.ToArray());
                    offset += (int)data.Length;
                    file.BaseStream.Position = next;
                }
            }
        }
    }
}
