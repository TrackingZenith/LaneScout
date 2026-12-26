using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Shell;
using System.Windows.Automation;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace LaneScout {
internal partial class Scout {
    const string Bg="#151517", Ink="#F4F3EF", Muted="#AEADB2", Low="#94949B", Line="#303034",
                 Hover="#262629", Fill="#F0EFEA", Error="#EFB599", Yellow="#ECC56C", Blue="#83B8F2", Green="#8AC79F";
    const string Blank="#00000000";
    enum View {Main,Settings,Accounts,Reader,Remove}
    View page=View.Main,parent=View.Main;
    static readonly Dictionary<string,Brush> palette=new Dictionary<string,Brush>();
    static Brush B(string value) {
        Brush brush;
        if(!palette.TryGetValue(value,out brush)){
            brush=(Brush)new BrushConverter().ConvertFromString(value);
            brush.Freeze();palette.Add(value,brush);
        }
        return brush;
    }
    string Hue(int lane){return lane==1?Yellow:lane==4?Blue:lane==6?Green:Ink;}
    static TextBlock T(string text,double size=14,string color=Ink,bool bold=false){
        var t=new TextBlock{Text=text,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        System.Windows.Documents.Typography.SetNumeralAlignment(t,FontNumeralAlignment.Tabular);
        return t;
    }
    static TextBlock Body(string s,double size=13.5,string color=Muted){
        var t=T(s,size,color);t.TextWrapping=TextWrapping.Wrap;t.TextTrimming=TextTrimming.None;t.LineHeight=size*1.48;
        return t;
    }
    static TEl M<TEl>(TEl el,double l=0,double t=0,double r=0,double b=0) where TEl:FrameworkElement {
        el.Margin=new Thickness(l,t,r,b);return el;
    }
    static StackPanel Stack(params UIElement[] kids){
        var v=new StackPanel();foreach(var item in kids)if(item!=null)v.Children.Add(item);return v;
    }
    static StackPanel Row(params UIElement[] kids){
        var h=Stack(kids);h.Orientation=Orientation.Horizontal;h.VerticalAlignment=VerticalAlignment.Center;return h;
    }
    static Grid GridOf(double[] widths,params UIElement[] kids){
        var g=new Grid();
        foreach(var w in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=w==0?GridLength.Auto:w<0?new GridLength(-w,GridUnitType.Star):new GridLength(w)});
        for(int i=0;i<kids.Length;i++)if(kids[i]!=null){Grid.SetColumn(kids[i],i);g.Children.Add(kids[i]);}
        return g;
    }
    static Grid Ends(UIElement left,UIElement right){return GridOf(new double[]{-1,0},left,right);}
    static Border Hairline(){return new Border{Background=B(Line),Height=1};}
    static FrameworkElement Draw(string path,string color,double size,bool solid=false,double stroke=1.65){
        var shape=new Path{Data=Geometry.Parse(path),Stroke=solid?null:B(color),Fill=solid?B(color):null,StrokeThickness=stroke,
            StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,SnapsToDevicePixels=false};
        var canvas=new Canvas{Width=24,Height=24,UseLayoutRounding=false};
        canvas.Children.Add(shape);
        return new Viewbox{Width=size,Height=size,Child=canvas,VerticalAlignment=VerticalAlignment.Center,UseLayoutRounding=false};
    }
    public static FrameworkElement Symbol(double size){
        return Draw("M1,21 L1,10 L8,3 L8,8 L4.6,11.5 L4.6,21 Z M10.2,21 L10.2,3 L12,1 L13.8,3 L13.8,21 Z M23,21 L19.4,21 L19.4,11.5 L16,8 L16,3 L23,10 Z",Ink,size,true);
    }
    static FrameworkElement Glyph(string id,string color=Muted,double size=17){
        string path;
        switch(id){
            case "play":return Draw("M6 3.9 Q6 2.1 7.7 3.1 L20 10.75 Q21.7 12 20 13.25 L7.7 20.9 Q6 21.9 6 20.1 Z",color,size,true);
            case "back":path="M20 12 H4 M11 5 L4 12 L11 19";break;
            case "next":path="M9 5 L16 12 L9 19";break;
            case "close":path="M5 5 L19 19 M5 19 L19 5";break;
            case "min":path="M4 12 H20";break;
            case "settings":path="M10 2 H14 L14.8 4.4 L17 5.6 L19.5 5.1 L21.5 8.7 L19.6 10.6 V13.4 L21.5 15.3 L19.5 18.9 L17 18.4 L14.8 19.6 L14 22 H10 L9.2 19.6 L7 18.4 L4.5 18.9 L2.5 15.3 L4.4 13.4 V10.6 L2.5 8.7 L4.5 5.1 L7 5.6 L9.2 4.4 Z M15.4 12 A3.4 3.4 0 1 1 8.6 12 A3.4 3.4 0 1 1 15.4 12";break;
            case "history":path="M3 5 V10 H8 M3.3 10 A9 9 0 1 1 4.4 17 M12 7 V12 L15.5 14.5";break;
            case "external":path="M5 19 L19 5 M6 5 H19 V18";break;
            case "folder":path="M2 6 Q2 4 4 4 H9 L11 7 H20 Q22 7 22 9 V18 Q22 20 20 20 H4 Q2 20 2 18 Z M3 10 H21";break;
            default:throw new ArgumentException(id);
        }
        return Draw(path,color,size);
    }
    static Button ActionButton(FrameworkElement contents,string name,Action act,bool primary=false){
        var b=new Button{Content=contents,Cursor=Cursors.Hand,Padding=new Thickness(6,5,6,5),
            Background=B(primary?Fill:Blank),Foreground=B(primary?Bg:Ink),VerticalAlignment=VerticalAlignment.Center,
            HorizontalContentAlignment=HorizontalAlignment.Center,Tag=primary?"main":"flat",FocusVisualStyle=null};
        AutomationProperties.SetName(b,name);
        WindowChrome.SetIsHitTestVisibleInChrome(b,true);
        b.Click+=delegate{act();};
        return b;
    }
    static Button Tool(string glyph,string desc,Action act,double size=17){
        var b=ActionButton(Glyph(glyph,Muted,size),desc,act);b.ToolTip=desc;b.Width=32;b.Height=31;
        if(glyph=="close")b.Tag="close";return b;
    }
    static Button ActionText(string text,Action act,string glyph=null,bool primary=false){
        var c=T(text,primary?15:13.5,primary?Bg:Muted,primary);
        var b=ActionButton(glyph==null?(FrameworkElement)c:Row(M(Glyph(glyph,primary?Bg:Muted,primary?16:17),0,0,9),c),text,act,primary);
        b.Padding=new Thickness(primary?15:9,0,primary?15:9,0);b.Height=primary?44:34;return b;
    }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window,int attr,ref int v,int size);
    void SetupStyle(){
        Title="Lane Scout";FontFamily=new FontFamily("Segoe UI");FontSize=14;
        Background=B(Bg);Foreground=B(Ink);WindowStartupLocation=WindowStartupLocation.CenterScreen;
        UseLayoutRounding=true;SnapsToDevicePixels=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.CanResize;
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=46,CornerRadius=new CornerRadius(0),ResizeBorderThickness=new Thickness(5),GlassFrameThickness=new Thickness(1),UseAeroCaptionButtons=false});
        SourceInitialized+=delegate{
            try{int mode=1,corners=2;var h=new WindowInteropHelper(this).Handle;
                DwmSetWindowAttribute(h,20,ref mode,4);DwmSetWindowAttribute(h,33,ref corners,4);
            }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
        };
        Resources[typeof(Button)]=(Style)XamlReader.Parse(@"<Style TargetType='Button' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
         <Border Name='base' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}' CornerRadius='5' BorderThickness='1' BorderBrush='Transparent'>
          <ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center' RecognizesAccessKey='False'/>
         </Border>
         <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='base' Property='Background' Value='#28282C'/></Trigger>
          <MultiTrigger><MultiTrigger.Conditions><Condition Property='Tag' Value='main'/><Condition Property='IsMouseOver' Value='True'/></MultiTrigger.Conditions><Setter TargetName='base' Property='Background' Value='White'/></MultiTrigger>
          <MultiTrigger><MultiTrigger.Conditions><Condition Property='Tag' Value='close'/><Condition Property='IsMouseOver' Value='True'/></MultiTrigger.Conditions><Setter TargetName='base' Property='Background' Value='#763337'/></MultiTrigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='base' Property='BorderBrush' Value='#97979C'/></Trigger>
          <Trigger Property='IsPressed' Value='True'><Setter TargetName='base' Property='Opacity' Value='0.72'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter TargetName='base' Property='Opacity' Value='0.44'/></Trigger>
         </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>");
        SetupInputs();
        PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key!=Key.Escape)return;
            if(page!=View.Main)Back();
            else if(board!=null&&active==0)Reset();
            else return;
            e.Handled=true;
        };
    }
    void Go(View next){
        if(next==View.Accounts||next==View.Reader)
            parent=page==View.Settings?View.Settings:View.Main;
        page=next;ShowView();
    }
    void Back(){
        page=page==View.Remove?View.Reader:page==View.Settings?View.Main:parent;
        ShowView();
    }
    Grid Bar(string title,Action back=null,bool gear=false){
        var left=Row();
        if(back!=null)left.Children.Add(M(Tool("back","Back",back,18),-5,0,7));
        else left.Children.Add(M(Symbol(22),2,1,10));
        left.Children.Add(T(title,back==null?18:16.5,Ink,true));
        var right=Row();
        if(gear)right.Children.Add(Tool("settings","Settings",()=>Go(View.Settings),18));
        right.Children.Add(M(Tool("min","Minimize",delegate{WindowState=WindowState.Minimized;},16),7));
        right.Children.Add(Tool("close","Close",Close,15));
        var g=Ends(left,right);g.Height=54;g.Margin=new Thickness(20,0,10,0);return g;
    }
    string lastLayout="";
    void Present(FrameworkElement bar,FrameworkElement content,double ideal,string layout){
        var body=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        var dock=new DockPanel{Background=B(Bg)};
        DockPanel.SetDock(bar,Dock.Top);dock.Children.Add(bar);dock.Children.Add(body);
        Content=dock;
        var wa=SystemParameters.WorkArea;
        if(IsLoaded){
            var src=PresentationSource.FromVisual(this);
            if(src!=null&&src.CompositionTarget!=null){
                var r=System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle).WorkingArea;
                wa=Rect.Transform(new Rect(r.X,r.Y,r.Width,r.Height),src.CompositionTarget.TransformFromDevice);
            }
        }
        var w=Math.Min(ideal,wa.Width);
        bool reflow=lastLayout!=layout;
        double old=Width,oldH=Height;
        if(!reflow&&old>=w)w=Math.Min(old,wa.Width);
        dock.Measure(new Size(w,Double.PositiveInfinity));
        double h=Math.Min(Math.Ceiling(dock.DesiredSize.Height)+2,wa.Height);
        MinWidth=Math.Min(wa.Width,ideal);MinHeight=Math.Min(wa.Height,Math.Min(175,h));
        if(WindowState!=WindowState.Maximized){
            if(IsLoaded&&WindowState==WindowState.Normal){
                double x=Left+(old-w)*0.5;
                double y=Top+(reflow?(oldH-h)*0.5:0);
                Left=Math.Max(wa.Left,Math.Min(wa.Right-w,x));Top=Math.Max(wa.Top,Math.Min(wa.Bottom-h,y));
            }
            Width=w;Height=h;
        }
        lastLayout=layout;
    }
    void Open(string url){if(!System.Text.RegularExpressions.Regex.IsMatch(url,@"\Ahttps://statlocker\.gg/profile/[0-9]{1,10}/heroes\z"))return;try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch{Message("Couldn’t open the link.");}}
}
}
