using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Automation;
using System.IO;
using Microsoft.Win32;

namespace LaneScout {
internal partial class Scout {
    void SetupInputs(){
        Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=(Style)XamlReader.Parse(@"<Style TargetType='ScrollBar' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
        <Style.Triggers><Trigger Property='Orientation' Value='Vertical'>
          <Setter Property='Width' Value='12'/>
          <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
            <ControlTemplate.Resources>
              <Style TargetType='RepeatButton'>
                <Setter Property='Focusable' Value='False'/>
                <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></Setter.Value></Setter>
              </Style>
            </ControlTemplate.Resources>
            <Track Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True' Margin='0,3'>
              <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand'/></Track.DecreaseRepeatButton>
              <Track.Thumb><Thumb>
                <Thumb.Template><ControlTemplate TargetType='Thumb'>
                  <Border Background='Transparent'><Border Name='handle' Background='#646469' Margin='3,0' CornerRadius='3'/></Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='handle' Property='Background' Value='#929296'/></Trigger>
                    <Trigger Property='IsDragging' Value='True'><Setter TargetName='handle' Property='Background' Value='#AEADB2'/></Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate></Thumb.Template>
              </Thumb></Track.Thumb>
              <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand'/></Track.IncreaseRepeatButton>
            </Track>
          </ControlTemplate></Setter.Value></Setter>
        </Trigger></Style.Triggers></Style>");
        var style=new Style(typeof(TextBox));
        style.Setters.Add(new Setter(Control.TemplateProperty,XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='TextBox'>
            <Border Name='edge' Background='Transparent' BorderThickness='0,0,0,1' BorderBrush='#39393D'>
             <ScrollViewer x:Name='PART_ContentHost' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Margin='1,0,2,0'/>
            </Border><ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='edge' Property='BorderBrush' Value='#99999F'/></Trigger>
            <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='edge' Property='BorderBrush' Value='#E5E5E7'/></Trigger>
            </ControlTemplate.Triggers></ControlTemplate>")));
        Resources[typeof(TextBox)]=style;
    }
    TextBox Input(string value,string name){
        var box=new TextBox{Text=value,Background=B(Blank),Foreground=B(Ink),CaretBrush=B(Ink),Height=38,VerticalContentAlignment=VerticalAlignment.Center,MaxLength=512,FontSize=14};
        AutomationProperties.SetName(box,name);return box;
    }
    void PanelPage(string title,FrameworkElement items,double width=426){
        Present(Bar(title,Back),M(items,23,4,23,21),width,page.ToString());
    }
    Button MenuRow(string label,Action action,string value="",FrameworkElement end=null){
        var right=end??Row(T(value,13,Muted),M(Glyph("next",Low,14),10));
        var b=ActionButton(Ends(T(label,14.5),right),label+(value==""?"":" "+value),action);
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(9,0,8,0);b.Height=44;
        return M(b,-10,0,-9);
    }
    void Settings(){
        var thumb=new Border{CornerRadius=new CornerRadius(7),Width=14,Height=14,Background=B(Topmost?Bg:Ink),HorizontalAlignment=Topmost?HorizontalAlignment.Right:HorizontalAlignment.Left};
        var track=new Border{CornerRadius=new CornerRadius(11),Background=B(Topmost?Ink:"#48484E"),Width=34,Height=20,Padding=new Thickness(3),Child=thumb};
        var pin=MenuRow("Always on top",delegate{Topmost=!Topmost;Settings();},Topmost?"On":"Off",track);
        var s=Stack(pin,M(Hairline(),0,6,0,6),
            MenuRow("Swap reader",()=>Go(View.Reader),readerSeen?"Connected":!addonsEnabled&&hasReader?"Inactive":hasReader?"Installed":"Off"),
            MenuRow("Steam and game log",()=>Go(View.Accounts),stale?"Disconnected":currentLog?"Connected":""));
        PanelPage("Settings",s,380);
    }
    void Reader(){
        ReadInstall();
        var s=Stack();
        bool found=Data.GameDirectory(path);
        if(hasReader){
            var state=readerSeen?"Connected":addonsEnabled?"Installed":"Inactive";
            var file=T(Path.GetFileName(readerFile),13,Muted);
            file.ToolTip=readerFile;
            s.Children.Add(Ends(T(state,16,Ink,true),file));
        }
        if(!found){
            s.Children.Add(Body("Choose Deadlock’s game folder to set up the reader.",14,Ink));
            s.Children.Add(M(ActionText("Find Deadlock",delegate {page=View.Settings;Go(View.Accounts);},"folder",true),0,18));
        }else if(!addonsEnabled&&!readerSeen){
            s.Children.Add(M(Body("Enable add-ons in Deadlock Mod Manager or follow the manual setup in the guide.",14,Ink),0,hasReader?12:0));
            s.Children.Add(M(ActionText("Check again",delegate{ReadInstall();if(addonsEnabled&&hasReader)Go(View.Main);else Reader();},null,true),0,18));
        }else if(!hasReader){
            s.Children.Add(Body("Adds one HUD file so Lane Scout can read teams and lanes from the game log during swaps.",14,Ink));
        }
        if(found&&(hasReader||addonsEnabled)){
            if(running)s.Children.Add(M(Body("Close Deadlock to change the reader.",13),0,12));
            var action=ActionText(hasReader?"Remove reader":"Enable reader",delegate{
                if(hasReader){Go(View.Remove);return;}
                page=View.Main;ReaderAction();
            },null,!hasReader);
            action.IsEnabled=!running;
            s.Children.Add(M(action,0,16));
        }
        PanelPage("Swap reader",s,396);
    }
    void ConfirmRemove(){
        var del=ActionText("Remove",delegate{page=View.Main;ReaderAction();},null,true);
        del.IsEnabled=!running;
        var cancel=ActionText("Cancel",Back);cancel.HorizontalAlignment=HorizontalAlignment.Left;
        var s=Stack(Body(running?"Close Deadlock before removing the reader.":"Only "+Path.GetFileName(readerFile)+" will be removed.",14),
            M(Ends(cancel,del),0,18));
        Present(Bar("Remove swap reader?",Back),M(s,23,8,23,22),396,"remove");
    }
    void Accounts(){
        var player=Input(me==0?"":me.ToString(),"Steam account");
        var file=Input(path,"Game log path");file.ToolTip=path;
        var compact=M(T(""),2,0,4);compact.IsHitTestVisible=false;
        var pathField=new Grid();pathField.Children.Add(file);pathField.Children.Add(compact);
        Action displayPath=delegate{
            var full=file.Text;
            var parts=full.Split('\\','/');
            bool shorten=full.Length>46&&parts.Length>4&&!file.IsKeyboardFocused;
            compact.Text=shorten?"…\\"+String.Join("\\",parts.Skip(parts.Length-4)):"";
            file.Foreground=B(shorten?Blank:Ink);
            file.ToolTip=full;
        };
        file.GotKeyboardFocus+=delegate{displayPath();file.SelectAll();};
        file.LostKeyboardFocus+=delegate{displayPath();};
        file.TextChanged+=delegate{displayPath();};displayPath();
        var browser=Tool("folder","Choose console.log or gameinfo.gi",delegate{
            var open=new OpenFileDialog{Title="Choose console.log or gameinfo.gi in Deadlock’s citadel folder",
                Filter="Deadlock files|console.log;gameinfo.gi",CheckFileExists=true};
            if(Data.GameDirectory(path))open.InitialDirectory=Path.GetDirectoryName(path);
            if(open.ShowDialog(this)==true)file.Text=Path.Combine(Path.GetDirectoryName(open.FileName),"console.log");
        },18);
        var notice=Body("",13,Error);
        var apply=ActionText("Save",delegate{
            var id=Data.Account(player.Text);
            if(id==0){notice.Text="Enter a Steam ID or numeric profile URL.";return;}
            var f=file.Text.Trim().Trim('"');
            try{
                if(f=="")f=Data.LogFile();
                if(!Data.Local(f))throw new ArgumentException();
                if(Directory.Exists(f))f=Path.Combine(f,"console.log");
                if(String.Equals(Path.GetFileName(f),"gameinfo.gi",StringComparison.OrdinalIgnoreCase))
                    f=Path.Combine(Path.GetDirectoryName(f),"console.log");
                if(!Data.GameDirectory(f))throw new ArgumentException();
            }catch{notice.Text="Choose console.log or gameinfo.gi in the citadel folder.";return;}
            bool reset=me!=id||f!=path;
            accountOverride=id!=Data.Me();me=id;path=f;ReadInstall();page=View.Main;
            if(reset){cache.Clear();Reset();}else Redraw();
        },null,true);apply.IsDefault=true;
        var loglab=Ends(T("Game log",13,Muted),T(stale?"Disconnected":currentLog?"Connected":running?"Starting":"",12.5,stale?Error:Muted));
        var s=Stack(M(T("Steam account ID",13,Muted),0,5),player,M(loglab,0,18),Ends(pathField,M(browser,8)),
            M(Ends(M(notice,0,0,14),apply),0,21));
        PanelPage("Steam and game log",s,422);
    }
}
}
