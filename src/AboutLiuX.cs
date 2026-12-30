using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

internal sealed class AboutLiuX : Form
{
    public AboutLiuX()
    {
        Text="關於 LiuX"; Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.CenterScreen; FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false; MinimizeBox=false; ClientSize=new Size(470,240);
        var picture=new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom,Left=24,Top=24,Width=64,Height=64};
        var title=new Label{Text="LiuX 0.9.16",Font=new Font("Microsoft JhengHei UI",16,FontStyle.Bold),AutoSize=true,Left=106,Top=23};
        var description=new Label{Text="繁體中文輸入工具，支援蝦米碼表、注音\r\n組字、常用字詞管理與個人選字紀錄。",Font=new Font("Microsoft JhengHei UI",10),AutoSize=true,Left=108,Top=64};
        var link=new LinkLabel{Text="https://github.com/funny4875/LiuX",AutoSize=true,Left=108,Top=128,Font=new Font("Microsoft JhengHei UI",10)};
        link.LinkClicked+=(s,e)=>{try{Process.Start(new ProcessStartInfo(link.Text){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(ex.Message,"無法開啟 GitHub");}};
        var close=new Button{Text="關閉",Width=90,Height=30,Left=350,Top=185,DialogResult=DialogResult.OK};
        Controls.AddRange(new Control[]{picture,title,description,link,close});AcceptButton=close;
    }
}
