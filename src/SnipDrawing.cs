using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Xiaoqi
{
    internal enum SnipTool { Select, Box, Oval, Arrow, Brush, Text, Mosaic }

    // Points are in the source bitmap's physical pixels, never window coordinates.
    // Moving a crop keeps annotations and pixelated areas anchored to the content.
    internal sealed class SnipDrawing
    {
        sealed class Mark
        {
            public SnipTool Tool;
            public Point A, B;
            public List<Point> Trail;
            public Brush Ink;
            public string Text;
        }

        readonly List<Mark> marks=new List<Mark>();
        readonly BitmapSource source;
        readonly int cell;
        readonly double scale;
        BitmapSource mosaic;
        Mark changing;

        internal SnipDrawing(BitmapSource source,double scale)
        {
            this.source=source;
            this.scale=scale;
            cell=(int)Math.Round(16*scale);
        }
        internal int Count {get{return marks.Count;}}
        internal bool Drawing {get{return changing!=null;}}
        internal void Clear(){marks.Clear();changing=null;}
        internal void CancelStroke(){changing=null;}
        internal void Undo(){if(marks.Count>0)marks.RemoveAt(marks.Count-1);}

        internal void Begin(SnipTool tool, Point p, Brush ink)
        {
            if(tool==SnipTool.Mosaic && mosaic==null)mosaic=Pixelate();
            changing=new Mark{Tool=tool,A=p,B=p,Ink=ink};
            if(tool==SnipTool.Brush)changing.Trail=new List<Point>{p};
        }
        internal void Move(Point p)
        {
            if(changing==null)return;
            var trail=changing.Trail;
            if(trail!=null && (trail[trail.Count-1]-p).LengthSquared>=1)trail.Add(p);
            changing.B=p;
        }
        internal void Complete(Point p)
        {
            var stroke=changing;
            if(stroke==null)return;
            Move(p);
            changing=null;
            if(stroke.Tool==SnipTool.Brush)
            {
                if(stroke.Trail.Count<2)return;
            }
            else if(stroke.Tool==SnipTool.Arrow)
            {
                if((stroke.B-stroke.A).Length<3)return;
            }
            else if(stroke.A.X==stroke.B.X || stroke.A.Y==stroke.B.Y)return;
            marks.Add(stroke);
        }
        internal void AddText(Point p,Brush ink,string text)
        {
            if(!String.IsNullOrWhiteSpace(text))marks.Add(new Mark{Tool=SnipTool.Text,A=p,Ink=ink,Text=text});
        }

        // Build a small opaque bitmap of block averages, without a full-screen byte buffer.
        // Preview and export use identical nearest-neighbour cells clipped to an integer rect.
        BitmapSource Pixelate()
        {
            BitmapSource input=source;
            if(input.Format!=PixelFormats.Bgr32 && input.Format!=PixelFormats.Bgra32 && input.Format!=PixelFormats.Pbgra32)
                input=new FormatConvertedBitmap(input,PixelFormats.Bgr32,null,0);
            int w=input.PixelWidth,h=input.PixelHeight,columns=(w+cell-1)/cell,rows=(h+cell-1)/cell;
            int[] pixels=new int[columns*rows],strip=new int[w*cell];
            for(int row=0;row<rows;row++)
            {
                int height=Math.Min(cell,h-row*cell);
                input.CopyPixels(new Int32Rect(0,row*cell,w,height),strip,w*4,0);
                for(int col=0;col<columns;col++)
                {
                    int blue=0,green=0,red=0,x=col*cell,width=Math.Min(w-x,cell);
                    for(int j=0;j<height;j++)
                    {
                        int end=j*w+x+width;
                        for(int k=end-width;k<end;k++)
                        {
                            int c=strip[k];
                            blue+=c&255;green+=(c>>8)&255;red+=(c>>16)&255;
                        }
                    }
                    int count=width*height;
                    pixels[row*columns+col]=(red/count<<16)|(green/count<<8)|(blue/count);
                }
            }
            var image=BitmapSource.Create(columns,rows,96,96,PixelFormats.Bgr32,null,pixels,columns*4);
            image.Freeze();
            return image;
        }

        static void DrawPath(DrawingContext dc,Brush fill,Pen pen,IList<Point> points)
        {
            if(points.Count<2)return;
            var path=new StreamGeometry();
            using(var writer=path.Open())
            {
                writer.BeginFigure(points[0],fill!=null,fill!=null);
                for(int i=1;i<points.Count;i++)writer.LineTo(points[i],true,true);
            }
            path.Freeze();
            dc.DrawGeometry(fill,pen,path);
        }

        internal void Paint(DrawingContext dc,Rect crop)
        {
            dc.PushClip(new RectangleGeometry(crop));
            foreach(var mark in marks)PaintMark(dc,mark);
            if(changing!=null)PaintMark(dc,changing);
            dc.Pop();
        }
        void PaintMark(DrawingContext dc,Mark mark)
        {
            var rect=new Rect(mark.A,mark.B);
            var pen=new Pen(mark.Ink,3*scale){LineJoin=PenLineJoin.Round,
                StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            switch(mark.Tool)
            {
                case SnipTool.Box:
                    dc.DrawRectangle(null,pen,rect);break;
                case SnipTool.Oval:
                    dc.DrawEllipse(null,pen,new Point(rect.X+rect.Width/2,rect.Y+rect.Height/2),rect.Width/2,rect.Height/2);
                    break;
                case SnipTool.Arrow:
                    Vector unit=mark.B-mark.A;
                    double length=unit.Length;
                    if(length<1)break;
                    unit.Normalize();
                    double head=Math.Min(16*scale,length*.45);
                    Vector side=new Vector(-unit.Y,unit.X)*head*.42;
                    Point end=mark.B-unit*head;
                    dc.DrawLine(pen,mark.A,end+unit*(head*.2));
                    DrawPath(dc,mark.Ink,null,new[]{mark.B,end+side,end-side});
                    break;
                case SnipTool.Brush:
                    DrawPath(dc,null,pen,mark.Trail);break;
                case SnipTool.Text:
                    var type=new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
                    var text=new FormattedText(mark.Text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,type,20*scale,mark.Ink,1.0);
                    dc.DrawText(text,mark.A);
                    break;
                case SnipTool.Mosaic:
                    if(rect.Width<1||rect.Height<1)break;
                    dc.PushClip(new RectangleGeometry(rect));
                    dc.DrawImage(mosaic,new Rect(0,0,mosaic.PixelWidth*cell,mosaic.PixelHeight*cell));
                    dc.Pop();break;
            }
        }

        // Set the visual's own sampling mode. DrawingVisual, unlike FrameworkElement,
        // does not propagate the RenderOptions attached property to its renderer.
        sealed class PixelVisual : DrawingVisual
        {
            internal PixelVisual(){VisualBitmapScalingMode=BitmapScalingMode.NearestNeighbor;}
        }

        // Always detach the output from the frozen desktop. An unannotated crop can
        // skip re-rasterization, but a CroppedBitmap alone would retain the full source.
        internal BitmapSource Finish(Rect crop)
        {
            int w=(int)crop.Width,h=(int)crop.Height;
            var bounds=new Int32Rect((int)crop.X,(int)crop.Y,w,h);
            if(marks.Count==0)
            {
                BitmapSource input=source;
                if(input.Format!=PixelFormats.Bgr32)input=new FormatConvertedBitmap(input,PixelFormats.Bgr32,null,0);
                var pixels=new int[w*h];
                input.CopyPixels(bounds,pixels,w*4,0);
                var image=BitmapSource.Create(w,h,96,96,PixelFormats.Bgr32,null,pixels,w*4);
                image.Freeze();
                return image;
            }
            var visual=new PixelVisual();
            using(var dc=visual.RenderOpen())
            {
                dc.PushTransform(new TranslateTransform(-crop.Left,-crop.Top));
                dc.DrawImage(source,new Rect(0,0,source.PixelWidth,source.PixelHeight));
                Paint(dc,crop);
                dc.Pop();
            }
            var output=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            output.Render(visual);
            output.Freeze();
            return output;
        }
    }
}
