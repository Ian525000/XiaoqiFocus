using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Reflection;

namespace Xiaoqi
{
    public partial class Desk
    {
        const string Ink="#193D37", Muted="#58716C", Mint="#E6F4EC", Green="#10684E",
                     LineColor="#DCE7E1", Paper="#FFFFFF", Clear="#00000000", Soft="#F3F7F4", Gold="#96600E";
        static readonly FontFamily Sans=new FontFamily("Microsoft YaHei UI");
        static readonly FontFamily Digits=new FontFamily("Segoe UI");
        static readonly Dictionary<string, SolidColorBrush> palette=new Dictionary<string, SolidColorBrush>();
        static SolidColorBrush B(string color)
        {
            SolidColorBrush brush;
            if (!palette.TryGetValue(color,out brush))
            {
                brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
                brush.Freeze(); palette[color]=brush;
            }
            return brush;
        }

        static T Put<T>(Panel parent,T child,double x,double y,double w=double.NaN,double h=double.NaN) where T:FrameworkElement
        {
            if(!Double.IsNaN(w))child.Width=w;
            if(!Double.IsNaN(h))child.Height=h;
            Canvas.SetLeft(child,x); Canvas.SetTop(child,y); parent.Children.Add(child);
            return child;
        }

        static TextBlock Label(string s,double sz=14,string color=Ink,bool bold=false)
        {
            return new TextBlock{Text=s, FontFamily=Sans, FontSize=sz, FontWeight=bold?FontWeights.Bold:FontWeights.Normal,
                Foreground=B(color), VerticalAlignment=VerticalAlignment.Center, TextTrimming=TextTrimming.CharacterEllipsis};
        }

        static TextBlock Text(Panel p,string s,double x,double y,double w,double sz=14,string color=Ink,bool bold=false,bool center=false)
        {
            var t=Put(p,Label(s,sz,color,bold),x,y,w);
            if(center)t.TextAlignment=TextAlignment.Center;
            return t;
        }

        static Border Box(Panel p,double x,double y,double w,double h,string color,double r=0,string stroke=null)
        {
            var b=Put(p,new Border{Background=B(color),CornerRadius=new CornerRadius(r)},x,y,w,h);
            if(stroke!=null){ b.BorderBrush=B(stroke); b.BorderThickness=new Thickness(1); }
            return b;
        }

        static ImageSource scene;
        static ImageSource Scene()
        {
            if(scene==null)
            {
                using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Meadow.png"))
                {
                    var bmp=new BitmapImage();
                    bmp.BeginInit(); bmp.StreamSource=s; bmp.CacheOption=BitmapCacheOption.OnLoad; bmp.EndInit();
                    bmp.Freeze(); scene=bmp;
                }
            }
            return scene;
        }

        static readonly Dictionary<string,string> shapes=new Dictionary<string,string>{
            {"album","M3 4 H21 V20 H3 Z M3 16 L9 10 14 15 17 12 21 16 M15 8 H16"},
            {"letter","M2 5 H22 V19 H2 Z M2 5 L12 13 22 5"},
            {"lock","M5 11 H19 V21 H5 Z M8 11 V7 A4 4 0 0 1 16 7 V11 M12 15 V17"},
            {"shirt","M8 3 Q12 10 16 3 L22 7 19 12 17 11 V21 H7 V11 L5 12 2 7 Z"},
            {"capture","M3 8 V5 Q3 3 5 3 H8 M16 3 H19 Q21 3 21 5 V8 M21 16 V19 Q21 21 19 21 H16 M8 21 H5 Q3 21 3 19 V16 M8 12 H16 M12 8 V16"},
            {"list","M2 6 L4 8 L8 4 M11 6 H22 M2 13 L4 15 L8 11 M11 13 H22 M3 20 H6 M11 20 H22"},
            {"start","M12 21 V13 M12 16 C11 8 3 10 2 6 C2 13 5 16 12 16 M12 13 C13 6 16 4 22 4 C21 10 19 13 12 13"},
            {"wait","M3 8 H17 V14 A6 6 0 0 1 11 20 H9 A6 6 0 0 1 3 14 Z M17 9 H19 A3 3 0 0 1 19 15 H17 M7 2 V4 M12 2 V4"},
            {"focus","M21 12 A9 9 0 1 1 12 3 M17 12 A5 5 0 1 1 12 7 M12 12 L21 3 M17 3 V7 H21"},
            {"reply","M4 18 A9 8 0 1 1 9 20 L3 22 Z M8 10 H16 M8 14 H13"},
            {"phone","M7 2 H17 Q19 2 19 4 V20 Q19 22 17 22 H7 Q5 22 5 20 V4 Q5 2 7 2 Z M10 18 H14 M10 5 H14"},
            {"play","M7 4 L20 12 L7 20 Z"},
            {"pause","M6 4 H9 V20 H6 Z M15 4 H18 V20 H15 Z"},
            {"stop","M6 6 H18 V18 H6 Z"},
            {"rotate","M21 11 A9 9 0 0 0 5 6 L3 8 M3 3 V8 H8 M3 13 A9 9 0 0 0 19 18 L21 16 M21 21 V16 H16"},
            {"edit","M4 20 L5 15 L17 3 Q18 2 19 3 L21 5 Q22 6 21 7 L9 19 Z M15 5 L19 9 M12 20 H21"},
            {"check","M4 12 L9 17 L20 6"},
            {"arrow","M9 5 L16 12 L9 19"},
            {"down","M5 9 L12 16 L19 9"},
            {"back","M20 12 H4 M11 5 L4 12 L11 19"},
            {"add","M12 4 V20 M4 12 H20"},
            {"close","M5 5 L19 19 M5 19 L19 5"},
            {"minus","M4 12 H20"},
            {"mini","M4 4 H20 Q22 4 22 6 V18 Q22 20 20 20 H4 Q2 20 2 18 V6 Q2 4 4 4 Z M11 11 H18 V16 H11 Z"},
            {"big","M4 10 V4 H10 M4 4 L11 11 M20 14 V20 H14 M20 20 L13 13"},
            {"settings","M4 7 H8 M14 7 H20 M4 17 H12 M18 17 H20 M8 7 A3 3 0 1 0 14 7 A3 3 0 1 0 8 7 M12 17 A3 3 0 1 0 18 17 A3 3 0 1 0 12 17"},
            {"chart","M4 20 V12 M10 20 V5 M16 20 V10 M22 20 V3"},
            {"notes","M5 3 H19 Q21 3 21 5 V15 L15 21 H5 Q3 21 3 19 V5 Q3 3 5 3 Z M15 21 V15 H21 M8 8 H16 M8 12 H12"},
            {"bell","M4 17 Q6 15 6 11 V9 A6 6 0 0 1 18 9 V11 Q18 15 20 17 Z M10 20 Q12 23 14 20 M12 2 V3"},
            {"clock","M22 12 A10 10 0 1 1 2 12 A10 10 0 1 1 22 12 M12 6 V12 L16 14"},
            {"trash","M3 6 H21 M9 6 V3 H15 V6 M6 6 L7 21 H17 L18 6 M10 10 V17 M14 10 V17"},
            {"keys","M4 5 H20 Q22 5 22 7 V17 Q22 19 20 19 H4 Q2 19 2 17 V7 Q2 5 4 5 Z M6 9 H6.5 M10 9 H10.5 M14 9 H14.5 M18 9 H18.5 M8 14 H16"},
            {"exit","M10 3 H4 V21 H10 M9 12 H21 M16 7 L21 12 L16 17"}
        };
        static FrameworkElement Icon(string name,double size,string color)
        {
            var c=new Canvas{Width=24,Height=24};
            var path=new Path{Data=Geometry.Parse(shapes[name]), Stroke=B(color),StrokeThickness=1.9,
                StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
            if(name=="play" || name=="pause" || name=="stop")path.Fill=B(color);
            c.Children.Add(path);
            return new Viewbox{Width=size,Height=size,Child=c,VerticalAlignment=VerticalAlignment.Center};
        }

        static FrameworkElement Coin(double size=18)
        {
            var c=new Canvas{Width=20,Height=20};
            Box(c,1,1,18,18,"#DB8C22",9);
            Box(c,1,1,18,16,"#FFD259",8,"#D58E21");
            Box(c,4,4,12,10,"#F8AF2D",6,"#F3A728");
            Box(c,8.5,5,3,8,"#FFEC91",1);
            return new Viewbox{Width=size,Height=size,Child=c,VerticalAlignment=VerticalAlignment.Center};
        }

        static StackPanel Row(params FrameworkElement[] items)
        {
            var p=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,
                HorizontalAlignment=HorizontalAlignment.Center};
            foreach(var item in items)
            {
                if(p.Children.Count>0)item.Margin=new Thickness(7,0,0,0);
                p.Children.Add(item);
            }
            return p;
        }

        static readonly Dictionary<double,ControlTemplate> buttons=new Dictionary<double,ControlTemplate>();
        static ControlTemplate Template(double radius)
        {
            ControlTemplate t;
            if(buttons.TryGetValue(radius,out t))return t;
            var border=new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty,new CornerRadius(radius));
            foreach(var dp in new []{Border.BackgroundProperty, Border.BorderBrushProperty, Border.BorderThicknessProperty})
                border.SetBinding(dp,new Binding(dp.Name){RelativeSource=RelativeSource.TemplatedParent});
            var cp=new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty,HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);
            border.AppendChild(cp);
            t=new ControlTemplate(typeof(Button)){VisualTree=border}; buttons[radius]=t;
            return t;
        }

        static Button Btn(Panel p,double x,double y,double w,double h,FrameworkElement content,Action act,string tip,
                        string bg=Clear,string hover=Soft,double radius=9,string stroke=null)
        {
            var bt=new Button{Content=content,Template=Template(radius),Background=B(bg),Cursor=Cursors.Hand,
                BorderThickness=new Thickness(stroke==null?0:1),BorderBrush=B(stroke??Clear)};
            if(!String.IsNullOrEmpty(tip)){bt.ToolTip=tip; AutomationProperties.SetName(bt,tip);}
            bt.MouseEnter+=(s,e)=>bt.Background=B(hover);
            bt.MouseLeave+=(s,e)=>bt.Background=B(bg);
            bt.IsKeyboardFocusedChanged+=(s,e)=>{
                bt.BorderBrush=B(bt.IsKeyboardFocused?"#30A18C":stroke??Clear);
                bt.BorderThickness=new Thickness(bt.IsKeyboardFocused?2:stroke==null?0:1);
            };
            bt.IsEnabledChanged+=(s,e)=>{bt.Opacity=bt.IsEnabled?1:.55;};
            bt.Click+=(s,e)=>act();
            if(p!=null)Put(p,bt,x,y,w,h);
            return bt;
        }

        static Button ActionBtn(Panel p,double x,double y,double w,double h,string text,Action act,string icon=null,
            bool primary=false,double sz=14,string bg=Soft,string fg=Ink)
        {
            string color=primary?Paper:fg;
            var label=Label(text,sz,color,true);
            FrameworkElement content=icon==null?(FrameworkElement)label:Row(Icon(icon,sz+3,color),label);
            var bt=Btn(p,x,y,w,h,content,act,null,primary?Green:bg,primary?"#0A523E":"#E2EEE7",11);
            AutomationProperties.SetName(bt,text);
            return bt;
        }

        static Button Small(Panel p,double x,double y,string name,string tip,Action act,double size=32,string color=Muted)
        {
            return Btn(p,x,y,size,size,Icon(name,18,color),act,tip,Clear,"#E9F2ED",8);
        }

        static Button Toggle(Panel p,double x,double y,bool on,string name,Action<bool> change)
        {
            var c=new Canvas{Width=36,Height=20};
            Box(c,0,0,36,20,on?Green:"#B5C6C0",10);
            Box(c,on?18:2,2,16,16,Paper,8);
            return Btn(p,x,y,44,32,c,()=>change(!on),name+(on?"，已开启":"，已关闭"));
        }

        static TextBox Entry(Panel p,double x,double y,double w,double h,string placeholder,string value,int limit)
        {
            var frame=Box(p,x,y,w,h,"#FAFCFB",11,LineColor);
            var root=new Grid{Margin=new Thickness(13,0,13,0)};
            frame.Child=root;
            var ghost=Label(placeholder,14,Muted);
            ghost.IsHitTestVisible=false;
            var field=new TextBox{Text=value,MaxLength=limit,FontSize=14,FontFamily=Sans,
                BorderThickness=new Thickness(0), Background=Brushes.Transparent, Foreground=B(Ink),Padding=new Thickness(0),
                VerticalContentAlignment=VerticalAlignment.Center,CaretBrush=B(Green),SelectionBrush=B("#6AC6A1")};
            AutomationProperties.SetName(field,placeholder);
            Action sync=()=>ghost.Visibility=field.Text.Length==0?Visibility.Visible:Visibility.Hidden;
            field.TextChanged+=(a,e)=>sync();
            field.GotKeyboardFocus+=(a,e)=>frame.BorderBrush=B("#308269");
            field.LostKeyboardFocus+=(a,e)=>frame.BorderBrush=B(LineColor);
            root.Children.Add(ghost); root.Children.Add(field); sync();
            return field;
        }

        static Image Cat(Panel p,double x,double y,double size,int pose,int accessory,bool blink=false)
        {
            var img=Put(p,new Image{Source=Kitty.Draw(pose,accessory,blink)},x,y,size,size);
            RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.NearestNeighbor);
            return img;
        }

        static Canvas Frame(double w,double h, string background=Paper,double radius=18)
        {
            var c=new Canvas{Width=w,Height=h,Background=Brushes.Transparent,SnapsToDevicePixels=true};
            var shell=Box(c,0,0,w,h,background,radius,"#D2E2D9");
            shell.Effect=new DropShadowEffect{BlurRadius=14,ShadowDepth=3,Color=Color.FromRgb(20,49,37),Opacity=.16};
            return c;
        }

        static Window WindowFor(Canvas view,string title,bool top,bool taskbar)
        {
            var area=SystemParameters.WorkArea;
            double scale=Math.Min(1,Math.Min((area.Height-20)/view.Height,(area.Width-20)/view.Width));
            var win=new Window{Title=title,Topmost=top,ShowInTaskbar=taskbar,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                Background=Brushes.Transparent,AllowsTransparency=true,Width=Math.Ceiling(view.Width*scale)+20,Height=Math.Ceiling(view.Height*scale)+20,
                Content=new Viewbox{Child=view,Margin=new Thickness(10)},WindowStartupLocation=WindowStartupLocation.Manual,
                ShowActivated=!top, UseLayoutRounding=true};
            TextOptions.SetTextFormattingMode(win,TextFormattingMode.Display);
            win.Left=area.Left+(area.Width-win.Width)/2;
            win.Top=area.Top+(area.Height-win.Height)/2;
            return win;
        }
    }
}
