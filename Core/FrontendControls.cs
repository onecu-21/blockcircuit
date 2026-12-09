using BlockCircuit.Graphics;
using BlockCircuit;

sealed partial class Game
{
    string menuTextFocus="";
    double lastMenuClick;
    Guid? lastClickedWorld;
    int titleChoice;
    readonly Color menuGray=new(102,105,110,255),menuLight=new(195,197,202,255),menuDark=new(38,40,45,255);
    void MenuTextField(string id,Rectangle box,MenuText input,int maximum,string placeholder="")
    {
        bool hover=Gfx.CheckCollisionPointRec(Gfx.GetMousePosition(),box);
        bool active=menuTextFocus==id;
        if(hover&&Gfx.IsMouseButtonPressed(MouseButton.Left)){menuTextFocus=id;input.End();active=true;}
        Gfx.DrawRectangleRec(box,new Color(12,13,16,240));
        Gfx.DrawRectangleLinesEx(box,active?2:1,active?Color.White:menuGray);
        if(active){
            bool ctrl=Gfx.IsKeyDown(KeyboardKey.LeftControl)||Gfx.IsKeyDown(KeyboardKey.RightControl);
            if(ctrl&&Gfx.IsKeyPressed(KeyboardKey.A))input.SelectAll();
            if(ctrl&&Gfx.IsKeyPressed(KeyboardKey.C)&&input.SelectedAll)Gfx.SetClipboardText(input.Text);
            if(ctrl&&Gfx.IsKeyPressed(KeyboardKey.V))input.Insert(Gfx.GetClipboardText(),maximum);
            if(Gfx.IsKeyPressed(KeyboardKey.Left))input.Move(-1);
            if(Gfx.IsKeyPressed(KeyboardKey.Right))input.Move(1);
            if(Gfx.IsKeyPressed(KeyboardKey.Home))input.Home();
            if(Gfx.IsKeyPressed(KeyboardKey.End))input.End();
            if(Gfx.IsKeyPressed(KeyboardKey.Backspace)||Gfx.IsKeyPressedRepeat(KeyboardKey.Backspace))input.Backspace();
            if(Gfx.IsKeyPressed(KeyboardKey.Delete)||Gfx.IsKeyPressedRepeat(KeyboardKey.Delete))input.Delete();
            int key;while((key=Gfx.GetCharPressed())!=0)if(!ctrl&&key>=32&&key<=0x10ffff&&!(key is >=0xd800 and <=0xdfff))input.Insert(char.ConvertFromUtf32(key),maximum);
        }
        Gfx.BeginScissorMode((int)box.X+6,(int)box.Y+3,(int)box.Width-12,(int)box.Height-6);
        string shown=input.Text;int size=18;
        int cursorWidth=Ui.Measure(shown[..input.Cursor],size);
        int offset=active?Math.Max(0,cursorWidth-(int)box.Width+24):0;
        int tx=(int)box.X+10-offset,ty=(int)box.Y+((int)box.Height-size)/2;
        if(active&&input.SelectedAll)Gfx.DrawRectangle(tx,ty-2,Ui.Measure(shown,size),size+4,new Color(45,75,145,255));
        Ui.Text(shown.Length==0?placeholder:shown,tx,ty,size,shown.Length==0?new Color(140,142,148,255):Color.White);
        if(active&&(int)(Gfx.GetTime()*2)%2==0)Gfx.DrawRectangle(tx+cursorWidth,ty,2,size,Color.White);
        Gfx.EndScissorMode();
    }
    bool MenuButton(Rectangle box,string label,bool enabled=true,bool keyboard=false)
    {
        bool hovered=Gfx.CheckCollisionPointRec(Gfx.GetMousePosition(),box);
        Gfx.DrawRectangleRec(box,enabled?(hovered||keyboard?new Color(126,133,151,255):menuGray):new Color(67,69,74,255));
        Gfx.DrawRectangle((int)box.X,(int)box.Y,(int)box.Width,2,enabled?menuLight:menuGray);
        Gfx.DrawRectangle((int)box.X,(int)box.Y,2,(int)box.Height,enabled?menuLight:menuGray);
        Gfx.DrawRectangle((int)box.X,(int)(box.Y+box.Height-2),(int)box.Width,2,menuDark);
        Gfx.DrawRectangle((int)(box.X+box.Width-2),(int)box.Y,2,(int)box.Height,menuDark);
        if(enabled&&(hovered||keyboard))Gfx.DrawRectangleLinesEx(box,1,Color.White);
        int size=18;while(size>12&&Ui.Measure(label,size)>box.Width-16)size--;
        int x=(int)(box.X+(box.Width-Ui.Measure(label,size))/2),y=(int)(box.Y+(box.Height-size)/2);
        Ui.Text(label,x+1,y+2,size,new Color(20,21,25,255));Ui.Text(label,x,y,size,enabled?Color.White:new Color(145,146,150,255));
        return enabled&&((hovered&&Gfx.IsMouseButtonPressed(MouseButton.Left))||(keyboard&&(Gfx.IsKeyPressed(KeyboardKey.Enter)||Gfx.IsKeyPressed(KeyboardKey.Space))));
    }
    void MenuCentered(string text,int y,int size,Color color)
    {
        Ui.Text(text,(Gfx.GetScreenWidth()-Ui.Measure(text,size))/2,y,size,color);
    }
    void MenuHeading(string title,string subtitle="")
    {
        MenuCentered(title,40,30,Color.White);
        if(subtitle.Length>0)MenuCentered(subtitle,82,15,new Color(205,209,217,255));
    }
}
